using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace ApiEmmet.VisualStudio.Backend;

internal sealed class RpcError : Exception
{
    public int Code { get; }
    // Raw diagnostics are untrusted data. Never pass them to the Output pane.
    public JObject? Details { get; }
    public RpcError(int code, JObject? details) : base("Backend request failed.")
    {
        Code = code;
        Details = details;
    }
}

internal sealed class RpcClient : IDisposable
{
    internal const int ResponseLimit = 16 * 1024 * 1024;
    private const int DefaultLimit = 1024 * 1024;
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private readonly Stream input, output;
    private readonly SemaphoreSlim writer = new(1);
    private readonly ConcurrentDictionary<object, TaskCompletionSource<JToken>> pending = new();
    private readonly CancellationTokenSource disconnected = new();
    private long sequence;
    private int closed, limit = DefaultLimit;
    internal int Pending => pending.Count;
    internal CancellationToken Disconnected => disconnected.Token;
    internal JObject? Capabilities { get; private set; }

    internal RpcClient(Stream input, Stream output)
    {
        this.input = new BufferedStream(input, 8192);
        this.output = output;
        // The single reader owns disconnect notification and closes both streams in finally.
        _ = Task.Run(ReadLoopAsync);
    }

    internal async Task<JToken> InitializeAsync(CancellationToken token, object? id = null,bool remote=false)
    {
        var result = await CallAsync("initialize", new JObject { ["protocolVersion"] = 1 }, token, id).ConfigureAwait(false);
        if (result["serverName"]?.Value<string>() != "ApiEmmet.Server" ||
            !JToken.DeepEquals(result["protocolVersion"], new JValue(1)) ||
            result["capabilities"] is not JObject caps ||
            !JToken.DeepEquals(caps["remoteLoading"], new JValue(remote)) ||
            caps["maxMessageBytes"]?.Type != JTokenType.Integer ||
            caps.Value<long>("maxMessageBytes") is < 1 or > ResponseLimit)
            throw new InvalidDataException("Incompatible backend policy or protocol.");
        limit = Math.Min(DefaultLimit, caps.Value<int>("maxMessageBytes"));
        Capabilities = caps;
        return result;
    }

    internal async Task<JToken> CallAsync(string method, JObject? args = null, CancellationToken token = default,
        object? id = null, int timeoutMs = 10000)
    {
        token.ThrowIfCancellationRequested();
        if (id is int i) id = (long)i;
        id ??= Interlocked.Increment(ref sequence);
        if (id is not (string or long) || timeoutMs < 1) throw new ArgumentException();
        var request = new JObject { ["jsonrpc"] = "2.0", ["method"] = method, ["id"] = new JValue(id) };
        if (args != null) request["params"] = args;
        var body = Encode(request);
        var completion = new TaskCompletionSource<JToken>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!pending.TryAdd(id, completion)) throw new InvalidOperationException("Duplicate ID.");
        if (Volatile.Read(ref closed) != 0 && pending.TryRemove(id, out _))
            throw new EndOfStreamException();

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        using var registration = deadline.Token.Register(() =>
        {
            if (!pending.TryRemove(id, out var call)) return;
            if (token.IsCancellationRequested) call.TrySetCanceled();
            else call.TrySetException(new TimeoutException());
            _ = SendCancellationAsync(id);
        });
        deadline.CancelAfter(timeoutMs);
        _ = WriteAsync(body, id);
        return await completion.Task.ConfigureAwait(false);
    }

    private byte[] Encode(JObject message)
    {
        var json = message.ToString(Formatting.None);
        if (Utf8.GetByteCount(json) > limit) throw new InvalidDataException("Request too large.");
        return Utf8.GetBytes(json);
    }

    private async Task SendCancellationAsync(object id)
    {
        try
        {
            await WriteAsync(Encode(new JObject
            {
                ["jsonrpc"] = "2.0", ["method"] = "$/cancelRequest",
                ["params"] = new JObject { ["id"] = new JValue(id) }
            }), null).ConfigureAwait(false);
        }
        catch (Exception) { Dispose(); }
    }

    private async Task WriteAsync(byte[] body, object? id)
    {
        await writer.WaitAsync().ConfigureAwait(false);
        try
        {
            if (closed != 0 || (id != null && !pending.ContainsKey(id))) return;
            var header = Encoding.ASCII.GetBytes(FormattableString.Invariant($"Content-Length: {body.Length}\r\n\r\n"));
            await output.WriteAsync(header, 0, header.Length).ConfigureAwait(false);
            await output.WriteAsync(body, 0, body.Length).ConfigureAwait(false);
            await output.FlushAsync().ConfigureAwait(false);
        }
        catch (Exception) { Dispose(); }
        finally { writer.Release(); }
    }

    private async Task ReadLoopAsync()
    {
        try
        {
            while (Volatile.Read(ref closed) == 0)
            {
                var reply = await ReadFrameAsync(input).ConfigureAwait(false);
                if (!JToken.DeepEquals(reply["jsonrpc"], new JValue("2.0")) ||
                    (reply["result"] == null) == (reply["error"] == null)) throw new InvalidDataException();
                object key = reply["id"]?.Type switch
                {
                    JTokenType.Integer => reply.Value<long>("id"),
                    JTokenType.String => reply.Value<string>("id")!,
                    _ => throw new InvalidDataException()
                };
                RpcError? error = null;
                if (reply["error"] is JToken failure)
                {
                    if (failure["code"]?.Type != JTokenType.Integer || failure["message"]?.Type != JTokenType.String)
                        throw new InvalidDataException();
                    error = new RpcError(failure.Value<int>("code"), failure["data"] as JObject);
                }
                // Late cancellation replies and unknown IDs cannot complete other calls.
                if (!pending.TryRemove(key, out var call)) continue;
                if (error?.Code == -32800) call.TrySetCanceled();
                else if (error != null) call.TrySetException(error);
                else call.TrySetResult(reply["result"]!);
            }
        }
        catch (Exception) { /* Fail all calls with a fixed diagnostic below. */ }
        finally { Dispose(); }
    }

    internal static async Task<JObject> ReadFrameAsync(Stream pipe)
    {
        var header = new byte[4096];
        int n = 0;
        while (true)
        {
            if (n == header.Length) throw new InvalidDataException();
            if (await pipe.ReadAsync(header, n, 1).ConfigureAwait(false) == 0) throw new EndOfStreamException();
            if (header[n++] > 127) throw new InvalidDataException();
            if (n >= 4 && header[n-4] == 13 && header[n-3] == 10 && header[n-2] == 13 && header[n-1] == 10) break;
        }
        int length = 0;
        foreach (var line in Encoding.ASCII.GetString(header, 0, n - 4).Split(new[] { "\r\n" }, StringSplitOptions.None))
        {
            int colon = line.IndexOf(':');
            if (colon < 1) throw new InvalidDataException();
            var name = line.Substring(0, colon);
            if (name.Equals("Content-Type", StringComparison.OrdinalIgnoreCase)) continue;
            if (!name.Equals("Content-Length", StringComparison.OrdinalIgnoreCase) || length != 0 ||
                !int.TryParse(line.Substring(colon + 1).Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out length) ||
                length < 1 || length > ResponseLimit) throw new InvalidDataException();
        }
        if (length == 0) throw new InvalidDataException();
        var body = new byte[length];
        for (int offset = 0; offset < body.Length;)
        {
            int count = await pipe.ReadAsync(body, offset, length - offset).ConfigureAwait(false);
            if (count == 0) throw new EndOfStreamException();
            offset += count;
        }
        using var reader = new JsonTextReader(new StringReader(Utf8.GetString(body)))
        { DateParseHandling = DateParseHandling.None, MaxDepth = 64 };
        var result = JObject.Load(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
        if (reader.Read()) throw new InvalidDataException();
        return result;
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref closed, 1) != 0) return;
        foreach (var key in pending.Keys)
            if (pending.TryRemove(key, out var call)) call.TrySetException(new EndOfStreamException());
        disconnected.Cancel();
        input.Dispose();
        output.Dispose();
    }
}

using System.Buffers;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using StreamJsonRpc;
using StreamJsonRpc.Protocol;

namespace ApiEmmet.Server;

// Owns the wire framing and its limits. StreamJsonRpc owns dispatch, serialization, and cancellation.
internal sealed class StdioMessageHandler(
    Stream input, Stream output, SystemTextJsonFormatter formatter, int maxMessageBytes) : MessageHandlerBase(formatter)
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private readonly BufferedStream _input = new(input);
    private readonly TaskCompletionSource _shutdownFlushed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private bool _writingShutdown;

    public override bool CanRead => true;
    public override bool CanWrite => true;
    public Task ShutdownFlushed => _shutdownFlushed.Task;

    protected override async ValueTask<JsonRpcMessage?> ReadCoreAsync(CancellationToken cancellationToken)
    {
        while (await ReadLengthAsync(cancellationToken).ConfigureAwait(false) is { } length)
        {
            var body = new byte[length];
            await _input.ReadExactlyAsync(body, cancellationToken).ConfigureAwait(false);
            var (message, error) = Decode(body);
            if (message is not null)
            {
                return message;
            }

            if (error is not null)
            {
                await WriteAsync(error, cancellationToken).ConfigureAwait(false);
            }
        }

        return null;
    }

    protected override async ValueTask WriteCoreAsync(JsonRpcMessage content, CancellationToken cancellationToken)
    {
        var payload = new ResponseBuffer();
        try { Formatter.Serialize(payload, content); }
        catch (Exception e) when (e is ResponseLimitException or JsonException { InnerException: ResponseLimitException })
        {
            // A mutation might already have committed. Clients must retire that catalog.
            payload = new ResponseBuffer();
            var id = content is JsonRpcResult result ? result.RequestId : ((JsonRpcError)content).RequestId;
            Formatter.Serialize(payload, Error(id,
                JsonRpcErrorCode.InternalError, "Response too large. Request a smaller result."));
        }
        var header = Encoding.ASCII.GetBytes(FormattableString.Invariant($"Content-Length: {payload.WrittenMemory.Length}\r\n\r\n"));
        await output.WriteAsync(header, cancellationToken).ConfigureAwait(false);
        await output.WriteAsync(payload.WrittenMemory, cancellationToken).ConfigureAwait(false);
        _writingShutdown = content is JsonRpcResult { Result: ShutdownResponse };
    }

    protected override async ValueTask FlushAsync(CancellationToken cancellationToken)
    {
        await output.FlushAsync(cancellationToken).ConfigureAwait(false);
        if (_writingShutdown)
        {
            _shutdownFlushed.TrySetResult();
        }
    }

    protected override void DisposeReader()
    {
        _input.Dispose();
        base.DisposeReader();
    }

    private async ValueTask<int?> ReadLengthAsync(CancellationToken token)
    {
        var header = new byte[4096];
        for (var index = 0; index < header.Length; index++)
        {
            if (await _input.ReadAsync(header.AsMemory(index, 1), token).ConfigureAwait(false) == 0)
            {
                return index == 0 ? null : throw new InvalidDataException("Incomplete RPC header.");
            }

            if (header[index] >= 127 || header[index] < 32 && header[index] is not ((byte)'\r' or (byte)'\n' or (byte)'\t'))
            {
                throw new InvalidDataException("RPC frame headers must use ASCII.");
            }

            if (index >= 3 && header.AsSpan(index - 3, 4).SequenceEqual("\r\n\r\n"u8))
            {
                return ParseHeader(Encoding.ASCII.GetString(header, 0, index - 3));
            }
        }

        throw new InvalidDataException("RPC frame headers exceed 4 KiB.");
    }

    private int ParseHeader(string header)
    {
        int? length = null;
        var hasContentType = false;
        foreach (var line in header.Split("\r\n", StringSplitOptions.None))
        {
            var separator = line.IndexOf(':');
            if (separator <= 0)
            {
                throw new InvalidDataException("Invalid RPC frame header.");
            }

            var name = line[..separator];
            var value = line[(separator + 1)..].Trim();
            if (name.Equals("Content-Length", StringComparison.OrdinalIgnoreCase))
            {
                if (length is not null || !int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var size) ||
                    size > maxMessageBytes)
                {
                    throw new InvalidDataException("Invalid, repeated, or oversized RPC Content-Length.");
                }

                length = size;
            }
            else if (name.Equals("Content-Type", StringComparison.OrdinalIgnoreCase))
            {
                if (hasContentType || !MediaTypeHeaderValue.TryParse(value, out var contentType) ||
                    contentType.CharSet?.Trim('"').ToLowerInvariant() is not (null or "utf-8" or "utf8"))
                {
                    throw new InvalidDataException("RPC frames must use UTF-8.");
                }

                hasContentType = true;
            }
        }

        return length ?? throw new InvalidDataException("Missing RPC Content-Length.");
    }

    private (JsonRpcMessage? Message, JsonRpcError? Error) Decode(byte[] body)
    {
        try
        {
            StrictUtf8.GetCharCount(body);
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("jsonrpc", out var version) || version.ValueKind != JsonValueKind.String ||
                version.GetString() != "2.0" || !root.TryGetProperty("method", out var method) ||
                method.ValueKind != JsonValueKind.String || method.GetString()!.Length == 0 ||
                root.TryGetProperty("result", out _) || root.TryGetProperty("error", out _))
            {
                return (null, Error(default, JsonRpcErrorCode.InvalidRequest, "Expected a single JSON-RPC 2.0 request."));
            }

            var hasId = root.TryGetProperty("id", out var id);
            RequestId requestId = default;
            if (hasId)
            {
                if (id.ValueKind == JsonValueKind.String)
                {
                    requestId = new RequestId(id.GetString()!);
                }
                else if (id.ValueKind == JsonValueKind.Number && id.TryGetInt64(out var number))
                {
                    requestId = new RequestId(number);
                }
                else
                {
                    return (null, Error(default, JsonRpcErrorCode.InvalidRequest, "Request IDs must be strings or 64-bit integers."));
                }
            }

            if (root.TryGetProperty("params", out var parameters) && parameters.ValueKind != JsonValueKind.Object)
            {
                return (null, hasId ? Error(requestId, JsonRpcErrorCode.InvalidParams, "params must be an object.") : null);
            }

            // Shutdown uses a request so the server can flush an acknowledgement before exiting.
            if (!hasId && method.GetString() == "shutdown")
            {
                return (null, null);
            }

            return (Formatter.Deserialize(new ReadOnlySequence<byte>(body)), null);
        }
        catch (Exception exception) when (exception is JsonException or DecoderFallbackException or InvalidOperationException)
        {
            return (null, Error(default, JsonRpcErrorCode.ParseError, "The frame did not contain valid JSON."));
        }
    }

    private static JsonRpcError Error(RequestId id, JsonRpcErrorCode code, string message) =>
        new() { RequestId = id, Error = new() { Code = code, Message = message } };

    internal sealed class ResponseLimitException : Exception;

    internal sealed class ResponseBuffer : IBufferWriter<byte>
    {
        private const int Limit = 16 * 1024 * 1024;
        private readonly ArrayBufferWriter<byte> buffer = new();
        public ReadOnlyMemory<byte> WrittenMemory => buffer.WrittenMemory;
        public void Advance(int count)
        {
            if (count > Limit - buffer.WrittenCount) throw new ResponseLimitException();
            buffer.Advance(count);
        }
        public Memory<byte> GetMemory(int sizeHint = 0)
        {
            // Utf8JsonWriter reserves worst-case transcoding space before advancing.
            if (sizeHint > 3 * Limit) throw new ResponseLimitException();
            return buffer.GetMemory(sizeHint);
        }
        public Span<byte> GetSpan(int sizeHint = 0) => GetMemory(sizeHint).Span;
    }
}

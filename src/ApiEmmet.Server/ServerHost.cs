using System.Text.Json;
using System.Text.Json.Serialization;
using ApiEmmet.Core.Generation;
using ApiEmmet.Core.OpenApi;
using StreamJsonRpc;
using StreamJsonRpc.Protocol;

namespace ApiEmmet.Server;

internal static class ServerHost
{
    public static async Task<int> RunAsync(
        Stream input, Stream output, TextWriter log, ServerOptions options, HttpClient httpClient)
    {
        var formatter = new SystemTextJsonFormatter
        {
            JsonSerializerOptions = new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
                Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) }
            }
        };
        var transport = new StdioMessageHandler(input, output, formatter, options.MaxMessageBytes);
        var loader = new SpecificationLoader(options, new OpenApiParser(), httpClient);
        using var rpc = new ServerConnection(transport, new ServerRpc(options, loader, new CSharpCodeGenerator()), log)
        {
            CancelLocallyInvokedMethodsWhenConnectionIsClosed = true
        };
        rpc.StartListening();
        var signal = await Task.WhenAny(rpc.Completion, transport.ShutdownFlushed).ConfigureAwait(false);
        if (signal == transport.ShutdownFlushed)
        {
            return 0;
        }

        try
        {
            await rpc.Completion.ConfigureAwait(false);
            return 0;
        }
        catch (InvalidDataException)
        {
            await log.WriteLineAsync("API Emmet stopped after an invalid or oversized RPC frame.").ConfigureAwait(false);
            return 1;
        }
        catch (Exception)
        {
            // Transport exceptions can contain untrusted input. Keep the log independent of request content.
            await log.WriteLineAsync("API Emmet stopped after a protocol transport error.").ConfigureAwait(false);
            return 1;
        }
    }

    private sealed class ServerConnection(IJsonRpcMessageHandler handler, ServerRpc target, TextWriter log)
        : JsonRpc(handler, target)
    {
        protected override JsonRpcError.ErrorDetail CreateErrorDetails(JsonRpcRequest request, Exception exception)
        {
            if (exception is LocalRpcException or OperationCanceledException)
            {
                return base.CreateErrorDetails(request, exception);
            }

            for (var cause = exception; cause is not null; cause = cause.InnerException)
            {
                if (cause is JsonException)
                {
                    return new()
                    {
                        Code = JsonRpcErrorCode.InvalidParams,
                        Message = "The request parameters do not match the method's contract."
                    };
                }
            }

            log.WriteLine("An API Emmet RPC handler failed.");
            return new() { Code = JsonRpcErrorCode.InternalError, Message = "An internal server error occurred." };
        }
    }
}

using StreamJsonRpc;

namespace ApiEmmet.Server;

internal static class RpcErrors
{
    public static LocalRpcException Invalid(string message) => Failure("invalidParams", message, errorCode: -32602);

    public static LocalRpcException Failure(string code, string message,
        IReadOnlyList<RpcDiagnostic>? diagnostics = null, IReadOnlyList<EndpointIdentity>? candidates = null,
        int errorCode = -32000) =>
        new(message) { ErrorCode = errorCode, ErrorData = new RpcErrorData(code, diagnostics ?? [], candidates) };
}

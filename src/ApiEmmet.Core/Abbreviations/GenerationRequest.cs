namespace ApiEmmet.Core.Abbreviations;

public sealed record GenerationRequest(
    HttpMethod Method,
    EndpointSelector Endpoint,
    string? ApiName = null,
    string? Template = null);

public abstract record EndpointSelector
{
    public abstract string Value { get; }

    public sealed record OperationId(string Id) : EndpointSelector
    {
        public override string Value => Id;
    }

    public sealed record Route(string Path) : EndpointSelector
    {
        public override string Value => Path;
    }
}

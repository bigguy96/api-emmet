using System.Text.Json.Serialization;

namespace SampleApi.Alerts;

[JsonConverter(typeof(JsonStringEnumConverter<AlertSeverity>))]
public enum AlertSeverity
{
    Advisory,
    Watch,
    Warning
}

public sealed record Alert(
    string Id,
    string LocationId,
    AlertSeverity Severity,
    string Title,
    DateTimeOffset IssuedAt,
    DateTimeOffset ExpiresAt);

public sealed record AlertAdvice(string AlertId, IReadOnlyList<string> Instructions);

public sealed record AlertTimelineEntry(DateTimeOffset At, string Event);

public sealed record AlertTimeline(string AlertId, IReadOnlyList<AlertTimelineEntry> Entries);

public sealed record AlertSeverityCount(AlertSeverity Severity, int Count);

public sealed record AlertSummary(int Total, int Active, int Expired, IReadOnlyList<AlertSeverityCount> BySeverity);

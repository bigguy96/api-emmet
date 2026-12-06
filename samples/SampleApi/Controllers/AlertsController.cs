using Microsoft.AspNetCore.Mvc;
using SampleApi.Alerts;
using SampleApi.Locations;

namespace SampleApi.Controllers;

[ApiController]
[Route("api/alerts")]
public sealed class AlertsController : ControllerBase
{
    private static readonly DateTimeOffset SampleTime = DateTimeOffset.UtcNow;

    private static readonly AlertSample[] Samples =
    [
        new(
            new("toronto-heat", "toronto", AlertSeverity.Warning, "Heat warning", SampleTime.AddHours(-8), SampleTime.AddHours(12)),
            ["Drink water regularly.", "Spend the hottest part of the day in a cool place."]),
        new(
            new("vancouver-rain", "vancouver", AlertSeverity.Watch, "Heavy rain watch", SampleTime.AddHours(-3), SampleTime.AddHours(18)),
            ["Check for road closures before travelling.", "Avoid walking or driving through flooded areas."]),
        new(
            new("new-york-wind", "new-york", AlertSeverity.Advisory, "Wind advisory", SampleTime.AddHours(-6), SampleTime.AddHours(6)),
            ["Secure loose outdoor furniture.", "Use extra care near trees and scaffolding."]),
        new(
            new("london-fog", "london", AlertSeverity.Advisory, "Dense fog advisory", SampleTime.AddHours(-20), SampleTime.AddHours(-7)),
            ["Use dipped headlights.", "Allow extra distance between vehicles."]),
        new(
            new("toronto-thunderstorms", "toronto", AlertSeverity.Watch, "Thunderstorm watch", SampleTime.AddHours(-36), SampleTime.AddHours(-27)),
            ["Check the forecast before outdoor activities.", "Know where to shelter if you hear thunder."]),
        new(
            new("vancouver-coastal-wind", "vancouver", AlertSeverity.Warning, "Coastal wind warning", SampleTime.AddHours(-72), SampleTime.AddHours(-54)),
            ["Avoid exposed coastal paths.", "Check for ferry service interruptions."])
    ];

    [HttpGet(Name = "GetAlerts")]
    [ProducesResponseType<Alert[]>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public ActionResult<Alert[]> GetAlerts([FromQuery] string? locationId, [FromQuery] AlertSeverity? severity)
    {
        if (locationId is not null)
        {
            var location = LocationCatalog.Find(locationId);
            if (location is null)
            {
                ModelState.AddModelError(nameof(locationId), "Unknown location ID.");
                return ValidationProblem(ModelState);
            }

            locationId = location.Id;
        }

        return Samples
            .Select(sample => sample.Alert)
            .Where(alert => (locationId is null || alert.LocationId == locationId)
                && (severity is null || alert.Severity == severity))
            .OrderByDescending(alert => alert.IssuedAt)
            .ToArray();
    }

    [HttpGet("{id}", Name = "GetAlertById")]
    [ProducesResponseType<Alert>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public ActionResult<Alert> GetAlert(string id)
    {
        var sample = FindSample(id);
        return sample is null ? NotFound() : sample.Alert;
    }

    [HttpGet("active", Name = "GetActiveAlerts")]
    [ProducesResponseType<Alert[]>(StatusCodes.Status200OK)]
    public Alert[] GetActiveAlerts()
    {
        var now = DateTimeOffset.UtcNow;
        return Samples
            .Select(sample => sample.Alert)
            .Where(alert => alert.ExpiresAt > now)
            .OrderBy(alert => alert.ExpiresAt)
            .ToArray();
    }

    [HttpGet("history", Name = "GetAlertHistory")]
    [ProducesResponseType<Alert[]>(StatusCodes.Status200OK)]
    public Alert[] GetHistory()
    {
        var now = DateTimeOffset.UtcNow;
        return Samples
            .Select(sample => sample.Alert)
            .Where(alert => alert.ExpiresAt <= now)
            .OrderByDescending(alert => alert.ExpiresAt)
            .ToArray();
    }

    [HttpGet("severities", Name = "GetAlertSeverities")]
    [ProducesResponseType<AlertSeverity[]>(StatusCodes.Status200OK)]
    public AlertSeverity[] GetSeverities() => Enum.GetValues<AlertSeverity>();

    [HttpGet("summary", Name = "GetAlertSummary")]
    [ProducesResponseType<AlertSummary>(StatusCodes.Status200OK)]
    public AlertSummary GetSummary()
    {
        var now = DateTimeOffset.UtcNow;
        var activeCount = Samples.Count(sample => sample.Alert.ExpiresAt > now);
        return new AlertSummary(
            Samples.Length,
            activeCount,
            Samples.Length - activeCount,
            Enum.GetValues<AlertSeverity>()
                .Select(severity => new AlertSeverityCount(severity, Samples.Count(sample => sample.Alert.Severity == severity)))
                .ToArray());
    }

    [HttpGet("{id}/advice", Name = "GetAlertAdvice")]
    [ProducesResponseType<AlertAdvice>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public ActionResult<AlertAdvice> GetAdvice(string id)
    {
        var sample = FindSample(id);
        return sample is null ? NotFound() : new AlertAdvice(sample.Alert.Id, sample.Advice);
    }

    [HttpGet("{id}/timeline", Name = "GetAlertTimeline")]
    [ProducesResponseType<AlertTimeline>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public ActionResult<AlertTimeline> GetTimeline(string id)
    {
        var sample = FindSample(id);
        if (sample is null)
        {
            return NotFound();
        }

        var alert = sample.Alert;
        var expiration = alert.ExpiresAt > DateTimeOffset.UtcNow ? "Scheduled expiration" : "Expired";
        return new AlertTimeline(alert.Id,
        [
            new AlertTimelineEntry(alert.IssuedAt, "Issued"),
            new AlertTimelineEntry(alert.ExpiresAt, expiration)
        ]);
    }

    private static AlertSample? FindSample(string id) =>
        Array.Find(Samples, sample => string.Equals(sample.Alert.Id, id, StringComparison.OrdinalIgnoreCase));

    private sealed record AlertSample(Alert Alert, IReadOnlyList<string> Advice);
}

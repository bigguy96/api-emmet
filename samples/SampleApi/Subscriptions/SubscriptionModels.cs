using System.ComponentModel.DataAnnotations;

namespace SampleApi.Subscriptions;

public sealed record WeatherSubscription(
    int Id,
    string Name,
    string LocationId,
    bool IsPaused,
    SubscriptionPreferences Preferences);

public sealed record SubscriptionPreferences(bool DailyForecasts, bool SevereWeatherAlerts);

public sealed record SubscriptionSummary(int Total, int Active, int Paused);

public sealed class CreateSubscriptionRequest
{
    [Required]
    [StringLength(80)]
    public string Name { get; init; } = string.Empty;

    [Required]
    public string LocationId { get; init; } = string.Empty;
}

public sealed class ChangeSubscriptionLocationRequest
{
    [Required]
    public string LocationId { get; init; } = string.Empty;
}

public sealed record UpdateSubscriptionPreferencesRequest(bool? DailyForecasts, bool? SevereWeatherAlerts);

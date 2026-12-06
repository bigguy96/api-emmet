using Microsoft.AspNetCore.Mvc;
using SampleApi.Locations;
using SampleApi.Subscriptions;

namespace SampleApi.Controllers;

[ApiController]
[Route("api/subscriptions")]
public sealed class SubscriptionsController(SubscriptionStore store) : ControllerBase
{
    [HttpGet(Name = "ListSubscriptions")]
    public WeatherSubscription[] List()
    {
        return store.List();
    }

    [HttpGet("{id:int}", Name = "GetSubscription")]
    [ProducesResponseType<WeatherSubscription>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public ActionResult<WeatherSubscription> Get(int id)
    {
        var subscription = store.Find(id);
        return subscription is null ? NotFound() : subscription;
    }

    [HttpGet("summary", Name = "GetSubscriptionSummary")]
    public SubscriptionSummary Summary()
    {
        var subscriptions = store.List();
        var paused = subscriptions.Count(subscription => subscription.IsPaused);
        return new SubscriptionSummary(subscriptions.Length, subscriptions.Length - paused, paused);
    }

    [HttpPost(Name = "CreateSubscription")]
    [ProducesResponseType<WeatherSubscription>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public ActionResult<WeatherSubscription> Create(CreateSubscriptionRequest request)
    {
        var location = LocationCatalog.Find(request.LocationId.Trim());
        if (location is null)
        {
            ModelState.AddModelError(nameof(request.LocationId), "Choose a location from the location catalog.");
            return ValidationProblem(ModelState);
        }

        var subscription = store.Add(request.Name.Trim(), location.Id);
        return CreatedAtAction(nameof(Get), new { id = subscription.Id }, subscription);
    }

    [HttpPut("{id:int}/location", Name = "ChangeSubscriptionLocation")]
    [ProducesResponseType<WeatherSubscription>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public ActionResult<WeatherSubscription> ChangeLocation(int id, ChangeSubscriptionLocationRequest request)
    {
        var location = LocationCatalog.Find(request.LocationId.Trim());
        if (location is null)
        {
            ModelState.AddModelError(nameof(request.LocationId), "Choose a location from the location catalog.");
            return ValidationProblem(ModelState);
        }

        var subscription = store.Update(id, current => current with { LocationId = location.Id });
        return subscription is null ? NotFound() : subscription;
    }

    [HttpPost("{id:int}/pause", Name = "PauseSubscription")]
    [ProducesResponseType<WeatherSubscription>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public ActionResult<WeatherSubscription> Pause(int id)
    {
        var subscription = store.Update(id, current => current with { IsPaused = true });
        return subscription is null ? NotFound() : subscription;
    }

    [HttpPost("{id:int}/resume", Name = "ResumeSubscription")]
    [ProducesResponseType<WeatherSubscription>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public ActionResult<WeatherSubscription> Resume(int id)
    {
        var subscription = store.Update(id, current => current with { IsPaused = false });
        return subscription is null ? NotFound() : subscription;
    }

    [HttpPatch("{id:int}/preferences", Name = "UpdateSubscriptionPreferences")]
    [ProducesResponseType<WeatherSubscription>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public ActionResult<WeatherSubscription> UpdatePreferences(int id, UpdateSubscriptionPreferencesRequest request)
    {
        if (request.DailyForecasts is null && request.SevereWeatherAlerts is null)
        {
            ModelState.AddModelError(nameof(request), "Provide at least one preference to update.");
            return ValidationProblem(ModelState);
        }

        var subscription = store.Update(id, current => current with
        {
            Preferences = new SubscriptionPreferences(
                request.DailyForecasts ?? current.Preferences.DailyForecasts,
                request.SevereWeatherAlerts ?? current.Preferences.SevereWeatherAlerts)
        });
        return subscription is null ? NotFound() : subscription;
    }

    [HttpDelete("{id:int}", Name = "DeleteSubscription")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public IActionResult Delete(int id)
    {
        return store.Remove(id) ? NoContent() : NotFound();
    }
}

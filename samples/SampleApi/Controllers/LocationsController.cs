using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using SampleApi.Locations;

namespace SampleApi.Controllers;

[ApiController]
[Route("api/locations")]
public class LocationsController : ControllerBase
{
    private static readonly string[] ForecastConditions =
    [
        "Partly cloudy", "Sunny", "Rain", "Cloudy", "Sunny"
    ];

    [HttpGet(Name = "GetLocations")]
    public Location[] GetLocations([FromQuery] string? q)
    {
        if (string.IsNullOrWhiteSpace(q))
        {
            return LocationCatalog.All.ToArray();
        }

        var search = q.Trim();

        return LocationCatalog.All.Where(location =>
            location.Id.Contains(search, StringComparison.OrdinalIgnoreCase) ||
            location.Name.Contains(search, StringComparison.OrdinalIgnoreCase) ||
            location.Country.Code.Equals(search, StringComparison.OrdinalIgnoreCase) ||
            location.Country.Name.Contains(search, StringComparison.OrdinalIgnoreCase))
            .ToArray();
    }

    [HttpGet("{id}", Name = "GetLocation")]
    [ProducesResponseType<Location>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<Location> GetLocation(string id)
    {
        var location = LocationCatalog.Find(id);
        return location is null ? NotFound() : location;
    }

    [HttpGet("countries", Name = "GetLocationCountries")]
    public Country[] GetCountries() =>
        LocationCatalog.All.Select(location => location.Country)
            .Distinct()
            .OrderBy(country => country.Code)
            .ToArray();

    [HttpGet("countries/{countryCode}", Name = "GetLocationsByCountry")]
    [ProducesResponseType<Location[]>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<Location[]> GetLocationsByCountry(string countryCode)
    {
        var locations = LocationCatalog.All
            .Where(location => location.Country.Code.Equals(countryCode, StringComparison.OrdinalIgnoreCase))
            .ToArray();

        return locations.Length == 0 ? NotFound() : locations;
    }

    [HttpGet("nearby", Name = "GetNearbyLocations")]
    [ProducesResponseType<NearbyLocation[]>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public NearbyLocation[] GetNearbyLocations(
        [FromQuery, BindRequired, Range(-90d, 90d)] double latitude,
        [FromQuery, BindRequired, Range(-180d, 180d)] double longitude,
        [FromQuery, Range(1d, 20_100d)] double radiusKm = 500)
    {
        return LocationCatalog.All
            .Select(location => new NearbyLocation(location, CalculateDistanceKm(latitude, longitude, location)))
            .Where(match => match.DistanceKm <= radiusKm)
            .OrderBy(match => match.DistanceKm)
            .Select(match => match with { DistanceKm = Math.Round(match.DistanceKm, 1) })
            .ToArray();
    }

    [HttpGet("{id}/conditions", Name = "GetLocationConditions")]
    [ProducesResponseType<LocationConditions>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<LocationConditions> GetConditions(string id)
    {
        var location = LocationCatalog.Find(id);
        return location is null
            ? NotFound()
            : new LocationConditions(TemperatureAtHour(location, DateTime.UtcNow.Hour), ForecastConditions[0]);
    }

    [HttpGet("{id}/forecast/daily", Name = "GetLocationDailyForecast")]
    [ProducesResponseType<LocationForecastDay[]>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<LocationForecastDay[]> GetDailyForecast(string id)
    {
        var location = LocationCatalog.Find(id);
        return location is null ? NotFound() : BuildDailyForecast(location);
    }

    [HttpGet("{id}/forecast/hourly", Name = "GetLocationHourlyForecast")]
    [ProducesResponseType<LocationForecastHour[]>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<LocationForecastHour[]> GetHourlyForecast(string id)
    {
        var location = LocationCatalog.Find(id);
        if (location is null)
        {
            return NotFound();
        }

        var now = DateTimeOffset.UtcNow;
        var currentHour = new DateTimeOffset(now.Year, now.Month, now.Day, now.Hour, 0, 0, TimeSpan.Zero);

        return Enumerable.Range(1, 12).Select(offset =>
        {
            var time = currentHour.AddHours(offset);
            var dayOffset = (time.Date - now.Date).Days;

            return new LocationForecastHour(
                time, TemperatureAtHour(location, time.Hour) + dayOffset, ForecastConditions[dayOffset]);
        }).ToArray();
    }

    [HttpGet("{id}/forecast/summary", Name = "GetLocationForecastSummary")]
    [ProducesResponseType<LocationForecastSummary>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<LocationForecastSummary> GetForecastSummary(string id)
    {
        var location = LocationCatalog.Find(id);
        if (location is null)
        {
            return NotFound();
        }

        var forecast = BuildDailyForecast(location);
        return new LocationForecastSummary(
            forecast[0].Date,
            forecast[^1].Date,
            forecast.Min(day => day.LowTemperatureC),
            forecast.Max(day => day.HighTemperatureC));
    }

    private static LocationForecastDay[] BuildDailyForecast(Location location)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var temperature = BaseTemperature(location);

        return ForecastConditions.Select((summary, index) => new LocationForecastDay(
            today.AddDays(index), temperature + index - 3, temperature + index + 3, summary)).ToArray();
    }

    private static int BaseTemperature(Location location) => 22 - (int)(Math.Abs(location.Latitude) / 3);

    private static int TemperatureAtHour(Location location, int hour) =>
        BaseTemperature(location) + 3 - Math.Abs(hour - 14) * 6 / 14;

    private static double CalculateDistanceKm(double latitude, double longitude, Location location)
    {
        const double earthRadiusKm = 6371;
        const double radiansPerDegree = Math.PI / 180;
        var latitudeDelta = (location.Latitude - latitude) * radiansPerDegree;
        var longitudeDelta = (location.Longitude - longitude) * radiansPerDegree;
        var haversine = Math.Pow(Math.Sin(latitudeDelta / 2), 2)
            + Math.Cos(latitude * radiansPerDegree) * Math.Cos(location.Latitude * radiansPerDegree)
            * Math.Pow(Math.Sin(longitudeDelta / 2), 2);

        return 2 * earthRadiusKm * Math.Asin(Math.Sqrt(Math.Clamp(haversine, 0, 1)));
    }
}

public sealed record NearbyLocation(Location Location, double DistanceKm);

public sealed record LocationConditions(int TemperatureC, string Summary);

public sealed record LocationForecastDay(DateOnly Date, int LowTemperatureC, int HighTemperatureC, string Summary);

public sealed record LocationForecastHour(DateTimeOffset TimeUtc, int TemperatureC, string Summary);

public sealed record LocationForecastSummary(
    DateOnly StartDate, DateOnly EndDate, int LowTemperatureC, int HighTemperatureC);

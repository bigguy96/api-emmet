namespace SampleApi.Locations;

public static class LocationCatalog
{
    private static readonly Country Canada = new("CA", "Canada");

    public static IReadOnlyList<Location> All { get; } = Array.AsReadOnly<Location>(
    [
        new("toronto", "Toronto", Canada, 43.6532, -79.3832),
        new("vancouver", "Vancouver", Canada, 49.2827, -123.1207),
        new("new-york", "New York", new Country("US", "United States"), 40.7128, -74.0060),
        new("london", "London", new Country("GB", "United Kingdom"), 51.5072, -0.1276)
    ]);

    public static Location? Find(string id) =>
        All.FirstOrDefault(location => location.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
}

public sealed record Location(string Id, string Name, Country Country, double Latitude, double Longitude);

public sealed record Country(string Code, string Name);

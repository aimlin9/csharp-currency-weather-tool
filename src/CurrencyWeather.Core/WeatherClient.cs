using System.Globalization;
using System.Text.Json.Serialization;

namespace CurrencyWeather.Core;

public sealed record WeatherReport(string Place, string Country, double TemperatureC, int HumidityPercent, double WindKmh);

/// <summary>Current weather for a city name, from Open-Meteo (free, no key).</summary>
public sealed class WeatherClient(HttpClient http)
{
    public async Task<WeatherReport> GetCurrentAsync(string city, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(city))
        {
            throw new ArgumentException("Please enter a city name.");
        }

        city = city.Trim();

        // Two calls in sequence: the forecast needs the coordinates the first call returns.
        var geo = await HttpJson.GetAsync<GeocodingResponse>(
            http, $"https://geocoding-api.open-meteo.com/v1/search?count=1&name={Uri.EscapeDataString(city)}", ct);

        var place = geo.Results?.FirstOrDefault()
            ?? throw new ApiException($"No place called \"{city}\" was found.");

        // Invariant culture keeps the decimal point a dot on machines set to use commas.
        var url = string.Create(CultureInfo.InvariantCulture,
            $"https://api.open-meteo.com/v1/forecast?latitude={place.Latitude}&longitude={place.Longitude}&current=temperature_2m,relative_humidity_2m,wind_speed_10m");

        var forecast = await HttpJson.GetAsync<ForecastResponse>(http, url, ct);
        var now = forecast.Current ?? throw new ApiException("The weather service sent no current conditions.");

        return new WeatherReport(place.Name, place.Country ?? "", now.Temperature, now.Humidity, now.WindSpeed);
    }
}

internal sealed record GeocodingResponse([property: JsonPropertyName("results")] List<Place>? Results);

internal sealed record Place(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("country")] string? Country,
    [property: JsonPropertyName("latitude")] double Latitude,
    [property: JsonPropertyName("longitude")] double Longitude);

internal sealed record ForecastResponse([property: JsonPropertyName("current")] CurrentConditions? Current);

internal sealed record CurrentConditions(
    [property: JsonPropertyName("temperature_2m")] double Temperature,
    [property: JsonPropertyName("relative_humidity_2m")] int Humidity,
    [property: JsonPropertyName("wind_speed_10m")] double WindSpeed);

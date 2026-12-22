namespace CurrencyWeather.Tests;

/// <summary>A stand-in for all three real APIs: knows Accra and Kumasi, and nowhere else.</summary>
internal static class FakeApis
{
    private const string Rates = """{"result":"success","rates":{"USD":1,"GHS":15.5}}""";
    private const string Forecast = """{"current":{"temperature_2m":28.4,"relative_humidity_2m":74,"wind_speed_10m":9.7}}""";

    public static StubHandler Working() =>
        new((request, _) => Task.FromResult(StubHandler.JsonResponse(Body(request.RequestUri!))));

    private static string Body(Uri uri) => uri.Host switch
    {
        "open.er-api.com" => Rates,
        "geocoding-api.open-meteo.com" when uri.Query.Contains("name=Accra") => Place("Accra", 5.56, -0.19),
        "geocoding-api.open-meteo.com" when uri.Query.Contains("name=Kumasi") => Place("Kumasi", 6.69, -1.62),
        "geocoding-api.open-meteo.com" => "{}",
        _ => Forecast,
    };

    private static string Place(string name, double lat, double lon) => FormattableString.Invariant(
        $$"""{"results":[{"name":"{{name}}","country":"Ghana","latitude":{{lat}},"longitude":{{lon}}}]}""");
}

using System.Globalization;
using CurrencyWeather.Core;

namespace CurrencyWeather.Tests;

public class WeatherClientTests
{
    private const string Geo = """{"results":[{"name":"Kumasi","country":"Ghana","latitude":6.69,"longitude":-1.62}]}""";
    private const string Forecast = """{"current":{"temperature_2m":28.4,"relative_humidity_2m":74,"wind_speed_10m":9.7}}""";

    // Answers geocoding and forecast requests with different bodies, like the real API.
    private static StubHandler Api(string geocoding = Geo, string forecast = Forecast) =>
        new((request, _) => Task.FromResult(StubHandler.JsonResponse(
            request.RequestUri!.Host.StartsWith("geocoding", StringComparison.Ordinal) ? geocoding : forecast)));

    [Fact]
    public async Task GetCurrent_LooksUpTheCityThenReturnsConditions()
    {
        var handler = Api();

        var report = await new WeatherClient(new HttpClient(handler)).GetCurrentAsync("Kumasi");

        Assert.Equal(new WeatherReport("Kumasi", "Ghana", 28.4, 74, 9.7), report);
        Assert.Equal(2, handler.Requests.Count);
        Assert.Contains("latitude=6.69&longitude=-1.62", handler.Requests[1].AbsoluteUri);
    }

    [Fact]
    public async Task GetCurrent_SendsDotDecimalsEvenOnACommaDecimalMachine()
    {
        var original = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("de-DE");

        try
        {
            var handler = Api();
            await new WeatherClient(new HttpClient(handler)).GetCurrentAsync("Kumasi");

            Assert.Contains("latitude=6.69&longitude=-1.62", handler.Requests[1].AbsoluteUri);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public async Task GetCurrent_EscapesSpacesInTheCityName()
    {
        var handler = Api();

        await new WeatherClient(new HttpClient(handler)).GetCurrentAsync("Cape Coast");

        Assert.Contains("name=Cape%20Coast", handler.Requests[0].AbsoluteUri);
    }

    [Fact]
    public async Task GetCurrent_UnknownCity_ThrowsAFriendlyError()
    {
        var client = new WeatherClient(new HttpClient(Api(geocoding: "{}")));

        var ex = await Assert.ThrowsAsync<ApiException>(() => client.GetCurrentAsync("Nowhereville"));

        Assert.Contains("No place called", ex.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task GetCurrent_BlankCity_ThrowsWithoutCallingTheApi(string city)
    {
        var handler = Api();

        await Assert.ThrowsAsync<ArgumentException>(
            () => new WeatherClient(new HttpClient(handler)).GetCurrentAsync(city));
        Assert.Empty(handler.Requests);
    }
}

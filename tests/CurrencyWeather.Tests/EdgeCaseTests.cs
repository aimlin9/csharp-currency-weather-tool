using System.Net;
using CurrencyWeather.Core;

namespace CurrencyWeather.Tests;

/// <summary>Core edge cases that the first round of tests left open.</summary>
public class EdgeCaseTests
{
    private const string Rates = """{"result":"success","rates":{"USD":1,"GHS":15.5,"ZWL":0}}""";
    private const string Geo = """{"results":[{"name":"Kumasi","country":"Ghana","latitude":6.69,"longitude":-1.62}]}""";

    private static CurrencyClient Currency(string json) => new(new HttpClient(StubHandler.Returning(json)));

    // Geocoding succeeds; the forecast call returns whatever the test supplies.
    private static WeatherClient Weather(HttpResponseMessage forecast) =>
        new(new HttpClient(new StubHandler((request, _) => Task.FromResult(
            request.RequestUri!.Host.StartsWith("geocoding", StringComparison.Ordinal)
                ? StubHandler.JsonResponse(Geo)
                : forecast))));

    [Fact]
    public async Task Convert_SameCurrencyOnBothSides_ReturnsTheSameAmount()
    {
        var result = await Currency(Rates).ConvertAsync(42m, "GHS", "GHS");

        Assert.Equal(1m, result.Rate);
        Assert.Equal(42m, result.Converted);
    }

    [Fact]
    public async Task Convert_ZeroAmount_ReturnsZero()
    {
        var result = await Currency(Rates).ConvertAsync(0m, "USD", "GHS");

        Assert.Equal(0m, result.Converted);
    }

    [Fact]
    public async Task Convert_CodeWithAZeroRate_IsTreatedAsUnknownInsteadOfDividingByZero()
    {
        var ex = await Assert.ThrowsAsync<ApiException>(() => Currency(Rates).ConvertAsync(1m, "ZWL", "USD"));

        Assert.Contains("ZWL", ex.Message);
    }

    [Fact]
    public async Task Convert_EmptyResponseBody_BecomesAFriendlyError()
    {
        var ex = await Assert.ThrowsAsync<ApiException>(() => Currency("null").ConvertAsync(1m, "USD", "GHS"));

        Assert.Contains("empty response", ex.Message);
    }

    [Fact]
    public async Task GetCurrent_ForecastWithoutCurrentConditions_ThrowsAFriendlyError()
    {
        var client = Weather(StubHandler.JsonResponse("{}"));

        var ex = await Assert.ThrowsAsync<ApiException>(() => client.GetCurrentAsync("Kumasi"));

        Assert.Contains("no current conditions", ex.Message);
    }

    [Fact]
    public async Task GetCurrent_ForecastFailsAfterASuccessfulLookup_ReportsTheStatusCode()
    {
        var client = Weather(StubHandler.JsonResponse("{}", HttpStatusCode.ServiceUnavailable));

        var ex = await Assert.ThrowsAsync<ApiException>(() => client.GetCurrentAsync("Kumasi"));

        Assert.Contains("503", ex.Message);
    }
}

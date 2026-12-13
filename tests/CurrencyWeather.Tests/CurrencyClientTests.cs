using CurrencyWeather.Core;

namespace CurrencyWeather.Tests;

public class CurrencyClientTests
{
    private const string Rates = """{"result":"success","rates":{"USD":1,"GHS":15.5,"EUR":0.92}}""";

    private static CurrencyClient ClientReturning(string json) => new(new HttpClient(StubHandler.Returning(json)));

    [Fact]
    public async Task Convert_UsdToGhs_MultipliesByTheRate()
    {
        var result = await ClientReturning(Rates).ConvertAsync(10m, "USD", "GHS");

        Assert.Equal(15.5m, result.Rate);
        Assert.Equal(155m, result.Converted);
    }

    [Fact]
    public async Task Convert_GhsToUsd_UsesTheCrossRateAndNormalizesCodes()
    {
        var result = await ClientReturning(Rates).ConvertAsync(155m, " ghs", "usd ");

        Assert.Equal(("GHS", "USD"), (result.From, result.To));
        Assert.Equal(10m, Math.Round(result.Converted, 2));
    }

    [Fact]
    public async Task Convert_CodeNotInTheTable_ThrowsNamingTheCode()
    {
        var ex = await Assert.ThrowsAsync<ApiException>(
            () => ClientReturning(Rates).ConvertAsync(1m, "USD", "XYZ"));

        Assert.Contains("XYZ", ex.Message);
    }

    [Theory]
    [InlineData("US")]
    [InlineData("USDD")]
    [InlineData("12$")]
    public async Task Convert_BadCodeFormat_ThrowsWithoutCallingTheApi(string code)
    {
        var handler = StubHandler.Returning(Rates);
        var client = new CurrencyClient(new HttpClient(handler));

        await Assert.ThrowsAsync<ArgumentException>(() => client.ConvertAsync(1m, code, "GHS"));
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Convert_NegativeAmount_Throws()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => ClientReturning(Rates).ConvertAsync(-5m, "USD", "GHS"));
    }

    [Fact]
    public async Task Convert_ApiReportsAnError_Throws()
    {
        await Assert.ThrowsAsync<ApiException>(
            () => ClientReturning("""{"result":"error"}""").ConvertAsync(1m, "USD", "GHS"));
    }
}

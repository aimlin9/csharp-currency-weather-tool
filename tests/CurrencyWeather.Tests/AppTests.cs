using CurrencyWeather.Cli;
using CurrencyWeather.Core;

namespace CurrencyWeather.Tests;

/// <summary>Scripted console sessions: each test types exactly what a user would.</summary>
public class AppTests
{
    private static (App App, StringWriter Output) Create(HttpMessageHandler handler, params string[] lines)
    {
        var http = new HttpClient(handler);
        var output = new StringWriter();
        var input = new StringReader(string.Join(Environment.NewLine, lines));

        return (new App(new CurrencyClient(http), new WeatherClient(http), input, output), output);
    }

    private static async Task<string> RunAsync(HttpMessageHandler handler, params string[] lines)
    {
        var (app, output) = Create(handler, lines);
        await app.RunAsync();
        return output.ToString();
    }

    private static int Count(string text, string value) => text.Split(value).Length - 1;

    // ---------- Menu ----------

    [Fact]
    public async Task Quit_ChoosingFour_EndsTheSession()
    {
        var output = await RunAsync(FakeApis.Working(), "4");

        Assert.Equal(1, Count(output, "Choose (1-4):"));
    }

    [Fact]
    public async Task EndOfInput_EndsTheSessionWithoutError()
    {
        var output = await RunAsync(FakeApis.Working());

        Assert.Contains("Currency and Weather Tool", output);
    }

    [Fact]
    public async Task InvalidMenuChoice_AsksAgain()
    {
        var output = await RunAsync(FakeApis.Working(), "9", "4");

        Assert.Contains("Please choose 1 to 4.", output);
        Assert.Equal(2, Count(output, "Choose (1-4):"));
    }

    // ---------- Currency ----------

    [Fact]
    public async Task ConvertCurrency_ValidInput_PrintsConversionAndAttribution()
    {
        var output = await RunAsync(FakeApis.Working(), "1", "100", "GHS", "USD", "4");

        Assert.Contains("100.00 GHS = 6.45 USD", output);
        Assert.Contains("Rates by Exchange Rate API", output);
    }

    [Fact]
    public async Task ConvertCurrency_AmountNotANumber_ExplainsAndMakesNoRequest()
    {
        var handler = FakeApis.Working();

        var output = await RunAsync(handler, "1", "abc", "4");

        Assert.Contains("Please enter a number", output);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task ConvertCurrency_BadCurrencyCode_PrintsTheValidationError()
    {
        var output = await RunAsync(FakeApis.Working(), "1", "100", "US", "GHS", "4");

        Assert.Contains("Error: Currency codes are three letters", output);
    }

    // ---------- Weather ----------

    [Fact]
    public async Task ShowWeather_KnownCity_PrintsConditions()
    {
        var output = await RunAsync(FakeApis.Working(), "2", "Kumasi", "4");

        Assert.Contains("Kumasi, Ghana: 28.4 C, humidity 74%, wind 9.7 km/h", output);
    }

    [Fact]
    public async Task ShowWeather_UnknownCity_PrintsAFriendlyError()
    {
        var output = await RunAsync(FakeApis.Working(), "2", "Nowhereville", "4");

        Assert.Contains("Error: No place called \"Nowhereville\" was found.", output);
    }

    [Fact]
    public async Task ShowWeather_NetworkDown_PrintsConnectionAdviceAndKeepsRunning()
    {
        var offline = new StubHandler((_, _) => throw new HttpRequestException("No such host is known."));

        var output = await RunAsync(offline, "2", "Kumasi", "4");

        Assert.Contains("Check your internet connection", output);
        Assert.Equal(2, Count(output, "Choose (1-4):"));
    }

    // ---------- Compare cities ----------

    [Fact]
    public async Task CompareCities_MixOfKnownAndUnknown_ShowsResultsAndErrorsSideBySide()
    {
        var output = await RunAsync(FakeApis.Working(), "3", "Accra, Nowhereville, Kumasi", "4");

        Assert.Contains("Accra, Ghana: 28.4 C", output);
        Assert.Contains("Kumasi, Ghana: 28.4 C", output);
        Assert.Contains("Nowhereville: No place called", output);
    }

    [Fact]
    public async Task CompareCities_NoCitiesEntered_AsksForAtLeastOne()
    {
        var output = await RunAsync(FakeApis.Working(), "3", " , ", "4");

        Assert.Contains("Please enter at least one city.", output);
    }

    // ---------- Cancellation ----------

    [Fact]
    public void CancelCurrentRequest_WhenIdle_ReturnsFalseSoCtrlCCanCloseTheApp()
    {
        var (app, _) = Create(FakeApis.Working());

        Assert.False(app.CancelCurrentRequest());
    }

    [Fact]
    public async Task CancelCurrentRequest_DuringARequest_PrintsCancelledAndReturnsToTheMenu()
    {
        var requestStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var hangs = new StubHandler(async (_, token) =>
        {
            requestStarted.SetResult();
            await Task.Delay(Timeout.Infinite, token);
            return new HttpResponseMessage();
        });
        var (app, output) = Create(hangs, "2", "Kumasi", "4");

        var session = app.RunAsync();
        await requestStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.True(app.CancelCurrentRequest());
        await session.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Contains("Cancelled.", output.ToString());
        Assert.Equal(2, Count(output.ToString(), "Choose (1-4):"));
    }
}

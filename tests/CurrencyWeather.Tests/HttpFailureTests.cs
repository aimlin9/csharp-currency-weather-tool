using System.Net;
using CurrencyWeather.Core;

namespace CurrencyWeather.Tests;

/// <summary>Each way a request can fail. Both clients share HttpJson, so testing through one covers both.</summary>
public class HttpFailureTests
{
    private static Task<Conversion> Convert(HttpMessageHandler handler, CancellationToken ct = default, TimeSpan? timeout = null)
    {
        var http = new HttpClient(handler) { Timeout = timeout ?? TimeSpan.FromSeconds(10) };
        return new CurrencyClient(http).ConvertAsync(1m, "USD", "GHS", ct);
    }

    // Waits until its token is cancelled, like a server that never answers.
    private static StubHandler NeverResponds() =>
        new(async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return new HttpResponseMessage();
        });

    [Fact]
    public async Task NoInternet_BecomesAFriendlyError()
    {
        var handler = new StubHandler((_, _) => throw new HttpRequestException("No such host is known."));

        var ex = await Assert.ThrowsAsync<ApiException>(() => Convert(handler));

        Assert.Contains("internet connection", ex.Message);
    }

    [Fact]
    public async Task ServerError_ReportsTheStatusCode()
    {
        var ex = await Assert.ThrowsAsync<ApiException>(
            () => Convert(StubHandler.Returning("{}", HttpStatusCode.InternalServerError)));

        Assert.Contains("500", ex.Message);
    }

    [Fact]
    public async Task UnreadableResponse_BecomesAFriendlyError()
    {
        var ex = await Assert.ThrowsAsync<ApiException>(() => Convert(StubHandler.Returning("this is not json")));

        Assert.Contains("could not be read", ex.Message);
    }

    [Fact]
    public async Task SlowServer_TimesOutWithAFriendlyError()
    {
        var ex = await Assert.ThrowsAsync<ApiException>(
            () => Convert(NeverResponds(), timeout: TimeSpan.FromMilliseconds(100)));

        Assert.Contains("too long", ex.Message);
    }

    [Fact]
    public async Task CallerCancels_IsReportedAsCancellationNotAsAnError()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Convert(NeverResponds(), cts.Token));
    }
}

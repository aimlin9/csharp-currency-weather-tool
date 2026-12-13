using System.Text.Json.Serialization;

namespace CurrencyWeather.Core;

public sealed record Conversion(decimal Amount, string From, string To, decimal Rate, decimal Converted);

/// <summary>Converts currencies using ExchangeRate-API's free open endpoint (rates update once a day).</summary>
public sealed class CurrencyClient(HttpClient http)
{
    // One USD-based table gives every pair: rate(from -> to) = rate(to) / rate(from).
    // An unknown code is then simply missing from the table, which gives a clear error.
    private const string RatesUrl = "https://open.er-api.com/v6/latest/USD";

    public async Task<Conversion> ConvertAsync(decimal amount, string from, string to, CancellationToken ct = default)
    {
        if (amount < 0)
        {
            throw new ArgumentException("Amount cannot be negative.");
        }

        // Validate before touching the network, so typos cost no request.
        from = NormalizeCode(from);
        to = NormalizeCode(to);

        var table = await HttpJson.GetAsync<RatesResponse>(http, RatesUrl, ct);

        if (table.Result != "success" || table.Rates is null)
        {
            throw new ApiException("The exchange rate service is unavailable right now. Please try again later.");
        }

        var rate = RateOf(table.Rates, to) / RateOf(table.Rates, from);

        return new Conversion(amount, from, to, rate, amount * rate);
    }

    private static decimal RateOf(Dictionary<string, decimal> rates, string code) =>
        rates.TryGetValue(code, out var rate) && rate > 0
            ? rate
            : throw new ApiException($"Unknown currency code: {code}.");

    private static string NormalizeCode(string code)
    {
        var normalized = code?.Trim().ToUpperInvariant() ?? "";

        return normalized.Length == 3 && normalized.All(char.IsAsciiLetterUpper)
            ? normalized
            : throw new ArgumentException("Currency codes are three letters, for example GHS or USD.");
    }
}

internal sealed record RatesResponse(
    [property: JsonPropertyName("result")] string? Result,
    [property: JsonPropertyName("rates")] Dictionary<string, decimal>? Rates);

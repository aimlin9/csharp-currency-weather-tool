using System.Globalization;
using CurrencyWeather.Core;

// One HttpClient for the whole app: creating one per request can run out of sockets.
using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
http.DefaultRequestHeaders.UserAgent.ParseAdd("csharp-currency-weather-tool/1.0");

var currency = new CurrencyClient(http);
var weather = new WeatherClient(http);

// Ctrl+C cancels the request in progress instead of closing the app.
// With no request running, Ctrl+C closes the app as usual.
CancellationTokenSource? inFlight = null;
Console.CancelKeyPress += (_, e) =>
{
    var cts = inFlight;
    if (cts is null)
    {
        return;
    }

    e.Cancel = true;
    cts.Cancel();
};

Console.WriteLine("Currency and Weather Tool");

var running = true;
while (running)
{
    Console.WriteLine();
    Console.WriteLine("1. Convert currency   2. Current weather   3. Compare cities   4. Quit");

    switch (Prompt("Choose (1-4): "))
    {
        case "1": await ConvertCurrency(); break;
        case "2": await ShowWeather(); break;
        case "3": await CompareCities(); break;
        case "4" or null: running = false; break;
        default: Console.WriteLine("Please choose 1 to 4."); break;
    }
}

async Task ConvertCurrency()
{
    if (!decimal.TryParse(Prompt("Amount: "), NumberStyles.Number, CultureInfo.InvariantCulture, out var amount))
    {
        Console.WriteLine("Please enter a number, for example 100 or 12.50.");
        return;
    }

    var from = Prompt("From currency (e.g. GHS): ") ?? "";
    var to = Prompt("To currency (e.g. USD): ") ?? "";

    await Run(async ct =>
    {
        var c = await currency.ConvertAsync(amount, from, to, ct);
        Console.WriteLine($"{c.Amount:N2} {c.From} = {c.Converted:N2} {c.To}   (1 {c.From} = {c.Rate:0.####} {c.To})");
        Console.WriteLine("Rates by Exchange Rate API: https://www.exchangerate-api.com");
    });
}

async Task ShowWeather()
{
    var city = Prompt("City: ") ?? "";

    await Run(async ct =>
    {
        Console.WriteLine(Describe(await weather.GetCurrentAsync(city, ct)));
        Console.WriteLine("Weather data by Open-Meteo.com");
    });
}

async Task CompareCities()
{
    var cities = (Prompt("Cities, separated by commas (e.g. Accra, Kumasi, Tamale): ") ?? "")
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    if (cities.Length == 0)
    {
        Console.WriteLine("Please enter at least one city.");
        return;
    }

    await Run(async ct =>
    {
        // All lookups start at once, so the total wait is roughly the slowest city, not the sum.
        var lines = await Task.WhenAll(cities.Select(city => LookUp(city, ct)));

        foreach (var line in lines)
        {
            Console.WriteLine(line);
        }

        Console.WriteLine("Weather data by Open-Meteo.com");
    });

    // One unknown city should not hide the results for the others.
    async Task<string> LookUp(string city, CancellationToken ct)
    {
        try
        {
            return Describe(await weather.GetCurrentAsync(city, ct));
        }
        catch (ApiException ex)
        {
            return $"{city}: {ex.Message}";
        }
    }
}

// Runs one request with its own cancellation token and turns every failure into a message.
async Task Run(Func<CancellationToken, Task> request)
{
    // Not disposed on purpose: the Ctrl+C handler may still be using it on another thread.
    var cts = new CancellationTokenSource();
    inFlight = cts;
    Console.WriteLine("Working... (press Ctrl+C to cancel)");

    try
    {
        await request(cts.Token);
    }
    catch (OperationCanceledException) when (cts.IsCancellationRequested)
    {
        Console.WriteLine("Cancelled.");
    }
    catch (Exception ex) when (ex is ApiException or ArgumentException)
    {
        Console.WriteLine($"Error: {ex.Message}");
    }
    finally
    {
        inFlight = null;
    }
}

static string Describe(WeatherReport r) =>
    $"{r.Place}, {r.Country}: {r.TemperatureC:0.#} C, humidity {r.HumidityPercent}%, wind {r.WindKmh:0.#} km/h";

static string? Prompt(string text)
{
    Console.Write(text);
    return Console.ReadLine()?.Trim();
}

using CurrencyWeather.Core;

namespace CurrencyWeather.Cli;

/// <summary>
/// The console menu. Input and output are injected, and Ctrl+C is exposed as
/// CancelCurrentRequest(), so whole sessions can be scripted in tests.
/// </summary>
public sealed class App(CurrencyClient currency, WeatherClient weather, TextReader input, TextWriter output)
{
    private CancellationTokenSource? _inFlight;

    /// <summary>Cancels the request in progress. Returns false when nothing is running.</summary>
    public bool CancelCurrentRequest()
    {
        var cts = Volatile.Read(ref _inFlight);
        if (cts is null)
        {
            return false;
        }

        cts.Cancel();
        return true;
    }

    public async Task RunAsync()
    {
        output.WriteLine("Currency and Weather Tool");

        while (true)
        {
            output.WriteLine();
            output.WriteLine("1. Convert currency   2. Current weather   3. Compare cities   4. Quit");

            switch (Prompt("Choose (1-4): "))
            {
                case "1": await ConvertCurrencyAsync(); break;
                case "2": await ShowWeatherAsync(); break;
                case "3": await CompareCitiesAsync(); break;
                case "4" or null: return;
                default: output.WriteLine("Please choose 1 to 4."); break;
            }
        }
    }

    private async Task ConvertCurrencyAsync()
    {
        if (!decimal.TryParse(Prompt("Amount: "), System.Globalization.NumberStyles.Number,
                System.Globalization.CultureInfo.InvariantCulture, out var amount))
        {
            output.WriteLine("Please enter a number, for example 100 or 12.50.");
            return;
        }

        var from = Prompt("From currency (e.g. GHS): ") ?? "";
        var to = Prompt("To currency (e.g. USD): ") ?? "";

        await RunRequestAsync(async ct =>
        {
            var c = await currency.ConvertAsync(amount, from, to, ct);
            output.WriteLine(FormattableString.Invariant(
                $"{c.Amount:N2} {c.From} = {c.Converted:N2} {c.To}   (1 {c.From} = {c.Rate:0.####} {c.To})"));
            output.WriteLine("Rates by Exchange Rate API: https://www.exchangerate-api.com");
        });
    }

    private async Task ShowWeatherAsync()
    {
        var city = Prompt("City: ") ?? "";

        await RunRequestAsync(async ct =>
        {
            output.WriteLine(Describe(await weather.GetCurrentAsync(city, ct)));
            output.WriteLine("Weather data by Open-Meteo.com");
        });
    }

    private async Task CompareCitiesAsync()
    {
        var cities = (Prompt("Cities, separated by commas (e.g. Accra, Kumasi, Tamale): ") ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (cities.Length == 0)
        {
            output.WriteLine("Please enter at least one city.");
            return;
        }

        await RunRequestAsync(async ct =>
        {
            // All lookups start at once, so the wait is roughly the slowest city, not the sum.
            var lines = await Task.WhenAll(cities.Select(city => LookUpAsync(city, ct)));

            foreach (var line in lines)
            {
                output.WriteLine(line);
            }

            output.WriteLine("Weather data by Open-Meteo.com");
        });
    }

    // One unknown city should not hide the results for the others.
    private async Task<string> LookUpAsync(string city, CancellationToken ct)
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

    // Gives each request its own token and turns every failure into a message.
    private async Task RunRequestAsync(Func<CancellationToken, Task> request)
    {
        // Not disposed on purpose: Ctrl+C may still be reaching for it on another thread.
        var cts = new CancellationTokenSource();
        Volatile.Write(ref _inFlight, cts);
        output.WriteLine("Working... (press Ctrl+C to cancel)");

        try
        {
            await request(cts.Token);
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
            output.WriteLine("Cancelled.");
        }
        catch (Exception ex) when (ex is ApiException or ArgumentException)
        {
            output.WriteLine($"Error: {ex.Message}");
        }
        finally
        {
            Volatile.Write(ref _inFlight, null);
        }
    }

    private static string Describe(WeatherReport r) => FormattableString.Invariant(
        $"{r.Place}, {r.Country}: {r.TemperatureC:0.#} C, humidity {r.HumidityPercent}%, wind {r.WindKmh:0.#} km/h");

    private string? Prompt(string text)
    {
        output.Write(text);
        return input.ReadLine()?.Trim();
    }
}

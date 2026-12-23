# Currency and Weather Tool (C#)

![CI](https://github.com/aimlin9/csharp-currency-weather-tool/actions/workflows/ci.yml/badge.svg)

A .NET 10 console tool that converts currencies and shows the current weather by calling free public APIs. It uses `HttpClient` with `async`/`await`, handles network failures with clear messages, and lets you cancel a request with Ctrl+C.

## Run it

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and an internet connection. No API keys are needed.

```bash
git clone https://github.com/aimlin9/csharp-currency-weather-tool.git
cd csharp-currency-weather-tool
dotnet run --project src/CurrencyWeather.Cli
dotnet test
```

```text
1. Convert currency   2. Current weather   3. Compare cities   4. Quit
Choose (1-4): 1
Amount: 100
From currency (e.g. GHS): GHS
To currency (e.g. USD): USD
Working... (press Ctrl+C to cancel)
100.00 GHS = 6.45 USD   (1 GHS = 0.0645 USD)
```

(Figures depend on the day's rates.)

## When async is useful, and when it is not

**Where it helps in this tool**

- **Waiting on the network.** An HTTP call spends almost all its time waiting for a reply. `await` releases the thread during that wait instead of blocking it.
- **Cancellation.** Every async method takes a `CancellationToken`. Ctrl+C cancels the token, and the request stops cleanly without closing the app. `HttpClient.Timeout` uses the same mechanism to give up on a slow server after 10 seconds.
- **Independent requests at the same time.** "Compare cities" starts every lookup at once and waits with `Task.WhenAll`, so three cities take about as long as the slowest one rather than the sum of all three.

**Where it is unnecessary**

- **CPU work.** Multiplying by a rate, validating a code or formatting output finishes in microseconds. It stays synchronous; wrapping it in `Task.Run` would only add overhead.
- **Steps that depend on each other.** The weather lookup must find a city's coordinates before it can ask for the forecast. Async keeps those two calls from blocking, but it cannot make them faster, because the second needs the first's result.
- **Reading console input.** `Console.ReadLine` stays synchronous. The user is the bottleneck, and there is nothing else for the program to do while it waits.
- **A single request in a console app.** Nothing else is running, so the real gains here are cancellation and timeouts, not speed. In a web server or desktop UI, freeing the thread matters far more, because other requests or the interface can keep working.

Two rules the code follows throughout: it never blocks on a task with `.Result` or `.Wait()`, and it never uses `async void`.

## Design

```text
CurrencyWeather.Cli      App: menu, prompts, cancellation (Program.cs only wires it up)
        │
CurrencyWeather.Core     CurrencyClient, WeatherClient
        │                  └── HttpJson: every HTTP failure → ApiException
     HttpClient          (injected, so tests can replace the network)
```

| Decision | Why |
|---|---|
| `HttpJson` handles every request | Timeouts, no connection, error status codes and unreadable JSON become one friendly `ApiException`. A cancellation the user asked for is let through, so the app can say "Cancelled." instead of "Error". |
| One shared `HttpClient` | Creating a new client per request can exhaust sockets. The shared one also carries the 10-second timeout. |
| One USD rate table for every pair | `from → to = rate(to) / rate(from)`. An unknown code is simply missing from the table, which gives a clear error. |
| Validate before calling the API | A mistyped currency code or blank city costs no request. |
| Invariant culture for coordinates and output | On a machine set to use comma decimals, `6.69` would otherwise become `6,69` in the URL, and results would print differently from machine to machine. |
| Per-city error handling in "Compare cities" | One unknown city shows its own message while the others still show results. |
| `App` takes its input and output as parameters | The whole menu can be tested with scripted sessions. Ctrl+C calls `App.CancelCurrentRequest()`, which tests can call directly. |

## Testing

38 xUnit tests run without the internet. A stub `HttpMessageHandler` replaces the network, and console sessions are scripted through `App`, which takes its input and output as parameters. See [TESTING.md](TESTING.md) for what is and isn't tested, and the refactoring that made the console testable.

| Area | Tests |
|---|---|
| Currency conversion | 8 |
| Edge cases | 6 |
| Network failures | 5 |
| Weather lookup | 6 |
| Console app (scripted sessions) | 13 |

## APIs and attribution

- Exchange rates: [ExchangeRate-API](https://www.exchangerate-api.com) open endpoint. Rates update once a day, and attribution is required.
- Weather and geocoding: [Open-Meteo](https://open-meteo.com), licensed CC BY 4.0.

## Assumptions

- Currency codes are three-letter ISO codes such as GHS or USD, in any letter case.
- Amounts are non-negative and use a dot for decimals. A comma is read as a thousands separator, so `1,000` means one thousand.
- When a city name matches several places, the first result from the geocoding service is used.
- Weather is shown in degrees Celsius and km/h.

## Known limitations

- Rates are once-daily reference rates, not live market prices.
- There is no caching or automatic retry, so every request goes to the network.
- Ambiguous city names cannot be narrowed by country.
- Ctrl+C cancels only a request in progress. At a prompt, it closes the app.
- The tests never call the live APIs, so a provider changing its JSON would only show up when running the app.
- The tool depends on two free services and their rate limits being available.
- English only, console only.

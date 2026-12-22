using CurrencyWeather.Cli;
using CurrencyWeather.Core;

// One HttpClient for the whole app: creating one per request can run out of sockets.
using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
http.DefaultRequestHeaders.UserAgent.ParseAdd("csharp-currency-weather-tool/1.0");

var app = new App(new CurrencyClient(http), new WeatherClient(http), Console.In, Console.Out);

// Ctrl+C cancels the request in progress; with none running, it closes the app as usual.
Console.CancelKeyPress += (_, e) => e.Cancel = app.CancelCurrentRequest();

await app.RunAsync();

# Testing: what is and is not tested

38 xUnit tests run with `dotnet test`, on every push and pull request in CI. None of them touch the internet, a real clock or the machine's regional settings, so they give the same result everywhere.

## How the tests work

- **The network is replaced.** `HttpClient` takes a `StubHandler`, a fake `HttpMessageHandler` that returns whatever each test needs, or throws, or never answers. `FakeApis` builds on it to imitate all three real APIs (exchange rates, geocoding, forecast).
- **Console sessions are scripted.** `App` reads from a `TextReader` and writes to a `TextWriter`, so a test types a full session line by line and checks the printed output.
- **Names describe behaviour.** Every test follows `Method_Scenario_ExpectedResult`, for example `CancelCurrentRequest_DuringARequest_PrintsCancelledAndReturnsToTheMenu`, so a failing test explains itself.

## Refactoring done to make this testable

Before this change, the whole menu lived in top-level `Program.cs` and called `Console` directly, so none of it could be tested.

| Change | Why |
|---|---|
| Menu moved into an `App` class that takes `TextReader`/`TextWriter` | Tests can feed input and read output without a real console. |
| Ctrl+C handling moved into `App.CancelCurrentRequest()` | The console event itself can't be raised in a test, but the method it calls can. Tests use it to cancel a live request. |
| Output formatted with invariant culture | Results read `100.00 GHS = 6.45 USD` on every machine, so expected text doesn't depend on regional settings. |
| `Program.cs` reduced to wiring | What's left is six lines that connect the real console and `HttpClient`. There's no logic left in it to test. |

## What is tested

| Area | Tests | Covers |
|---|---|---|
| Currency conversion | 8 | Both directions, code normalisation, unknown and badly formatted codes, negative amounts, API error responses |
| Edge cases | 6 | Same currency, zero amount, zero rate (no division by zero), empty response body, forecast with no data, failure on the second weather call |
| Network failures | 5 | No connection, server error, unreadable JSON, timeout, and user cancellation, which must not be reported as an error |
| Weather lookup | 6 | City lookup then forecast, dot decimals on a comma-decimal machine, escaped city names, unknown and blank cities |
| Console app | 13 | Menu and quitting, end of input, invalid choices, conversion output, input validation with no wasted request, weather output, offline behaviour, mixed results when comparing cities, and cancelling a request mid-flight |

## What is not tested, and why

| Not tested | Reason | Risk and mitigation |
|---|---|---|
| The live APIs | Real calls would be slow, rate-limited and fail whenever the network does. | If a provider changes its JSON, only running the app would show it. The friendly "could not be read" error at least means it won't crash. |
| `Program.cs` wiring | The `Console.CancelKeyPress` event and real console streams can't be driven from a test. | It is six lines with no branching. It was checked by hand: Ctrl+C during a request prints "Cancelled.", and at a prompt it closes the app. |
| The 10-second timeout value | A test waiting 10 seconds would slow the suite for no extra confidence. | The timeout behaviour is tested with a 100 ms timeout. The value itself is a single setting. |
| That "Compare cities" really runs in parallel | Timing-based tests are flaky on shared CI machines. | The tests check the results, including mixed success and failure. The parallelism is `Task.WhenAll`, a framework guarantee. |
| A Ctrl+C that lands exactly as a request finishes | That race can't be reproduced reliably in a test. | `Volatile` reads and writes, plus a token source that is never disposed, make the worst case a harmless cancel of a finished request. |
| Which place an ambiguous city name resolves to | That is the geocoding provider's choice. | The tool always uses the first match. This is documented as a known limitation. |

## Run them

```bash
dotnet test
```

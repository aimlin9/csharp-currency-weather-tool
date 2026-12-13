using System.Net.Http.Json;
using System.Text.Json;

namespace CurrencyWeather.Core;

/// <summary>
/// The single place where HTTP failures become friendly ApiExceptions, so both clients
/// behave the same way. A cancellation the caller asked for is deliberately let through.
/// </summary>
internal static class HttpJson
{
    public static async Task<T> GetAsync<T>(HttpClient http, string url, CancellationToken ct)
    {
        try
        {
            using var response = await http.GetAsync(url, ct);

            if (!response.IsSuccessStatusCode)
            {
                throw new ApiException($"The service returned an error ({(int)response.StatusCode}). Please try again later.");
            }

            return await response.Content.ReadFromJsonAsync<T>(ct)
                ?? throw new ApiException("The service sent an empty response.");
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            // The caller did not cancel, so this is HttpClient.Timeout firing.
            throw new ApiException("The service took too long to respond. Please try again.", ex);
        }
        catch (HttpRequestException ex)
        {
            throw new ApiException("Could not reach the service. Check your internet connection.", ex);
        }
        catch (JsonException ex)
        {
            throw new ApiException("The service sent a response that could not be read.", ex);
        }
    }
}

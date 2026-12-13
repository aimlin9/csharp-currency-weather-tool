namespace CurrencyWeather.Core;

/// <summary>A call to a remote service failed. The message is written for the user.</summary>
public sealed class ApiException(string message, Exception? inner = null) : Exception(message, inner);

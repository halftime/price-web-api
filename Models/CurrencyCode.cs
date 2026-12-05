namespace price_web_api.Models;

public static class CurrencyCode
{
    public static bool TryNormalize(string? value, out string normalized)
    {
        normalized = value?.Trim().ToUpperInvariant() ?? string.Empty;
        return normalized.Length == 3 && normalized.All(c => c is >= 'A' and <= 'Z');
    }
}

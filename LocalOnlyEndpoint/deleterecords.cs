using Microsoft.EntityFrameworkCore;
using price_web_api.Data;
using price_web_api.Models;

public static partial class LocalOnlyEndpoint
{
    public static async Task<IResult> DeletePriceRecord(string ticker, DateOnly date, PriceContext db, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(ticker))
        {
            return Results.BadRequest("Ticker cannot be empty.");
        }

        var normalizedTicker = ticker.Trim().ToUpperInvariant();
        var deleted = await db.PriceRecords
            .Where(pr => pr.symbol.ToUpper() == normalizedTicker && pr.date == date)
            .ExecuteDeleteAsync(cancellationToken);

        return deleted > 0 ? Results.NoContent() : Results.NotFound();
    }

    public static async Task<IResult> DeleteFxRecord(string baseCurrency, string quoteCurrency, DateOnly date, PriceContext db, CancellationToken cancellationToken)
    {
        if (!CurrencyCode.TryNormalize(baseCurrency, out var normalizedBase)
            || !CurrencyCode.TryNormalize(quoteCurrency, out var normalizedQuote)
            || normalizedBase == normalizedQuote)
        {
            return Results.BadRequest("A pair of different three-letter currency codes is required.");
        }

        var deleted = await db.FxRecords
            .Where(fx => fx.baseCurrency == normalizedBase && fx.quoteCurrency == normalizedQuote && fx.date == date)
            .ExecuteDeleteAsync(cancellationToken);

        return deleted > 0 ? Results.NoContent() : Results.NotFound();
    }
}

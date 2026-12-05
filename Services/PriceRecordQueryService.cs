using Microsoft.EntityFrameworkCore;
using price_web_api.Data;
using price_web_api.Models;

namespace price_web_api.Services;

public interface IPriceRecordQueryService
{
    Task<PriceQueryResult<MinimalPriceRec>> GetPriceRecordAsync(string ticker, DateOnly date, string? currency = null, CancellationToken cancellationToken = default);
    Task<PriceQueryResult<List<MinimalPriceRec>>> GetPriceRecordsByTickerAsync(string ticker, string? currency = null, CancellationToken cancellationToken = default);
}

public sealed record PriceQueryResult<T>(int StatusCode, T? Value = default, string? Error = null);

public sealed class PriceRecordQueryService(PriceContext db) : IPriceRecordQueryService
{
    public async Task<PriceQueryResult<MinimalPriceRec>> GetPriceRecordAsync(string ticker, DateOnly date, string? currency = null, CancellationToken cancellationToken = default)
    {
        if (!CurrencyCode.TryNormalize(currency ?? "EUR", out var targetCurrency))
            return new(400, Error: "Currency must be a three-letter currency code.");

        var normalizedTicker = ticker.Trim().ToUpperInvariant();
        var record = await db.PriceRecords.AsNoTracking()
            .Where(pr => pr.symbol.ToUpper() == normalizedTicker && pr.date == date)
            .FirstOrDefaultAsync(cancellationToken);

        return record is null
            ? new(404, Error: "No price records found.")
            : await ConvertAsync(record, targetCurrency, cancellationToken);
    }

    public async Task<PriceQueryResult<List<MinimalPriceRec>>> GetPriceRecordsByTickerAsync(string ticker, string? currency = null, CancellationToken cancellationToken = default)
    {
        if (!CurrencyCode.TryNormalize(currency ?? "EUR", out var targetCurrency))
            return new(400, Error: "Currency must be a three-letter currency code.");

        var normalizedTicker = ticker.Trim().ToUpperInvariant();
        var records = await db.PriceRecords.AsNoTracking()
            .Where(pr => pr.symbol.ToUpper() == normalizedTicker)
            .OrderBy(pr => pr.date)
            .ToListAsync(cancellationToken);

        if (records.Count == 0)
            return new(404, Error: "No price records found.");

        var converted = new List<MinimalPriceRec>(records.Count);
        foreach (var record in records)
        {
            var result = await ConvertAsync(record, targetCurrency, cancellationToken);
            if (result.StatusCode != 200)
                return new(result.StatusCode, Error: result.Error);
            converted.Add(result.Value!);
        }

        return new(200, converted);
    }

    private async Task<PriceQueryResult<MinimalPriceRec>> ConvertAsync(MinimalPriceRec record, string targetCurrency, CancellationToken cancellationToken)
    {
        if (record.currency == targetCurrency)
            return new(200, record);

        var directRate = await db.FxRecords.AsNoTracking()
            .FirstOrDefaultAsync(fx => fx.baseCurrency == record.currency && fx.quoteCurrency == targetCurrency && fx.date == record.date, cancellationToken);
        var inverseRate = directRate is null
            ? await db.FxRecords.AsNoTracking()
                .FirstOrDefaultAsync(fx => fx.baseCurrency == targetCurrency && fx.quoteCurrency == record.currency && fx.date == record.date, cancellationToken)
            : null;

        if ((directRate?.rate ?? inverseRate?.rate ?? 0) <= 0)
            return new(422, Error: $"No FX rate is available for {record.currency}/{targetCurrency} on {record.date:yyyy-MM-dd}.");

        try
        {
            var convertedPrice = directRate is not null
                ? record.price * directRate.rate
                : record.price / inverseRate!.rate;

            // Conversion affects only the response, never the stored price or currency.
            return new(200, new MinimalPriceRec
            {
                symbol = record.symbol,
                date = record.date,
                price = convertedPrice,
                currency = targetCurrency
            });
        }
        catch (OverflowException)
        {
            return new(422, Error: "The converted price is outside the supported decimal range.");
        }
    }
}

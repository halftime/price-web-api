using Microsoft.EntityFrameworkCore;
using price_web_api.Data;
using price_web_api.Models;

public static partial class LocalOnlyEndpoint
{
    public static async Task<IResult> AddFxRecord(FxRecord? fxRecord, PriceContext db, CancellationToken cancellationToken)
    {
        if (fxRecord is null)
        {
            return Results.BadRequest("Request body is empty or could not be deserialized as FxRecord.");
        }

        if (!CurrencyCode.TryNormalize(fxRecord.baseCurrency, out var baseCurrency)
            || !CurrencyCode.TryNormalize(fxRecord.quoteCurrency, out var quoteCurrency))
        {
            return Results.BadRequest("Base and quote currencies must be three-letter currency codes.");
        }

        if (baseCurrency == quoteCurrency)
        {
            return Results.BadRequest("Base and quote currencies must be different.");
        }

        if (fxRecord.rate <= 0)
        {
            return Results.BadRequest("Rate must be greater than zero.");
        }

        if (fxRecord.date == default)
        {
            return Results.BadRequest("Date is required and must be a valid date.");
        }

        fxRecord.baseCurrency = baseCurrency;
        fxRecord.quoteCurrency = quoteCurrency;

        var existing = await db.FxRecords.FindAsync([baseCurrency, quoteCurrency, fxRecord.date], cancellationToken);
        if (existing is not null)
        {
            existing.rate = fxRecord.rate;
            await db.SaveChangesAsync(cancellationToken);
            return Results.Ok(existing);
        }

        db.FxRecords.Add(fxRecord);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return Results.Conflict("The FX record could not be saved. Retry the submission.");
        }

        return Results.Created($"/fxrecord/{baseCurrency}/{quoteCurrency}/{fxRecord.date:yyyy-MM-dd}", fxRecord);
    }
}

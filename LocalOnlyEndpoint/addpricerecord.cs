
using Microsoft.EntityFrameworkCore;
using price_web_api.Data;
using price_web_api.Models;

public static partial class LocalOnlyEndpoint
{
    public static async Task<IResult> AddPriceRecord(MinimalPriceRec? priceRecord, PriceContext db)
    {
        if (priceRecord == null)
        {
            return Results.BadRequest("Request body is empty or could not be deserialized as MinimalPriceRec.");
        }
        if (priceRecord.price <= 0)
        {
            return Results.BadRequest("Price must be greater than zero.");
        }

        if (!CurrencyCode.TryNormalize(priceRecord.currency, out var currency))
        {
            return Results.BadRequest("Currency must be a three-letter currency code.");
        }

        if (priceRecord.date == default)
        {
            return Results.BadRequest("Date is required and must be a valid date.");
        }

        // Require symbol in the payload
        if (string.IsNullOrWhiteSpace(priceRecord.symbol))
        {
            return Results.BadRequest("Symbol is required in the price record.");
        }

        // Find investment by symbol (case-insensitive)
        var normalizedSymbol = priceRecord.symbol.Trim().ToUpperInvariant();
        var investment = await db.Investments.FirstOrDefaultAsync(i => i.Symbol.ToUpper() == normalizedSymbol);
        if (investment == null)
        {
            return Results.BadRequest($"No investment found with symbol '{priceRecord.symbol}'.");
        }

        priceRecord.symbol = investment.Symbol;
        priceRecord.currency = currency;

        // Keep one price record per symbol and date, including its currency.
        MinimalPriceRec? existingRecord = await db.PriceRecords.FirstOrDefaultAsync(pr => pr.symbol.ToLower() == investment.Symbol.ToLower() && pr.date == priceRecord.date);
        if (existingRecord != null)
        {
            // Conflict: record already exists, do update and return
            existingRecord.price = priceRecord.price;
            existingRecord.currency = priceRecord.currency;
            await db.SaveChangesAsync();
            return Results.Conflict(existingRecord);
        }

        db.PriceRecords.Add(priceRecord);
        try
        {
            int savedchanges = await db.SaveChangesAsync();
            Console.WriteLine($"SaveChangesAsync returned {savedchanges} when adding price record for symbol={priceRecord.symbol} on date={priceRecord.date:yyyy-MM-dd}");
        }
        catch (DbUpdateConcurrencyException ex) // duplicate 
        {
            return Results.Conflict($"A concurrency conflict occurred while adding the price record: {ex.GetBaseException().Message}");
        }
        catch (DbUpdateException ex) // duplicate key 
        {
            return Results.Conflict($"A database update error occurred while adding the price record: {ex.GetBaseException().Message}");
        }
        catch (Exception ex)
        {
            return Results.Problem($"Unexpected error while adding price record: {ex.Message}");
        }

        Console.WriteLine($"Price record added: symbol={priceRecord.symbol}, date={priceRecord.date:yyyy-MM-dd}");
        // Return Created with the correct URI (no named route needed)
        return Results.Created($"/pricerecord/{investment.Symbol}/{priceRecord.date:yyyy-MM-dd}", priceRecord);
    }
}

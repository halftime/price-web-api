using price_web_api.Models;
using price_web_api.Services;

public static partial class RemoteEndPoint
{
    // to confirm date is correctly deserialized from ISO format yyyy-MM-dd
    public static async Task<IResult> GetPriceRecord(string ticker, DateOnly date, IPriceRecordQueryService priceRecordQueryService, string? currency = null)
    {
        ticker = ticker.Trim().ToUpper();
        if (string.IsNullOrWhiteSpace(ticker))
        {
            return Results.BadRequest("Ticker cannot be empty.");
        }

        Console.WriteLine($"received request to get price record for ticker '{ticker}' on date '{date}'");

        var priceRecord = await priceRecordQueryService.GetPriceRecordAsync(ticker, date, currency);

        return ToPriceResult(priceRecord);
    }

    public static async Task<IResult> GetPriceRecordsByTicker(string ticker, IPriceRecordQueryService priceRecordQueryService, string? currency = null)
    {
        ticker = ticker.Trim().ToUpper();
        if (string.IsNullOrWhiteSpace(ticker))
        {
            return Results.BadRequest("Ticker cannot be empty.");
        }

        Console.WriteLine($"received request to get all price records for ticker '{ticker}'");

        var priceRecords = await priceRecordQueryService.GetPriceRecordsByTickerAsync(ticker, currency);
        return ToPriceResult(priceRecords);
    }
}

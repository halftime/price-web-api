using price_web_api.Models;
using price_web_api.Services;

public static partial class RemoteEndPoint
{
    public static async Task<IResult> GetPriceRecordAsXml(string ticker, DateOnly date, IPriceRecordQueryService priceRecordQueryService, string? currency = null)
    {
        ticker = ticker.Trim().ToUpper();
        var priceRecord = await priceRecordQueryService.GetPriceRecordAsync(ticker, date, currency);
        return ToPriceResult(priceRecord, "PriceRecord");
    }

    public static async Task<IResult> GetNonNullPriceAsXml(string ticker, string date, IPriceRecordQueryService priceRecordQueryService, string? currency = null)
    {
        ticker = ticker.Trim().ToUpper();
        if (string.IsNullOrWhiteSpace(ticker))
        {
            return Results.BadRequest("Ticker cannot be empty.");
        }
        if (!DateOnly.TryParse(date, out DateOnly parsedDate))
        {
            return Results.BadRequest("Invalid date format. Please use ISO format yyyy-MM-dd.");
        }

        Console.WriteLine($"received request to get non null price record for ticker '{ticker}' on date '{parsedDate}'");

        var result = await priceRecordQueryService.GetPriceRecordAsync(ticker, parsedDate, currency);
        return ToPriceResult(result, "PriceRecord");
    }

    public static async Task<IResult> GetPriceRecordsByTickerAsXml(string ticker, IPriceRecordQueryService priceRecordQueryService, string? currency = null)
    {
        ticker = ticker.Trim().ToUpper();
        if (string.IsNullOrWhiteSpace(ticker))
        {
            return Results.BadRequest("Ticker cannot be empty.");
        }

        var priceRecords = await priceRecordQueryService.GetPriceRecordsByTickerAsync(ticker, currency);
        return ToPriceResult(priceRecords, "PriceRecords");
    }
}

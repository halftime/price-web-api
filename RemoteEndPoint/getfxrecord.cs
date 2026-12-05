using System.Globalization;
using System.Xml;
using System.Xml.Serialization;
using Microsoft.EntityFrameworkCore;
using price_web_api.Data;
using price_web_api.Models;

public static partial class RemoteEndPoint
{
    public static Task<IResult> GetFxRecord(string baseCurrency, string quoteCurrency, DateOnly date, PriceContext db, CancellationToken cancellationToken)
        => GetFxRecordResultAsync(baseCurrency, quoteCurrency, date, db, asXml: false, cancellationToken);

    public static Task<IResult> GetFxRecordAsXml(string baseCurrency, string quoteCurrency, DateOnly date, PriceContext db, CancellationToken cancellationToken)
        => GetFxRecordResultAsync(baseCurrency, quoteCurrency, date, db, asXml: true, cancellationToken);

    public static Task<IResult> GetFxRecords(PriceContext db, CancellationToken cancellationToken)
        => GetFxRecordsResultAsync(db, asXml: false, cancellationToken);

    public static Task<IResult> GetFxRecordsAsXml(PriceContext db, CancellationToken cancellationToken)
        => GetFxRecordsResultAsync(db, asXml: true, cancellationToken);

    private static async Task<IResult> GetFxRecordsResultAsync(PriceContext db, bool asXml, CancellationToken cancellationToken)
    {
        var records = await db.FxRecords.AsNoTracking()
            .OrderBy(fx => fx.baseCurrency)
            .ThenBy(fx => fx.quoteCurrency)
            .ThenBy(fx => fx.date)
            .ToListAsync(cancellationToken);

        return asXml ? ToFxXmlResult(records, "FxRecords") : Results.Ok(records);
    }

    private static async Task<IResult> GetFxRecordResultAsync(string baseCurrency, string quoteCurrency, DateOnly date, PriceContext db, bool asXml, CancellationToken cancellationToken)
    {
        if (!CurrencyCode.TryNormalize(baseCurrency, out var normalizedBase)
            || !CurrencyCode.TryNormalize(quoteCurrency, out var normalizedQuote)
            || normalizedBase == normalizedQuote)
        {
            return Results.BadRequest("A pair of different three-letter currency codes is required.");
        }

        var record = await db.FxRecords.AsNoTracking()
            .FirstOrDefaultAsync(fx => fx.baseCurrency == normalizedBase && fx.quoteCurrency == normalizedQuote && fx.date == date, cancellationToken);

        if (record is null)
            return Results.NotFound("No FX record found for the requested pair and date.");

        if (!asXml)
            return Results.Ok(record);

        return ToFxXmlResult(record, "FxRecord");
    }

    private static IResult ToFxXmlResult<T>(T value, string root)
    {
        using var writer = new StringWriter(CultureInfo.InvariantCulture);
        // Omit the declaration so StringWriter's UTF-16 encoding does not conflict
        // with the HTTP response's UTF-8 encoding.
        using (var xmlWriter = XmlWriter.Create(writer, new XmlWriterSettings { OmitXmlDeclaration = true }))
        {
            new XmlSerializer(typeof(T), new XmlRootAttribute(root)).Serialize(xmlWriter, value);
        }

        return Results.Content(writer.ToString(), "application/xml");
    }
}

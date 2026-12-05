public static partial class RemoteEndPoint
{
    public static IEndpointRouteBuilder MapRemoteEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("investments", GetInvestments);
        endpoints.MapGet("investment/{ticker}", GetInvestmentByTicker);
        endpoints.MapGet("info.xml/{ticker}", GetInvestmentInfoAsXml);
        endpoints.MapGet("prices/{ticker}", GetPriceRecordsByTicker);
        endpoints.MapGet("prices.xml/{ticker}", GetPriceRecordsByTickerAsXml);
        endpoints.MapGet("pricerecord/{ticker}/{date}", GetPriceRecord);
        endpoints.MapGet("pricerecord.xml/{ticker}/{date}", GetPriceRecordAsXml);
        endpoints.MapGet("nonnullprice.xml/{ticker}/{date}", GetNonNullPriceAsXml);
        endpoints.MapGet("fxrecord/{baseCurrency}/{quoteCurrency}/{date}", GetFxRecord);
        endpoints.MapGet("fxrecord.xml/{baseCurrency}/{quoteCurrency}/{date}", GetFxRecordAsXml);
        endpoints.MapGet("fxrecords", GetFxRecords);
        endpoints.MapGet("fxrecords.xml", GetFxRecordsAsXml);
        return endpoints;
    }
}

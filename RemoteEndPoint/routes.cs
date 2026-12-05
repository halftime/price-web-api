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
        return endpoints;
    }
}

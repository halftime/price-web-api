public static partial class LocalOnlyEndpoint
{
    public static IEndpointRouteBuilder MapLocalOnlyEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var local = endpoints.MapGroup("").AddEndpointFilter<LocalNetworkOnlyFilter>();
        local.MapPost("addpricerecord", AddPriceRecord);
        local.MapPost("addfxrecord", AddFxRecord);
        local.MapPost("addfund", AddFund);
        local.MapPost("addmetal", AddMetal);
        local.MapDelete("pricerecord/{ticker}/{date}", DeletePriceRecord);
        local.MapDelete("fxrecord/{baseCurrency}/{quoteCurrency}/{date}", DeleteFxRecord);
        return endpoints;
    }
}

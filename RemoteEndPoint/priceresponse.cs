using System.Xml.Serialization;
using price_web_api.Services;

public static partial class RemoteEndPoint
{
    private static IResult ToPriceResult<T>(PriceQueryResult<T> result, string? xmlRoot = null)
    {
        if (result.StatusCode != 200)
        {
            return result.StatusCode switch
            {
                400 => Results.BadRequest(result.Error),
                404 => Results.NotFound(result.Error),
                422 => Results.UnprocessableEntity(result.Error),
                _ => Results.Problem(result.Error)
            };
        }

        if (xmlRoot is null)
            return Results.Ok(result.Value);

        var serializer = new XmlSerializer(typeof(T), new XmlRootAttribute(xmlRoot));
        using var writer = new StringWriter();
        serializer.Serialize(writer, result.Value);
        return Results.Content(writer.ToString(), "application/xml");
    }
}

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace price_web_api.Models;

internal static class PriceFormatting
{
    public static string Format(decimal value)
        => decimal.Round(value, 2, MidpointRounding.AwayFromZero).ToString("F2", CultureInfo.InvariantCulture);
}

public sealed class PriceJsonConverter : JsonConverter<decimal>
{
    // Keep the standard decimal input handling and its full precision.
    public override decimal Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => JsonSerializer.Deserialize<decimal>(ref reader, options);

    public override void Write(Utf8JsonWriter writer, decimal value, JsonSerializerOptions options)
        => writer.WriteRawValue(PriceFormatting.Format(value));
}

using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Globalization;
using System.Text.Json.Serialization;
using System.Xml.Serialization;

namespace price_web_api.Models;

public class FxRecord
{
    [Required, MaxLength(3)]
    public required string baseCurrency { get; set; }

    [Required, MaxLength(3)]
    public required string quoteCurrency { get; set; }

    [XmlIgnore]
    public required DateOnly date { get; set; }

    [NotMapped]
    [JsonIgnore]
    [XmlElement("date")]
    public string DateString
    {
        get => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        set => date = DateOnly.ParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    // One unit of baseCurrency equals rate units of quoteCurrency.
    [Column(TypeName = "decimal(18,8)")]
    public required decimal rate { get; set; }
}

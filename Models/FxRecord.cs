using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace price_web_api.Models;

public class FxRecord
{
    [Required, MaxLength(3)]
    public required string baseCurrency { get; set; }

    [Required, MaxLength(3)]
    public required string quoteCurrency { get; set; }

    public required DateOnly date { get; set; }

    // One unit of baseCurrency equals rate units of quoteCurrency.
    [Column(TypeName = "decimal(18,8)")]
    public required decimal rate { get; set; }
}

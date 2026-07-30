using System.ComponentModel.DataAnnotations;

namespace TARS_BACKEND.Models;

public class PricingRule
{
    public int Id { get; set; }

    [MaxLength(80)]
    public string FromProvince { get; set; } = null!;

    [MaxLength(80)]
    public string ToProvince { get; set; } = null!;

    public decimal BasePrice { get; set; }

    public decimal BaseWeight { get; set; } = 1m;

    public decimal PricePerKg { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

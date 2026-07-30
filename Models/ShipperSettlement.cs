namespace TARS_BACKEND.Models;

public class ShipperSettlement
{
    public long Id { get; set; }

    public long ShipperId { get; set; }

    public User Shipper { get; set; } = null!;

    public DateOnly SettlementDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);

    public int TotalPicked { get; set; }

    public int TotalDelivered { get; set; }

    public int TotalFailed { get; set; }

    public decimal TotalCodCollected { get; set; }

    public decimal EstimatedSalary { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

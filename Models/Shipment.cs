using System.ComponentModel.DataAnnotations;

namespace TARS_BACKEND.Models;

public class Shipment
{
    public int Id { get; set; }
    [Required]
    public string TrackingNumber { get; set; } = null!;
    public string Sender { get; set; } = null!;
    public string Recipient { get; set; } = null!;
    public string Status { get; set; } = "Created";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

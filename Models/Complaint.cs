using System.ComponentModel.DataAnnotations;

namespace TARS_BACKEND.Models;

public class Complaint
{
    public int Id { get; set; }

    public long OrderId { get; set; }

    public Order Order { get; set; } = null!;

    public long CreatorId { get; set; }

    public User Creator { get; set; } = null!;

    public long? HandlerId { get; set; }

    public User? Handler { get; set; }

    [MaxLength(30)]
    public string Type { get; set; } = "USER_TO_SHIPPER";

    [MaxLength(160)]
    public string Title { get; set; } = null!;

    public string Content { get; set; } = null!;

    public string? Resolution { get; set; }

    [MaxLength(20)]
    public string Status { get; set; } = "PENDING";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

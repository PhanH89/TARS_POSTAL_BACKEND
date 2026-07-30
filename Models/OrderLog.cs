using System.ComponentModel.DataAnnotations;

namespace TARS_BACKEND.Models;

public class OrderLog
{
    public long Id { get; set; }

    public long OrderId { get; set; }

    public Order Order { get; set; } = null!;

    public long ActorId { get; set; }

    public User? Actor { get; set; }

    [MaxLength(64)]
    public string Action { get; set; } = null!;

    [MaxLength(20)]
    public string? FromBranchId { get; set; }

    public Branch? FromBranch { get; set; }

    [MaxLength(20)]
    public string? ToBranchId { get; set; }

    public Branch? ToBranch { get; set; }

    [MaxLength(255)]
    public string? Note { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

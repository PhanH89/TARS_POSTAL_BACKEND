using System.ComponentModel.DataAnnotations;

namespace TARS_BACKEND.Models;

public class Notification
{
    public long Id { get; set; }

    public long UserId { get; set; }

    public User User { get; set; } = null!;

    public long? OrderId { get; set; }

    public Order? Order { get; set; }

    [MaxLength(150)]
    public string Title { get; set; } = null!;

    [MaxLength(500)]
    public string Message { get; set; } = null!;

    public bool IsRead { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

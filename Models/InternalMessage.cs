using System.ComponentModel.DataAnnotations;

namespace TARS_BACKEND.Models;

public class InternalMessage
{
    public long Id { get; set; }

    public long SenderId { get; set; }

    public User Sender { get; set; } = null!;

    public long ReceiverId { get; set; }

    public User Receiver { get; set; } = null!;

    [MaxLength(1000)]
    public string Content { get; set; } = null!;

    public bool IsRead { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

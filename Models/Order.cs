using System.ComponentModel.DataAnnotations;

namespace TARS_BACKEND.Models;

public class Order
{
    public long Id { get; set; }

    [MaxLength(32)]
    public string OrderCode { get; set; } = null!;

    public long UserId { get; set; }

    public User User { get; set; } = null!;

    [MaxLength(160)]
    public string SenderName { get; set; } = null!;

    [MaxLength(16)]
    public string SenderPhone { get; set; } = null!;

    [MaxLength(80)]
    public string SenderProvince { get; set; } = null!;

    [MaxLength(240)]
    public string SenderAddress { get; set; } = null!;

    [MaxLength(10)]
    public string SenderPincode { get; set; } = null!;

    [MaxLength(160)]
    public string ReceiverName { get; set; } = null!;

    [MaxLength(16)]
    public string ReceiverPhone { get; set; } = null!;

    [MaxLength(80)]
    public string ReceiverProvince { get; set; } = null!;

    [MaxLength(240)]
    public string ReceiverAddress { get; set; } = null!;

    [MaxLength(10)]
    public string ReceiverPincode { get; set; } = null!;

    public decimal Weight { get; set; }

    public decimal Length { get; set; }

    public decimal Width { get; set; }

    public decimal Height { get; set; }

    public decimal VolumeWeight { get; set; }

    public decimal ShippingFee { get; set; }

    [MaxLength(20)]
    public string PaymentPayer { get; set; } = PaymentPayers.Sender;

    public bool IsCod { get; set; }

    public decimal CodAmount { get; set; }

    [MaxLength(20)]
    public string PickupType { get; set; } = PickupTypes.PostOffice;

    public string? ImagesBeforePack { get; set; }

    public string? ImagesAfterPack { get; set; }

    public string? ProofDeliveryImages { get; set; }

    [MaxLength(20)]
    public string? CurrentBranchId { get; set; }

    public Branch? CurrentBranch { get; set; }

    public long? PickupShipperId { get; set; }

    public User? PickupShipper { get; set; }

    public long? DeliveryShipperId { get; set; }

    public User? DeliveryShipper { get; set; }

    [MaxLength(32)]
    public string Status { get; set; } = OrderStatuses.WaitingPickup;

    [MaxLength(500)]
    public string? CancelNote { get; set; }

    [MaxLength(32)]
    public string SlaStatus { get; set; } = SlaStatuses.OnTrack;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime DeadlineAt { get; set; } = DateTime.UtcNow.AddDays(5);

    public DateTime? DeliveredAt { get; set; }

    public int Version { get; set; } = 1;

    public ICollection<OrderLog> Logs { get; set; } = new List<OrderLog>();

    public ICollection<Complaint> Complaints { get; set; } = new List<Complaint>();

    public ICollection<Notification> Notifications { get; set; } = new List<Notification>();
}

public static class OrderStatuses
{
    public const string WaitingPickup = "WAITING_PICKUP";
    public const string PickedUp = "PICKED_UP";
    public const string InTransit = "IN_TRANSIT";
    public const string ArrivedAtBranch = "ARRIVED_AT_BRANCH";
    public const string WaitingDelivery = "WAITING_DELIVERY";
    public const string Delivered = "DELIVERED";
    public const string Cancelled = "CANCELLED";

    public static readonly HashSet<string> All = new(StringComparer.OrdinalIgnoreCase)
    {
        WaitingPickup,
        PickedUp,
        InTransit,
        ArrivedAtBranch,
        WaitingDelivery,
        Delivered,
        Cancelled
    };
}

public static class SlaStatuses
{
    public const string OnTrack = "ON_TRACK";
    public const string Warning = "WARNING";
    public const string Overdue = "OVERDUE";
}

public static class PaymentPayers
{
    public const string Sender = "SENDER";
    public const string Receiver = "RECEIVER";
}

public static class PickupTypes
{
    public const string PostOffice = "POST_OFFICE";
    public const string ShipperPickup = "SHIPPER_PICKUP";
}

using System.ComponentModel.DataAnnotations;

namespace TARS_BACKEND.DTOs;

public class CreateOrderDto : IValidatableObject
{
    [Required]
    public string SenderName { get; set; } = null!;

    [Required]
    public string SenderPhone { get; set; } = null!;

    [Required]
    public string SenderProvince { get; set; } = null!;

    [Required]
    public string SenderAddress { get; set; } = null!;

    [Required]
    public string SenderPincode { get; set; } = null!;

    [Required]
    public string ReceiverName { get; set; } = null!;

    [Required]
    public string ReceiverPhone { get; set; } = null!;

    [Required]
    public string ReceiverProvince { get; set; } = null!;

    [Required]
    public string ReceiverAddress { get; set; } = null!;

    [Required]
    public string ReceiverPincode { get; set; } = null!;

    public decimal Weight { get; set; }

    public decimal Length { get; set; }

    public decimal Width { get; set; }

    public decimal Height { get; set; }

    public string PaymentPayer { get; set; } = "SENDER";

    public bool IsCod { get; set; }

    public decimal CodAmount { get; set; }

    public string PickupType { get; set; } = "POST_OFFICE";

    public string? ImagesBeforePack { get; set; }

    public string? CurrentBranchId { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Weight <= 0)
        {
            yield return new ValidationResult("Weight must be greater than 0.", new[] { nameof(Weight) });
        }

        if (Length <= 0)
        {
            yield return new ValidationResult("Length must be greater than 0.", new[] { nameof(Length) });
        }

        if (Width <= 0)
        {
            yield return new ValidationResult("Width must be greater than 0.", new[] { nameof(Width) });
        }

        if (Height <= 0)
        {
            yield return new ValidationResult("Height must be greater than 0.", new[] { nameof(Height) });
        }
    }
}

public record OrderResponseDto(
    long Id,
    string OrderCode,
    long UserId,
    string SenderName,
    string SenderPhone,
    string SenderProvince,
    string SenderAddress,
    string SenderPincode,
    string ReceiverName,
    string ReceiverPhone,
    string ReceiverProvince,
    string ReceiverAddress,
    string ReceiverPincode,
    decimal Weight,
    decimal Length,
    decimal Width,
    decimal Height,
    decimal VolumeWeight,
    decimal ShippingFee,
    string PaymentPayer,
    bool IsCod,
    decimal CodAmount,
    string PickupType,
    string? CurrentBranchId,
    string Status,
    string SlaStatus,
    long? PickupShipperId,
    long? DeliveryShipperId,
    DateTime CreatedAt,
    DateTime DeadlineAt,
    DateTime? DeliveredAt,
    int Version);

public record PublicTrackingDto(
    string OrderCode,
    string SenderName,
    string SenderPhone,
    string ReceiverName,
    string ReceiverPhone,
    string Status,
    string SlaStatus,
    DateTime CreatedAt,
    IEnumerable<OrderLogResponseDto> Logs);

public record PickupOrderDto(
    int Version,
    string? BranchId,
    bool CompleteMissingSteps,
    string? Note);

public record TransferOrderDto(
    int Version,
    [Required] string FromBranchId,
    [Required] string ToBranchId,
    bool CompleteMissingSteps,
    string? Note);

public record ConfirmBranchArrivalDto(
    int Version,
    [Required] string BranchId,
    bool CompleteMissingSteps,
    string? Note);

public record AssignDeliveryDto(
    int Version,
    bool CompleteMissingSteps,
    string? Note);

public record OrderLogResponseDto(
    long Id,
    string Action,
    long ActorId,
    string? FromBranchId,
    string? ToBranchId,
    string? Note,
    DateTime CreatedAt);

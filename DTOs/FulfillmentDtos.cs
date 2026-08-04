using System.ComponentModel.DataAnnotations;

namespace TARS_BACKEND.DTOs;

public class EstimatePricingDto : IValidatableObject
{
    [Required]
    public string FromProvince { get; set; } = null!;

    [Required]
    public string ToProvince { get; set; } = null!;

    public decimal Weight { get; set; }

    public decimal Length { get; set; }

    public decimal Width { get; set; }

    public decimal Height { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Weight <= 0) yield return new ValidationResult("Weight must be greater than 0.", new[] { nameof(Weight) });
        if (Length <= 0) yield return new ValidationResult("Length must be greater than 0.", new[] { nameof(Length) });
        if (Width <= 0) yield return new ValidationResult("Width must be greater than 0.", new[] { nameof(Width) });
        if (Height <= 0) yield return new ValidationResult("Height must be greater than 0.", new[] { nameof(Height) });
    }
}

public record EstimatePricingResponseDto(
    decimal VolumeWeight,
    decimal BillableWeight,
    decimal BasePrice,
    decimal BaseWeight,
    decimal PricePerKg,
    decimal ShippingFee);

public record DeliveryProofDto(
    int Version,
    [Required] IReadOnlyList<string> ProofDeliveryImages,
    bool PaymentSucceeded,
    string PaymentProvider,
    [Required] string PaymentTransactionCode,
    bool CompleteMissingSteps,
    string? Note);

public record ShipperCompleteDeliveryDto(
    [Required] string OrderCode,
    int Version,
    [Required] IReadOnlyList<string> ProofDeliveryImages,
    bool PaymentSucceeded,
    string PaymentProvider,
    [Required] string PaymentTransactionCode,
    bool CompleteMissingSteps,
    string? Note);

public record QrCodeResponseDto(
    string OrderCode,
    string Svg);

public record VietQrResponseDto(
    string OrderCode,
    decimal Amount,
    string Description,
    string ImageUrl);

public record PrintLabelDto(
    string OrderCode,
    string SenderName,
    string SenderPhone,
    string SenderAddress,
    string ReceiverName,
    string ReceiverPhone,
    string ReceiverAddress,
    decimal ShippingFee,
    string PaymentPayer,
    bool IsCod,
    decimal CodAmount,
    string QrSvg);

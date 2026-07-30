using System.ComponentModel.DataAnnotations;

namespace TARS_BACKEND.DTOs;

public record AdminOrderQueryDto(
    string? Search,
    string? Status,
    string? SortBy,
    string? SortDirection,
    int Page = 1,
    int PageSize = 50);

public record AdminOrderDashboardDto(
    AdminOrderStatsDto Stats,
    IReadOnlyList<OrderResponseDto> Orders,
    int Page,
    int PageSize,
    int Total);

public record AdminScanOrderDto(
    int Version,
    bool CompleteMissingSteps,
    string? Note);

public record AdminTransferByCodeDto(
    int Version,
    string? ToBranchId,
    bool CompleteMissingSteps,
    string? Note);

public record AdminAssignDeliveryDto(
    int Version,
    long AssigneeId,
    bool CompleteMissingSteps,
    string? Note);

public record AdminDeliveryListDto(
    IReadOnlyList<OrderResponseDto> Waiting,
    IReadOnlyList<OrderResponseDto> Completed);

public record AdminAccountQueryDto(
    string? Search,
    string? Role,
    string? Status);

public record UpdateAccountStatusDto(
    [Required] string Status);

public record ResetPasswordDto(
    [Required] string NewPassword);

public record AdminPricingEstimateDto(
    [Required] string SenderProvince,
    [Required] string ReceiverProvince,
    decimal Weight,
    decimal Length,
    decimal Width,
    decimal Height,
    decimal DistanceKm,
    decimal VolumeDivisor = 6000m,
    decimal PricePerKm = 10m);

public record AdminPricingEstimateResponseDto(
    decimal VolumeWeight,
    decimal BillableWeight,
    decimal BasePrice,
    decimal BaseWeight,
    decimal PricePerKg,
    decimal WeightFee,
    decimal DistanceKm,
    decimal DistanceFee,
    decimal ShippingFee);

public record AdminDirectoryUserDto(
    long Id,
    string FullName,
    string? Email,
    string PhoneNumber,
    string BranchId,
    string Pincode);

public record SendInternalMessageDto(
    long ReceiverId,
    [Required] string Content);

public record InternalMessageDto(
    long Id,
    long SenderId,
    string SenderName,
    long ReceiverId,
    string ReceiverName,
    string Content,
    bool IsRead,
    DateTime CreatedAt);

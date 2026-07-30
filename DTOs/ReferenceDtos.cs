using System.ComponentModel.DataAnnotations;

namespace TARS_BACKEND.DTOs;

public record BranchDto(
    string Id,
    string BranchName,
    string PhoneNumber,
    string Province,
    string Address,
    string Pincode);

public record CreateBranchDto(
    [Required] string Id,
    [Required] string BranchName,
    [Required] string PhoneNumber,
    [Required] string Province,
    [Required] string Address,
    [Required] string Pincode);

public record PricingRuleDto(
    int Id,
    string FromProvince,
    string ToProvince,
    decimal BasePrice,
    decimal BaseWeight,
    decimal PricePerKg,
    DateTime UpdatedAt);

public record UpsertPricingRuleDto(
    [Required] string FromProvince,
    [Required] string ToProvince,
    decimal BasePrice,
    decimal BaseWeight,
    decimal PricePerKg);

using System.ComponentModel.DataAnnotations;

namespace TARS_BACKEND.DTOs;

public record LoginRequestDto(
    [Required] string Username,
    [Required] string Password);

public record RegisterRequestDto(
    [Required] string Password,
    [Required] string PhoneNumber,
    [Required] string FullName,
    string? Email,
    string? Role,
    string? BranchId);

public record AuthResponseDto(
    string Token,
    UserResponseDto User);

public record UserResponseDto(
    long Id,
    string PhoneNumber,
    string? Email,
    string FullName,
    string Role,
    string? BranchId,
    string Status);

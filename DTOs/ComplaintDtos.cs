using System.ComponentModel.DataAnnotations;

namespace TARS_BACKEND.DTOs;

public record CreateComplaintDto(
    long OrderId,
    [Required] string Type,
    [Required] string Title,
    [Required] string Content);

public record ResolveComplaintDto(
    [Required] string Status,
    string? Resolution);

public record ComplaintResponseDto(
    int Id,
    long OrderId,
    long CreatorId,
    long? HandlerId,
    string Type,
    string Title,
    string Content,
    string? Resolution,
    string Status,
    DateTime CreatedAt);

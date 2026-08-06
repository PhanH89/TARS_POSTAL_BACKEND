using Microsoft.EntityFrameworkCore;
using TARS_BACKEND.Data;
using TARS_BACKEND.DTOs;
using TARS_BACKEND.Models;

namespace TARS_BACKEND.Services;

public interface IComplaintService
{
    Task<ComplaintResponseDto> CreateAsync(CreateComplaintDto request, long creatorId, string? creatorRole);
    Task<IReadOnlyList<ComplaintResponseDto>> GetAllAsync();
    Task<ComplaintResponseDto> ResolveAsync(int id, ResolveComplaintDto request, long handlerId);
}

public class ComplaintService : IComplaintService
{
    private readonly ApplicationDbContext _db;

    public ComplaintService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<ComplaintResponseDto> CreateAsync(CreateComplaintDto request, long creatorId, string? creatorRole)
    {
        var order = await _db.Orders.AsNoTracking().SingleOrDefaultAsync(o => o.Id == request.OrderId);
        if (order is null)
        {
            throw new KeyNotFoundException("Order was not found.");
        }

        var canCreate = creatorRole?.Equals(UserRoles.Admin, StringComparison.OrdinalIgnoreCase) == true
            || order.UserId == creatorId
            || order.PickupShipperId == creatorId
            || order.DeliveryShipperId == creatorId;

        if (!canCreate)
        {
            throw new UnauthorizedAccessException("You cannot create a complaint for this order.");
        }

        var complaint = new Complaint
        {
            OrderId = request.OrderId,
            CreatorId = creatorId,
            Type = request.Type.Trim().ToUpperInvariant(),
            Title = request.Title.Trim(),
            Content = request.Content.Trim(),
            Status = "PENDING"
        };

        _db.Complaints.Add(complaint);
        await _db.SaveChangesAsync();
        return ToDto(complaint);
    }

    public async Task<IReadOnlyList<ComplaintResponseDto>> GetAllAsync()
    {
        return await _db.Complaints.AsNoTracking()
            .OrderByDescending(c => c.CreatedAt)
            .Select(c => ToDto(c))
            .ToListAsync();
    }

    public async Task<ComplaintResponseDto> ResolveAsync(int id, ResolveComplaintDto request, long handlerId)
    {
        var complaint = await _db.Complaints.SingleOrDefaultAsync(c => c.Id == id);
        if (complaint is null)
        {
            throw new KeyNotFoundException("Complaint was not found.");
        }

        complaint.HandlerId = handlerId;
        complaint.Status = request.Status.Trim().ToUpperInvariant();
        complaint.Resolution = request.Resolution;
        await _db.SaveChangesAsync();
        return ToDto(complaint);
    }

    private static ComplaintResponseDto ToDto(Complaint complaint)
    {
        return new ComplaintResponseDto(
            complaint.Id,
            complaint.OrderId,
            complaint.CreatorId,
            complaint.HandlerId,
            complaint.Type,
            complaint.Title,
            complaint.Content,
            complaint.Resolution,
            complaint.Status,
            complaint.CreatedAt);
    }
}

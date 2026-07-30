using Microsoft.EntityFrameworkCore;
using TARS_BACKEND.Data;
using TARS_BACKEND.DTOs;
using TARS_BACKEND.Models;

namespace TARS_BACKEND.Services;

public interface IDashboardService
{
    Task<ShipperStatsDto> GetShipperStatsAsync(long shipperId, DateTime from, DateTime to);
    Task<AdminOrderStatsDto> GetAdminOrderStatsAsync();
}

public class DashboardService : IDashboardService
{
    private readonly ApplicationDbContext _db;

    public DashboardService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<ShipperStatsDto> GetShipperStatsAsync(long shipperId, DateTime from, DateTime to)
    {
        var logs = _db.OrderLogs.AsNoTracking()
            .Where(l => l.ActorId == shipperId && l.CreatedAt >= from && l.CreatedAt <= to);

        var totalPicked = await logs.CountAsync(l => l.Action == "SCAN_PICKUP");
        var totalDelivered = await logs.CountAsync(l => l.Action == "DELIVERED_SUCCESS");
        var totalFailed = await logs.CountAsync(l => l.Action == "CANCEL");
        var totalCodCollected = await _db.Orders.AsNoTracking()
            .Where(o => o.DeliveryShipperId == shipperId && o.DeliveredAt >= from && o.DeliveredAt <= to && o.IsCod)
            .SumAsync(o => o.CodAmount);
        var estimatedSalary = totalPicked * 3000m + totalDelivered * 7000m;

        return new ShipperStatsDto(shipperId, from, to, totalPicked, totalDelivered, totalFailed, totalCodCollected, estimatedSalary);
    }

    public async Task<AdminOrderStatsDto> GetAdminOrderStatsAsync()
    {
        var orders = _db.Orders.AsNoTracking();
        return new AdminOrderStatsDto(
            await orders.CountAsync(),
            await orders.CountAsync(o => o.Status == OrderStatuses.WaitingPickup),
            await orders.CountAsync(o => o.Status == OrderStatuses.PickedUp),
            await orders.CountAsync(o => o.Status == OrderStatuses.InTransit),
            await orders.CountAsync(o => o.Status == OrderStatuses.ArrivedAtBranch),
            await orders.CountAsync(o => o.Status == OrderStatuses.WaitingDelivery),
            await orders.CountAsync(o => o.Status == OrderStatuses.Delivered),
            await orders.CountAsync(o => o.Status == OrderStatuses.Cancelled),
            await orders.CountAsync(o => o.SlaStatus == SlaStatuses.Warning),
            await orders.CountAsync(o => o.SlaStatus == SlaStatuses.Overdue));
    }
}

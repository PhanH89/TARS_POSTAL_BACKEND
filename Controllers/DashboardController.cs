using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TARS_BACKEND.Helpers;
using TARS_BACKEND.Models;
using TARS_BACKEND.Services;

namespace TARS_BACKEND.Controllers;

[ApiController]
[Route("api/dashboard")]
[Authorize]
public class DashboardController : ControllerBase
{
    private readonly IDashboardService _dashboardService;

    public DashboardController(IDashboardService dashboardService)
    {
        _dashboardService = dashboardService;
    }

    [HttpGet("shipper")]
    [Authorize(Roles = $"{UserRoles.Shipper},{UserRoles.Admin}")]
    public async Task<IActionResult> GetShipperStats([FromQuery] DateTime? from, [FromQuery] DateTime? to, [FromQuery] long? shipperId)
    {
        var currentUserId = User.GetUserId();
        if (currentUserId is null)
        {
            return Unauthorized();
        }

        var targetShipperId = User.IsInRole(UserRoles.Admin) && shipperId.HasValue ? shipperId.Value : currentUserId.Value;
        var end = to ?? DateTime.UtcNow;
        var start = from ?? end.AddDays(-30);
        return Ok(await _dashboardService.GetShipperStatsAsync(targetShipperId, start, end));
    }

    [HttpGet("admin/orders")]
    [Authorize(Roles = UserRoles.Admin)]
    public async Task<IActionResult> GetAdminOrderStats()
    {
        return Ok(await _dashboardService.GetAdminOrderStatsAsync());
    }
}

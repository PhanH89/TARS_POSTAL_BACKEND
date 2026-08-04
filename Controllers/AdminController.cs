using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TARS_BACKEND.Data;
using TARS_BACKEND.DTOs;
using TARS_BACKEND.Helpers;
using TARS_BACKEND.Models;
using TARS_BACKEND.Services;

namespace TARS_BACKEND.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Roles = UserRoles.Admin)]
public class AdminController : ControllerBase
{
    private readonly IAdminService _adminService;
    private readonly IAuthService _authService;
    private readonly IReferenceDataService _referenceDataService;

    public AdminController(IAdminService adminService, IAuthService authService, IReferenceDataService referenceDataService)
    {
        _adminService = adminService;
        _authService = authService;
        _referenceDataService = referenceDataService;
    }

    [HttpGet("orders/dashboard")]
    [HttpGet("dashboard")]
    public async Task<IActionResult> GetOrderDashboard([FromQuery] AdminOrderQueryDto query)
    {
        var adminId = User.GetUserId();
        return adminId is null ? Unauthorized() : Ok(await _adminService.GetOrderDashboardAsync(query, adminId.Value));
    }

    [HttpGet("orders/export.xlsx")]
    public async Task<IActionResult> ExportOrders([FromQuery] AdminOrderQueryDto query)
    {
        var adminId = User.GetUserId();
        if (adminId is null)
        {
            return Unauthorized();
        }

        var bytes = await _adminService.ExportOrdersXlsxAsync(query, adminId.Value);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "orders.xlsx");
    }

    [HttpGet("orders/lookup/{orderCode}")]
    public async Task<IActionResult> LookupOrder(string orderCode, [FromServices] IOrderService orderService)
    {
        var result = await orderService.TrackAsync(orderCode);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost("scan/{orderCode}/receive")]
    public async Task<IActionResult> ScanReceive(string orderCode, [FromBody] AdminScanOrderDto request)
    {
        var adminId = User.GetUserId();
        if (adminId is null)
        {
            return Unauthorized();
        }

        try
        {
            return Ok(await _adminService.ScanReceiveAsync(orderCode, request, adminId.Value));
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    [HttpPost("scan/{orderCode}/send")]
    public async Task<IActionResult> ScanSend(string orderCode, [FromBody] AdminTransferByCodeDto request)
    {
        var adminId = User.GetUserId();
        if (adminId is null)
        {
            return Unauthorized();
        }

        try
        {
            return Ok(await _adminService.ScanSendAsync(orderCode, request, adminId.Value));
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    [HttpPost("scan/{orderCode}/arrival")]
    public async Task<IActionResult> ScanArrival(string orderCode, [FromBody] AdminScanOrderDto request)
    {
        var adminId = User.GetUserId();
        if (adminId is null)
        {
            return Unauthorized();
        }

        try
        {
            return Ok(await _adminService.ScanArrivalAsync(orderCode, request, adminId.Value));
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    [HttpPost("scan/{orderCode}/assign-delivery")]
    public async Task<IActionResult> AssignDelivery(string orderCode, [FromBody] AdminAssignDeliveryDto request)
    {
        var adminId = User.GetUserId();
        if (adminId is null)
        {
            return Unauthorized();
        }

        try
        {
            return Ok(await _adminService.AssignDeliveryAsync(orderCode, request, adminId.Value));
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    [HttpGet("delivery-list")]
    public async Task<IActionResult> GetDeliveryList()
    {
        var adminId = User.GetUserId();
        return adminId is null ? Unauthorized() : Ok(await _adminService.GetDeliveryListAsync(adminId.Value));
    }

    [HttpGet("accounts")]
    [HttpGet("users")]
    public async Task<IActionResult> GetBranchAccounts([FromQuery] AdminAccountQueryDto query)
    {
        var adminId = User.GetUserId();
        return adminId is null ? Unauthorized() : Ok(await _adminService.GetBranchAccountsAsync(query, adminId.Value));
    }

    [HttpPost("accounts/shippers")]
    public async Task<IActionResult> CreateBranchShipper([FromBody] RegisterRequestDto request)
    {
        var adminId = User.GetUserId();
        return adminId is null ? Unauthorized() : Ok(await _adminService.CreateBranchShipperAsync(request, adminId.Value));
    }

    [HttpPut("accounts/{userId:long}/status")]
    public async Task<IActionResult> UpdateAccountStatus(long userId, [FromBody] UpdateAccountStatusDto request)
    {
        var adminId = User.GetUserId();
        if (adminId is null)
        {
            return Unauthorized();
        }

        try
        {
            return Ok(await _adminService.UpdateAccountStatusAsync(userId, request, adminId.Value));
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    [HttpPost("accounts/{userId:long}/reset-password")]
    public async Task<IActionResult> ResetAccountPassword(long userId, [FromBody] ResetPasswordDto request)
    {
        var adminId = User.GetUserId();
        if (adminId is null)
        {
            return Unauthorized();
        }

        try
        {
            return Ok(await _adminService.ResetAccountPasswordAsync(userId, request, adminId.Value));
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    [HttpDelete("accounts/{userId:long}")]
    public async Task<IActionResult> DeleteAccount(long userId)
    {
        var adminId = User.GetUserId();
        if (adminId is null)
        {
            return Unauthorized();
        }

        try
        {
            await _adminService.DeleteAccountAsync(userId, adminId.Value);
            return NoContent();
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    [HttpPost("pricing/estimate")]
    public async Task<IActionResult> EstimatePricing([FromBody] AdminPricingEstimateDto request)
    {
        return Ok(await _adminService.EstimatePricingAsync(request));
    }

    [HttpGet("internal/directory")]
    public async Task<IActionResult> GetAdminDirectory([FromQuery] string? pincode)
    {
        var adminId = User.GetUserId();
        return adminId is null ? Unauthorized() : Ok(await _adminService.GetAdminDirectoryAsync(adminId.Value, pincode));
    }

    [HttpPost("internal/messages")]
    public async Task<IActionResult> SendInternalMessage([FromBody] SendInternalMessageDto request)
    {
        var adminId = User.GetUserId();
        return adminId is null ? Unauthorized() : Ok(await _adminService.SendInternalMessageAsync(request, adminId.Value));
    }

    [HttpGet("internal/messages/{otherAdminId:long}")]
    public async Task<IActionResult> GetConversation(long otherAdminId)
    {
        var adminId = User.GetUserId();
        return adminId is null ? Unauthorized() : Ok(await _adminService.GetConversationAsync(otherAdminId, adminId.Value));
    }

    [HttpPost("users")]
    public async Task<IActionResult> CreateUser([FromBody] RegisterRequestDto request)
    {
        return Ok(await _authService.RegisterAsync(request, allowRoleSelection: true));
    }

    [HttpGet("branches")]
    public async Task<IActionResult> GetBranches()
    {
        return Ok(await _referenceDataService.GetBranchesAsync());
    }

    [HttpPost("branches")]
    public async Task<IActionResult> CreateBranch([FromBody] CreateBranchDto request)
    {
        return Ok(await _referenceDataService.CreateBranchAsync(request));
    }

    [HttpGet("pricing-rules")]
    [HttpGet("pricing")]
    public async Task<IActionResult> GetPricingRules()
    {
        return Ok(await _referenceDataService.GetPricingRulesAsync());
    }

    [HttpPut("pricing-rules")]
    [HttpPut("pricing")]
    public async Task<IActionResult> UpsertPricingRule([FromBody] UpsertPricingRuleDto request)
    {
        return Ok(await _referenceDataService.UpsertPricingRuleAsync(request));
    }

    [HttpGet("sla")]
    public async Task<IActionResult> GetSlaAlerts([FromServices] ApplicationDbContext db)
    {
        var now = DateTime.UtcNow;
        var orders = await db.Orders.AsNoTracking()
            .Where(o => o.Status != OrderStatuses.Delivered
                && o.Status != OrderStatuses.Cancelled
                && (o.SlaStatus == SlaStatuses.Warning || o.SlaStatus == SlaStatuses.Overdue || o.DeadlineAt < now))
            .OrderBy(o => o.DeadlineAt)
            .Select(o => new
            {
                o.Id,
                o.OrderCode,
                o.Status,
                SlaStatus = o.DeadlineAt < now ? SlaStatuses.Overdue : o.SlaStatus,
                o.DeadlineAt,
                o.CurrentBranchId,
                o.DeliveryShipperId
            })
            .ToListAsync();

        return Ok(orders);
    }
}

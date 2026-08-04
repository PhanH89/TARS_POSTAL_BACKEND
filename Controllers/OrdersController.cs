using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TARS_BACKEND.DTOs;
using TARS_BACKEND.Helpers;
using TARS_BACKEND.Models;
using TARS_BACKEND.Services;

namespace TARS_BACKEND.Controllers;

[ApiController]
[Route("api/[controller]")]
public class OrdersController : ControllerBase
{
    private readonly IOrderService _orderService;

    public OrdersController(IOrderService orderService)
    {
        _orderService = orderService;
    }

    [HttpGet]
    [Authorize(Roles = UserRoles.Admin)]
    public async Task<IActionResult> GetAll()
    {
        return Ok(await _orderService.GetAllAsync(User.GetRole(), User.GetUserId()));
    }

    [HttpGet("{id:long}")]
    [Authorize]
    public async Task<IActionResult> Get(long id)
    {
        var order = await _orderService.GetByIdAsync(id, User.GetRole(), User.GetUserId());
        return order is null ? NotFound() : Ok(order);
    }

    [HttpPost]
    [Authorize(Roles = UserRoles.User)]
    public async Task<IActionResult> Create([FromBody] CreateOrderDto request)
    {
        var order = await _orderService.CreateAsync(request, User.GetUserId());
        return CreatedAtAction(nameof(Get), new { id = order.Id }, order);
    }

    [HttpPost("estimate")]
    [AllowAnonymous]
    public async Task<IActionResult> EstimatePricing([FromBody] EstimatePricingDto request)
    {
        return Ok(await _orderService.EstimatePricingAsync(request));
    }

    [HttpGet("{orderCode}/qr.svg")]
    [AllowAnonymous]
    public async Task<IActionResult> GetQrSvg(string orderCode)
    {
        try
        {
            return Content(await _orderService.GenerateQrSvgAsync(orderCode), "image/svg+xml");
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    [HttpGet("{orderCode}/vietqr")]
    [Authorize(Roles = $"{UserRoles.Shipper},{UserRoles.Admin}")]
    public async Task<IActionResult> GetVietQr(string orderCode)
    {
        try
        {
            return Ok(await _orderService.GenerateVietQrAsync(orderCode));
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    [HttpGet("{orderCode}/print-label")]
    [Authorize]
    public async Task<IActionResult> GetPrintLabel(string orderCode)
    {
        var label = await _orderService.GetPrintLabelAsync(orderCode);
        return label is null ? NotFound() : Ok(label);
    }

    [HttpGet("{orderCode}/print-label.pdf")]
    [Authorize]
    public async Task<IActionResult> GetPrintLabelPdf(string orderCode)
    {
        var pdf = await _orderService.GetPrintLabelPdfAsync(orderCode);
        return pdf is null ? NotFound() : File(pdf, "application/pdf", $"{orderCode}-label.pdf");
    }

    [HttpPost("scan/{orderCode}/pickup")]
    [Authorize(Roles = $"{UserRoles.Shipper},{UserRoles.Admin}")]
    public async Task<IActionResult> MarkPickedUp(string orderCode, [FromBody] PickupOrderDto request)
    {
        var userId = User.GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        try
        {
            return Ok(await _orderService.MarkPickedUpAsync(orderCode, request, userId.Value, User.GetBranchId(), User.GetRole()));
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    [HttpPost("{id:long}/transfer")]
    [Authorize(Roles = UserRoles.Admin)]
    public async Task<IActionResult> TransferToBranch(long id, [FromBody] TransferOrderDto request)
    {
        var userId = User.GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        try
        {
            return Ok(await _orderService.TransferToBranchAsync(id, request, userId.Value));
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    [HttpPost("{id:long}/arrive-branch")]
    [Authorize(Roles = UserRoles.Admin)]
    public async Task<IActionResult> ConfirmBranchArrival(long id, [FromBody] ConfirmBranchArrivalDto request)
    {
        var userId = User.GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        try
        {
            return Ok(await _orderService.ConfirmBranchArrivalAsync(id, request, userId.Value));
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    [HttpPost("scan/{orderCode}/assign-delivery")]
    [Authorize(Roles = $"{UserRoles.Shipper},{UserRoles.Admin}")]
    public async Task<IActionResult> AssignDelivery(string orderCode, [FromBody] AssignDeliveryDto request)
    {
        var userId = User.GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        try
        {
            return Ok(await _orderService.AssignDeliveryAsync(orderCode, request, userId.Value, User.GetBranchId(), User.GetRole()));
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    [HttpPost("scan/{orderCode}/deliver")]
    [Authorize(Roles = $"{UserRoles.Shipper},{UserRoles.Admin}")]
    public async Task<IActionResult> DeliverWithProof(string orderCode, [FromBody] DeliveryProofDto request)
    {
        var userId = User.GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        try
        {
            return Ok(await _orderService.DeliverWithProofAsync(orderCode, request, userId.Value, User.GetBranchId(), User.GetRole()));
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }

    [HttpGet("track/{orderCode}")]
    [AllowAnonymous]
    public async Task<IActionResult> Track(string orderCode)
    {
        var result = await _orderService.TrackAsync(orderCode);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpGet("search")]
    [AllowAnonymous]
    public async Task<IActionResult> Search([FromQuery] string orderCode)
    {
        if (string.IsNullOrWhiteSpace(orderCode))
        {
            return BadRequest("orderCode is required.");
        }

        var result = await _orderService.TrackAsync(orderCode.Trim());
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost("qr-scan")]
    [AllowAnonymous]
    public async Task<IActionResult> QrScan([FromBody] QrScanRequestDto request)
    {
        var result = await _orderService.TrackAsync(request.OrderCode.Trim());
        return result is null ? NotFound() : Ok(result);
    }

    [HttpPost("create")]
    [Authorize(Roles = UserRoles.User)]
    public async Task<IActionResult> CreateOrder([FromBody] CreateUserOrderDto dto)
    {
        long? userId = User.GetUserId();
        if (userId == null)
            return Unauthorized("Không thể xác thực thông tin người dùng.");

        var order = await _orderService.CreateUserOrderAsync(userId.Value, dto);
        return Ok(new { message = "Tạo đơn hàng thành công", orderCode = order.OrderCode, orderId = order.Id });
    }

    [HttpGet("mine")]
    [Authorize(Roles = UserRoles.User)]
    public async Task<IActionResult> GetMyOrders()
    {
        long? userId = User.GetUserId();
        if (userId == null)
            return Unauthorized("Không thể xác thực thông tin người dùng.");

        var orders = await _orderService.GetMyOrdersAsync(userId.Value);
        return Ok(orders);
    }

    [HttpDelete("{id:long}")]
    [Authorize(Roles = UserRoles.User)]
    public async Task<IActionResult> Cancel(long id, [FromBody] CancelOrderDto? request)
    {
        long? userId = User.GetUserId();
        if (userId == null)
            return Unauthorized("KhÃ´ng thá»ƒ xÃ¡c thá»±c thÃ´ng tin ngÆ°á»i dÃ¹ng.");

        try
        {
            return Ok(await _orderService.CancelAsync(id, userId.Value, request?.Note));
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
    }
}

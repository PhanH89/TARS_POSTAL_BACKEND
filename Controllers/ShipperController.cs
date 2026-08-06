using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TARS_BACKEND.DTOs;
using TARS_BACKEND.Helpers;
using TARS_BACKEND.Models;
using TARS_BACKEND.Services;

namespace TARS_BACKEND.Controllers;

[ApiController]
[Route("api/shipper")]
[Authorize(Roles = UserRoles.Shipper)]
public class ShipperController : ControllerBase
{
    private readonly IOrderService _orderService;

    public ShipperController(IOrderService orderService)
    {
        _orderService = orderService;
    }

    [HttpPost("pickup-batch")]
    public async Task<IActionResult> PickupBatch([FromBody] BatchOrderCodesDto request)
    {
        var userId = User.GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        return Ok(await _orderService.PickupBatchAsync(request, userId.Value, User.GetBranchId(), User.GetRole()));
    }

    [HttpPost("start-delivery-batch")]
    public async Task<IActionResult> StartDeliveryBatch([FromBody] BatchOrderCodesDto request)
    {
        var userId = User.GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        return Ok(await _orderService.StartDeliveryBatchAsync(request, userId.Value, User.GetBranchId(), User.GetRole()));
    }

    [HttpPost("complete-delivery")]
    public async Task<IActionResult> CompleteDelivery([FromBody] ShipperCompleteDeliveryDto request)
    {
        var userId = User.GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        var proof = new DeliveryProofDto(
            request.Version,
            request.ProofDeliveryImages,
            request.PaymentSucceeded,
            request.PaymentProvider,
            request.PaymentTransactionCode,
            request.CompleteMissingSteps,
            request.Note);

        return Ok(await _orderService.DeliverWithProofAsync(request.OrderCode, proof, userId.Value, User.GetBranchId(), User.GetRole()));
    }
}

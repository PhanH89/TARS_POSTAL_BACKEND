using Microsoft.EntityFrameworkCore;
using QRCoder;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using TARS_BACKEND.Data;
using TARS_BACKEND.DTOs;
using TARS_BACKEND.Helpers;
using TARS_BACKEND.Models;

namespace TARS_BACKEND.Services;

public interface IOrderService
{
    Task<OrderResponseDto> CreateAsync(CreateOrderDto request, long? actorId);
    Task<IReadOnlyList<OrderResponseDto>> GetAllAsync(string? role, long? actorId);
    Task<OrderResponseDto?> GetByIdAsync(long id, string? role, long? actorId);
    Task<PublicTrackingDto?> TrackAsync(string orderCode);
    Task<EstimatePricingResponseDto> EstimatePricingAsync(EstimatePricingDto request);
    Task<string> GenerateQrSvgAsync(string orderCode);
    Task<VietQrResponseDto> GenerateVietQrAsync(string orderCode);
    Task<PrintLabelDto?> GetPrintLabelAsync(string orderCode);
    Task<byte[]?> GetPrintLabelPdfAsync(string orderCode);
    Task<OrderResponseDto> MarkPickedUpAsync(string orderCode, PickupOrderDto request, long actorId, string? actorBranchId, string? actorRole);
    Task<OrderResponseDto> TransferToBranchAsync(long id, TransferOrderDto request, long adminId);
    Task<OrderResponseDto> ConfirmBranchArrivalAsync(long id, ConfirmBranchArrivalDto request, long adminId);
    Task<OrderResponseDto> AssignDeliveryAsync(string orderCode, AssignDeliveryDto request, long actorId, string? branchId, string? actorRole);
    Task<OrderResponseDto> DeliverWithProofAsync(string orderCode, DeliveryProofDto request, long actorId, string? branchId, string? actorRole);
    Task<Order> CreateUserOrderAsync(long userId, CreateUserOrderDto dto);
    Task<List<Order>> GetMyOrdersAsync(long userId);
    Task<OrderResponseDto> CancelAsync(long id, long actorId, string? note);
    Task<IReadOnlyList<OrderResponseDto>> PickupBatchAsync(BatchOrderCodesDto request, long actorId, string? branchId, string? actorRole);
    Task<IReadOnlyList<OrderResponseDto>> StartDeliveryBatchAsync(BatchOrderCodesDto request, long actorId, string? branchId, string? actorRole);
}

public class OrderService : IOrderService
{
    private static readonly string[] FulfillmentFlow =
    {
        OrderStatuses.WaitingPickup,
        OrderStatuses.PickedUp,
        OrderStatuses.InTransit,
        OrderStatuses.ArrivedAtBranch,
        OrderStatuses.WaitingDelivery,
        OrderStatuses.Delivered
    };

    private readonly ApplicationDbContext _db;
    private readonly ISlaScheduler _slaScheduler;

    public OrderService(ApplicationDbContext db, ISlaScheduler slaScheduler)
    {
        _db = db;
        _slaScheduler = slaScheduler;
    }

    public async Task<OrderResponseDto> CreateAsync(CreateOrderDto request, long? actorId)
    {
        if (actorId is null)
        {
            throw new UnauthorizedAccessException("Authenticated user is required.");
        }

        ValidateCreateOrder(request);

        await using var transaction = await _db.Database.BeginTransactionAsync();

        var order = new Order
        {
            OrderCode = $"PENDING-{Guid.NewGuid():N}",
            UserId = actorId.Value,
            SenderName = request.SenderName.Trim(),
            SenderPhone = request.SenderPhone.Trim(),
            SenderProvince = request.SenderProvince.Trim(),
            SenderAddress = request.SenderAddress.Trim(),
            SenderPincode = request.SenderPincode.Trim(),
            ReceiverName = request.ReceiverName.Trim(),
            ReceiverPhone = request.ReceiverPhone.Trim(),
            ReceiverProvince = request.ReceiverProvince.Trim(),
            ReceiverAddress = request.ReceiverAddress.Trim(),
            ReceiverPincode = request.ReceiverPincode.Trim(),
            Weight = request.Weight,
            Length = request.Length,
            Width = request.Width,
            Height = request.Height,
            PaymentPayer = request.PaymentPayer.Trim().ToUpperInvariant(),
            IsCod = request.IsCod,
            CodAmount = request.CodAmount,
            PickupType = request.PickupType.Trim().ToUpperInvariant(),
            ImagesBeforePack = request.ImagesBeforePack,
            CurrentBranchId = request.CurrentBranchId,
            Status = OrderStatuses.WaitingPickup,
            SlaStatus = SlaStatuses.OnTrack,
            CreatedAt = DateTime.UtcNow,
            DeadlineAt = DateTime.UtcNow.AddDays(5)
        };

        order.VolumeWeight = Math.Round((order.Length * order.Width * order.Height) / 6000m, 2);
        order.ShippingFee = await CalculateShippingFeeAsync(order);

        _db.Orders.Add(order);
        await _db.SaveChangesAsync();

        order.OrderCode = $"TARS{DateTime.UtcNow:yyMMdd}{Base36.EncodePadded(order.Id, 5)}";
        order.Logs.Add(new OrderLog
        {
            ActorId = actorId.Value,
            Action = "CREATE",
            FromBranchId = null,
            ToBranchId = order.CurrentBranchId,
            Note = "Order created and code generated."
        });

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        await _slaScheduler.ScheduleWarningAsync(order.Id, TimeSpan.FromDays(3));

        return ToDto(order, shouldMask: false);
    }

    public async Task<IReadOnlyList<OrderResponseDto>> GetAllAsync(string? role, long? actorId)
    {
        if (!IsAdmin(role))
        {
            if (actorId is null)
            {
                throw new UnauthorizedAccessException("Authenticated user is required.");
            }

            return await _db.Orders
                .AsNoTracking()
                .Where(o => o.UserId == actorId.Value || o.PickupShipperId == actorId.Value || o.DeliveryShipperId == actorId.Value)
                .OrderByDescending(o => o.CreatedAt)
                .Select(o => ToDto(o, ShouldMask(role)))
                .ToListAsync();
        }

        var shouldMask = ShouldMask(role);
        return await _db.Orders
            .AsNoTracking()
            .OrderByDescending(o => o.CreatedAt)
            .Select(o => ToDto(o, shouldMask))
            .ToListAsync();
    }

    public async Task<OrderResponseDto?> GetByIdAsync(long id, string? role, long? actorId)
    {
        var order = await _db.Orders.AsNoTracking().SingleOrDefaultAsync(o => o.Id == id);
        if (order is null)
        {
            return null;
        }

        if (!IsAdmin(role) && (actorId is null || (order.UserId != actorId.Value && order.PickupShipperId != actorId.Value && order.DeliveryShipperId != actorId.Value)))
        {
            return null;
        }

        return order is null ? null : ToDto(order, ShouldMask(role));
    }

    public async Task<PublicTrackingDto?> TrackAsync(string orderCode)
    {
        var order = await _db.Orders
            .AsNoTracking()
            .Include(o => o.Logs.OrderBy(l => l.CreatedAt))
            .SingleOrDefaultAsync(o => o.OrderCode == orderCode);

        if (order is null)
        {
            return null;
        }

        return new PublicTrackingDto(
            order.OrderCode,
            DataMasking.MaskName(order.SenderName),
            DataMasking.MaskPhone(order.SenderPhone),
            DataMasking.MaskName(order.ReceiverName),
            DataMasking.MaskPhone(order.ReceiverPhone),
            order.Status,
            order.SlaStatus,
            order.CreatedAt,
            order.Logs.Select(ToLogDto));
    }

    public async Task<EstimatePricingResponseDto> EstimatePricingAsync(EstimatePricingDto request)
    {
        var volumeWeight = Math.Round((request.Length * request.Width * request.Height) / 6000m, 2);
        var billableWeight = Math.Max(request.Weight, volumeWeight);
        var rule = await _db.PricingRules.AsNoTracking()
            .SingleOrDefaultAsync(p => p.FromProvince == request.FromProvince && p.ToProvince == request.ToProvince);

        var basePrice = rule?.BasePrice ?? 15000m;
        var baseWeight = rule?.BaseWeight ?? 1m;
        var pricePerKg = rule?.PricePerKg ?? 5000m;
        var shippingFee = Math.Round(basePrice + Math.Max(0, billableWeight - baseWeight) * pricePerKg, 0);

        return new EstimatePricingResponseDto(volumeWeight, billableWeight, basePrice, baseWeight, pricePerKg, shippingFee);
    }

    public async Task<string> GenerateQrSvgAsync(string orderCode)
    {
        var exists = await _db.Orders.AsNoTracking().AnyAsync(o => o.OrderCode == orderCode);
        if (!exists)
        {
            throw new KeyNotFoundException("Order was not found.");
        }

        using var qrGenerator = new QRCodeGenerator();
        using var qrData = qrGenerator.CreateQrCode(orderCode, QRCodeGenerator.ECCLevel.Q);
        var qrCode = new SvgQRCode(qrData);
        return qrCode.GetGraphic(4);
    }

    public async Task<VietQrResponseDto> GenerateVietQrAsync(string orderCode)
    {
        var order = await _db.Orders.AsNoTracking().SingleOrDefaultAsync(o => o.OrderCode == orderCode);
        if (order is null)
        {
            throw new KeyNotFoundException("Order was not found.");
        }

        var amount = order.IsCod ? order.CodAmount + order.ShippingFee : order.ShippingFee;
        var description = Uri.EscapeDataString($"TARS {order.OrderCode}");
        var bankBin = "970436";
        var accountNo = "123456789";
        var imageUrl = $"https://img.vietqr.io/image/{bankBin}-{accountNo}-compact2.png?amount={amount:0}&addInfo={description}&accountName=TARS%20POSTAL";
        return new VietQrResponseDto(order.OrderCode, amount, Uri.UnescapeDataString(description), imageUrl);
    }

    public async Task<PrintLabelDto?> GetPrintLabelAsync(string orderCode)
    {
        var order = await _db.Orders.AsNoTracking().SingleOrDefaultAsync(o => o.OrderCode == orderCode);
        if (order is null)
        {
            return null;
        }

        var qrSvg = await GenerateQrSvgAsync(orderCode);
        return new PrintLabelDto(
            order.OrderCode,
            DataMasking.MaskName(order.SenderName),
            DataMasking.MaskPhone(order.SenderPhone),
            $"{order.SenderAddress}, {order.SenderProvince} {order.SenderPincode}",
            DataMasking.MaskName(order.ReceiverName),
            DataMasking.MaskPhone(order.ReceiverPhone),
            $"{order.ReceiverAddress}, {order.ReceiverProvince} {order.ReceiverPincode}",
            order.ShippingFee,
            order.PaymentPayer,
            order.IsCod,
            order.CodAmount,
            qrSvg);
    }

    public async Task<byte[]?> GetPrintLabelPdfAsync(string orderCode)
    {
        var order = await _db.Orders.AsNoTracking().SingleOrDefaultAsync(o => o.OrderCode == orderCode);
        if (order is null)
        {
            return null;
        }

        return BuildMarketplaceLabelPdf(order);
    }

    public async Task<OrderResponseDto> MarkPickedUpAsync(string orderCode, PickupOrderDto request, long actorId, string? actorBranchId, string? actorRole)
    {
        var order = await _db.Orders.SingleOrDefaultAsync(o => o.OrderCode == orderCode);
        if (order is null)
        {
            throw new KeyNotFoundException("Order was not found.");
        }

        ApplyConcurrencyCheck(order, request.Version);
        EnsureOrderCanBeChanged(order, actorId);
        EnsureReadyForTarget(order, OrderStatuses.WaitingPickup, OrderStatuses.PickedUp, actorRole, request.CompleteMissingSteps);

        var branchId = request.BranchId ?? actorBranchId ?? order.CurrentBranchId;
        if (branchId is null)
        {
            throw new BadHttpRequestException("BranchId is required when marking an order as picked up.");
        }

        await EnsureBranchExistsAsync(branchId);

        order.Status = OrderStatuses.PickedUp;
        order.CurrentBranchId = branchId;
        order.PickupShipperId = actorId;
        order.Version++;
        order.Logs.Add(new OrderLog
        {
            ActorId = actorId,
            Action = "PICKED_UP",
            FromBranchId = order.CurrentBranchId,
            ToBranchId = branchId,
            Note = request.Note ?? "Order picked up by shipper or accepted at post office."
        });

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new BadHttpRequestException("Order was already updated by another request.");
        }

        return ToDto(order, shouldMask: true);
    }

    public async Task<OrderResponseDto> TransferToBranchAsync(long id, TransferOrderDto request, long adminId)
    {
        var order = await _db.Orders.SingleOrDefaultAsync(o => o.Id == id);
        if (order is null)
        {
            throw new KeyNotFoundException("Order was not found.");
        }

        ApplyConcurrencyCheck(order, request.Version);
        EnsureOrderCanBeChanged(order, adminId);

        var fromBranch = await GetBranchAsync(request.FromBranchId);
        var toBranch = await GetBranchAsync(request.ToBranchId);
        var adminName = await GetActorNameAsync(adminId);
        EnsureReadyForTarget(order, OrderStatuses.PickedUp, OrderStatuses.InTransit, UserRoles.Admin, request.CompleteMissingSteps);
        CompleteMissingPickupForAdmin(order, request.FromBranchId, adminId, adminName);

        if (order.CurrentBranchId != request.FromBranchId)
        {
            throw new BadHttpRequestException("FromBranchId must match the order current branch.");
        }

        if (fromBranch.Pincode == toBranch.Pincode)
        {
            throw new BadHttpRequestException("Destination branch pincode must be different from source branch pincode.");
        }

        order.Status = OrderStatuses.InTransit;
        order.Version++;
        order.Logs.Add(new OrderLog
        {
            ActorId = adminId,
            Action = "BRANCH_OUTBOUND",
            FromBranchId = request.FromBranchId,
            ToBranchId = request.ToBranchId,
            Note = request.Note ?? $"Transfer from pincode {fromBranch.Pincode} to {toBranch.Pincode}. Actor={adminName}."
        });

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new BadHttpRequestException("Order was already updated by another request.");
        }

        return ToDto(order, shouldMask: false);
    }

    public async Task<OrderResponseDto> ConfirmBranchArrivalAsync(long id, ConfirmBranchArrivalDto request, long adminId)
    {
        var order = await _db.Orders.Include(o => o.Logs).SingleOrDefaultAsync(o => o.Id == id);
        if (order is null)
        {
            throw new KeyNotFoundException("Order was not found.");
        }

        ApplyConcurrencyCheck(order, request.Version);
        EnsureOrderCanBeChanged(order, adminId);

        await EnsureBranchExistsAsync(request.BranchId);
        var adminName = await GetActorNameAsync(adminId);
        EnsureReadyForTarget(order, OrderStatuses.InTransit, OrderStatuses.ArrivedAtBranch, UserRoles.Admin, request.CompleteMissingSteps);
        await CompleteMissingTransitForAdminAsync(order, request.BranchId, adminId, adminName);

        var lastTransfer = order.Logs
            .Where(l => l.Action == "BRANCH_OUTBOUND")
            .OrderByDescending(l => l.CreatedAt)
            .FirstOrDefault();
        if (lastTransfer?.ToBranchId is not null && lastTransfer.ToBranchId != request.BranchId)
        {
            throw new BadHttpRequestException("BranchId must match the latest transfer destination branch.");
        }

        order.Status = OrderStatuses.ArrivedAtBranch;
        order.CurrentBranchId = request.BranchId;
        order.Version++;
        order.Logs.Add(new OrderLog
        {
            ActorId = adminId,
            Action = "BRANCH_INBOUND",
            FromBranchId = lastTransfer?.FromBranchId,
            ToBranchId = request.BranchId,
            Note = request.Note ?? $"Order arrived at destination branch. Actor={adminName}."
        });

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new BadHttpRequestException("Order was already updated by another request.");
        }

        return ToDto(order, shouldMask: false);
    }

    public async Task<OrderResponseDto> AssignDeliveryAsync(string orderCode, AssignDeliveryDto request, long actorId, string? branchId, string? actorRole)
    {
        var order = await _db.Orders.SingleOrDefaultAsync(o => o.OrderCode == orderCode);
        if (order is null)
        {
            throw new KeyNotFoundException("Order was not found.");
        }

        ApplyConcurrencyCheck(order, request.Version);
        EnsureOrderCanBeChanged(order, actorId);
        EnsureReadyForTarget(order, OrderStatuses.ArrivedAtBranch, OrderStatuses.WaitingDelivery, actorRole, request.CompleteMissingSteps);

        if (branchId is not null
            && order.CurrentBranchId != branchId
            && !(IsAdmin(actorRole) && request.CompleteMissingSteps && GetFlowIndex(order.Status) < GetFlowIndex(OrderStatuses.ArrivedAtBranch)))
        {
            throw new BadHttpRequestException("Shipper branch must match the order current branch.");
        }

        if (IsAdmin(actorRole))
        {
            var adminName = await GetActorNameAsync(actorId);
            await CompleteMissingArrivalForAdminAsync(order, branchId, actorId, adminName);
        }

        order.Status = OrderStatuses.WaitingDelivery;
        order.DeliveryShipperId = actorId;
        order.CurrentBranchId = branchId ?? order.CurrentBranchId;
        order.Version++;
        order.Logs.Add(new OrderLog
        {
            ActorId = actorId,
            Action = "SCAN_DELIVERY_LIST",
            FromBranchId = order.CurrentBranchId,
            ToBranchId = branchId,
            Note = request.Note ?? "Order scanned into shipper delivery list."
        });

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new BadHttpRequestException("Order was already assigned to another shipper.");
        }

        return ToDto(order, shouldMask: true);
    }

    public async Task<OrderResponseDto> DeliverWithProofAsync(string orderCode, DeliveryProofDto request, long actorId, string? branchId, string? actorRole)
    {
        if (request.ProofDeliveryImages.Count != 2 || request.ProofDeliveryImages.Any(string.IsNullOrWhiteSpace))
        {
            throw new BadHttpRequestException("Exactly 2 proof delivery image URLs are required.");
        }

        if (!request.PaymentSucceeded
            || !request.PaymentProvider.Equals("VNPAY", StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(request.PaymentTransactionCode))
        {
            throw new BadHttpRequestException("Successful VNPAY QR payment with transaction code is required before delivery completion.");
        }

        var order = await _db.Orders.SingleOrDefaultAsync(o => o.OrderCode == orderCode);
        if (order is null)
        {
            throw new KeyNotFoundException("Order was not found.");
        }

        ApplyConcurrencyCheck(order, request.Version);
        EnsureOrderCanBeChanged(order, actorId);
        EnsureReadyForTarget(order, OrderStatuses.WaitingDelivery, OrderStatuses.Delivered, actorRole, request.CompleteMissingSteps);

        if (IsAdmin(actorRole))
        {
            var adminName = await GetActorNameAsync(actorId);
            await CompleteMissingDeliveryAssignmentForAdminAsync(order, branchId, actorId, adminName);
        }

        if (order.DeliveryShipperId is not null && order.DeliveryShipperId != actorId)
        {
            throw new BadHttpRequestException("Only the assigned delivery shipper can complete this order.");
        }

        order.Status = OrderStatuses.Delivered;
        order.DeliveryShipperId = actorId;
        order.CurrentBranchId = branchId ?? order.CurrentBranchId;
        order.ProofDeliveryImages = System.Text.Json.JsonSerializer.Serialize(request.ProofDeliveryImages);
        order.DeliveredAt = DateTime.UtcNow;
        order.Version++;
        order.Logs.Add(new OrderLog
        {
            ActorId = actorId,
            Action = "DELIVERED_SUCCESS",
            FromBranchId = order.CurrentBranchId,
            ToBranchId = branchId,
            Note = $"{request.Note ?? "Order delivered with 2 proof images."} Payment=VNPAY:{request.PaymentTransactionCode}"
        });

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new BadHttpRequestException("Order was already updated by another request.");
        }

        return ToDto(order, shouldMask: true);
    }
    public async Task<Order> CreateUserOrderAsync(long userId, CreateUserOrderDto dto)
    {
        // 1. Tính trọng lượng quy đổi (D x R x C) / 6000
        decimal volumeWeight = (dto.Length * dto.Width * dto.Height) / 6000m;
        decimal chargeableWeight = Math.Max(dto.Weight, volumeWeight);

        // 2. Tra cứu cước phí từ bảng PricingRules
        var pricingRule = await _db.PricingRules
            .FirstOrDefaultAsync(r => r.FromProvince == dto.SenderProvince && r.ToProvince == dto.ReceiverProvince)
            ?? await _db.PricingRules.FirstOrDefaultAsync()
            ?? throw new InvalidOperationException("Chưa cấu hình bảng giá cước.");

        decimal excessWeight = Math.Max(0, chargeableWeight - pricingRule.BaseWeight);
        decimal totalFee = pricingRule.BasePrice + (excessWeight * pricingRule.PricePerKg);

        // 3. Sinh Mã đơn hàng độc nhất (OrderCode)
        string orderCode = $"TARS-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpper()}";

        // 4. Khởi tạo Đơn hàng
        var order = new Order
        {
            OrderCode = orderCode,
            UserId = userId,
            SenderName = dto.SenderName,
            SenderPhone = dto.SenderPhone,
            SenderAddress = dto.SenderAddress,
            SenderProvince = dto.SenderProvince,
            SenderPincode = dto.SenderPincode,

            ReceiverName = dto.ReceiverName,
            ReceiverPhone = dto.ReceiverPhone,
            ReceiverAddress = dto.ReceiverAddress,
            ReceiverProvince = dto.ReceiverProvince,
            ReceiverPincode = dto.ReceiverPincode,

            Weight = dto.Weight,
            Length = dto.Length,
            Width = dto.Width,
            Height = dto.Height,
            VolumeWeight = volumeWeight,
            ShippingFee = totalFee,

            PaymentPayer = dto.PaymentPayer,
            IsCod = dto.IsCod,
            CodAmount = dto.IsCod ? dto.CodAmount : 0,
            PickupType = dto.PickupType,

            Status = OrderStatuses.WaitingPickup,
            SlaStatus = SlaStatuses.OnTrack,
            CreatedAt = DateTime.UtcNow,
            DeadlineAt = DateTime.UtcNow.AddDays(5) // Hạn chót SLA 5 ngày
        };

        _db.Orders.Add(order);
        await _db.SaveChangesAsync();

        // 5. Ghi Log khởi tạo
        _db.OrderLogs.Add(new OrderLog
        {
            OrderId = order.Id,
            ActorId = userId,
            Action = "CREATE",
            Note = "Đơn hàng được khởi tạo bởi khách hàng",
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        await _slaScheduler.ScheduleWarningAsync(order.Id, TimeSpan.FromDays(3));

        return order;
    }

    public async Task<List<Order>> GetMyOrdersAsync(long userId)
    {
        return await _db.Orders
            .Where(o => o.UserId == userId)
            .OrderByDescending(o => o.CreatedAt)
            .ToListAsync();
    }

    public async Task<OrderResponseDto> CancelAsync(long id, long actorId, string? note)
    {
        var order = await _db.Orders.SingleOrDefaultAsync(o => o.Id == id && o.UserId == actorId);
        if (order is null)
        {
            throw new KeyNotFoundException("Order was not found.");
        }

        if (order.Status != OrderStatuses.WaitingPickup)
        {
            throw new BadHttpRequestException("Only CREATED orders can be cancelled by the sender.");
        }

        order.Status = OrderStatuses.Cancelled;
        order.CancelNote = note;
        order.Version++;
        order.Logs.Add(new OrderLog
        {
            ActorId = actorId,
            Action = "CANCEL",
            Note = note ?? "Order cancelled by sender."
        });
        await _db.SaveChangesAsync();
        return ToDto(order, shouldMask: false);
    }

    public async Task<IReadOnlyList<OrderResponseDto>> PickupBatchAsync(BatchOrderCodesDto request, long actorId, string? branchId, string? actorRole)
    {
        var results = new List<OrderResponseDto>();
        foreach (var orderCode in NormalizeBatchCodes(request.OrderCodes))
        {
            var pickup = new PickupOrderDto(request.Version, request.BranchId ?? branchId, request.CompleteMissingSteps, request.Note);
            results.Add(await MarkPickedUpAsync(orderCode, pickup, actorId, branchId, actorRole));
        }

        return results;
    }

    public async Task<IReadOnlyList<OrderResponseDto>> StartDeliveryBatchAsync(BatchOrderCodesDto request, long actorId, string? branchId, string? actorRole)
    {
        var results = new List<OrderResponseDto>();
        foreach (var orderCode in NormalizeBatchCodes(request.OrderCodes))
        {
            var assign = new AssignDeliveryDto(request.Version, request.CompleteMissingSteps, request.Note);
            results.Add(await AssignDeliveryAsync(orderCode, assign, actorId, branchId, actorRole));
        }

        return results;
    }

    private static void EnsureOrderCanBeChanged(Order order, long actorId)
    {
        if (order.Status is OrderStatuses.Delivered or OrderStatuses.Cancelled)
        {
            throw new BadHttpRequestException("Mã đơn này không thể thao tác nữa.");
        }

        if (order.Status == OrderStatuses.WaitingDelivery
            && order.DeliveryShipperId is not null
            && order.DeliveryShipperId != actorId)
        {
            throw new BadHttpRequestException("Đơn hàng đã nằm trong list giao hàng của shipper khác.");
        }
    }

    private static void EnsureReadyForTarget(
        Order order,
        string expectedStatus,
        string targetStatus,
        string? actorRole,
        bool completeMissingSteps)
    {
        if (order.Status.Equals(expectedStatus, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var currentIndex = GetFlowIndex(order.Status);
        var expectedIndex = GetFlowIndex(expectedStatus);
        if (currentIndex < 0 || expectedIndex < 0 || currentIndex > expectedIndex)
        {
            throw new BadHttpRequestException("Không hợp lệ.");
        }

        if (!IsAdmin(actorRole))
        {
            throw new BadHttpRequestException("Không hợp lệ.");
        }

        if (!completeMissingSteps)
        {
            throw new BadHttpRequestException("Không hợp lệ. Bạn muốn hoàn thành tất cả quy trình còn thiếu bằng tên đăng nhập của mình không?");
        }
    }

    private static int GetFlowIndex(string status)
    {
        return Array.FindIndex(FulfillmentFlow, s => s.Equals(status, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsAdmin(string? role)
    {
        return role?.Equals(UserRoles.Admin, StringComparison.OrdinalIgnoreCase) == true;
    }

    private static IReadOnlyList<string> NormalizeBatchCodes(IReadOnlyList<string> orderCodes)
    {
        var codes = orderCodes
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Select(c => c.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (codes.Count == 0)
        {
            throw new BadHttpRequestException("At least one order code is required.");
        }

        return codes;
    }

    private async Task<string> GetActorNameAsync(long actorId)
    {
        return await _db.Users
            .AsNoTracking()
            .Where(u => u.Id == actorId)
            .Select(u => u.Email ?? u.PhoneNumber ?? u.FullName)
            .SingleOrDefaultAsync()
            ?? actorId.ToString();
    }

    private static void CompleteMissingPickupForAdmin(Order order, string branchId, long adminId, string adminName)
    {
        if (order.Status != OrderStatuses.WaitingPickup)
        {
            return;
        }

        order.Status = OrderStatuses.PickedUp;
        order.CurrentBranchId = branchId;
        order.PickupShipperId = adminId;
        order.Logs.Add(new OrderLog
        {
            ActorId = adminId,
            Action = "PICKED_UP",
            FromBranchId = order.CurrentBranchId,
            ToBranchId = branchId,
            Note = $"Admin completed missing pickup step. Actor={adminName}."
        });
    }

    private async Task CompleteMissingTransitForAdminAsync(Order order, string destinationBranchId, long adminId, string adminName)
    {
        if (order.Status == OrderStatuses.WaitingPickup)
        {
            var pickupBranchId = order.CurrentBranchId ?? destinationBranchId;
            await EnsureBranchExistsAsync(pickupBranchId);
            CompleteMissingPickupForAdmin(order, pickupBranchId, adminId, adminName);
        }

        if (order.Status != OrderStatuses.PickedUp)
        {
            return;
        }

        var fromBranchId = order.CurrentBranchId ?? destinationBranchId;
        await EnsureBranchExistsAsync(fromBranchId);
        order.Status = OrderStatuses.InTransit;
        order.Logs.Add(new OrderLog
        {
            ActorId = adminId,
            Action = "BRANCH_OUTBOUND",
            FromBranchId = fromBranchId,
            ToBranchId = destinationBranchId,
            Note = $"Admin completed missing transfer step. Actor={adminName}."
        });
    }

    private async Task CompleteMissingArrivalForAdminAsync(Order order, string? branchId, long adminId, string adminName)
    {
        var destinationBranchId = branchId ?? order.CurrentBranchId;
        if (destinationBranchId is null)
        {
            throw new BadHttpRequestException("BranchId is required to complete missing workflow steps.");
        }

        await CompleteMissingTransitForAdminAsync(order, destinationBranchId, adminId, adminName);

        if (order.Status != OrderStatuses.InTransit)
        {
            return;
        }

        order.Status = OrderStatuses.ArrivedAtBranch;
        order.CurrentBranchId = destinationBranchId;
        order.Logs.Add(new OrderLog
        {
            ActorId = adminId,
            Action = "BRANCH_INBOUND",
            FromBranchId = null,
            ToBranchId = destinationBranchId,
            Note = $"Admin completed missing arrival step. Actor={adminName}."
        });
    }

    private async Task CompleteMissingDeliveryAssignmentForAdminAsync(Order order, string? branchId, long adminId, string adminName)
    {
        await CompleteMissingArrivalForAdminAsync(order, branchId, adminId, adminName);

        if (order.Status != OrderStatuses.ArrivedAtBranch)
        {
            return;
        }

        order.Status = OrderStatuses.WaitingDelivery;
        order.DeliveryShipperId = adminId;
        order.CurrentBranchId = branchId ?? order.CurrentBranchId;
        order.Logs.Add(new OrderLog
        {
            ActorId = adminId,
            Action = "SCAN_DELIVERY_LIST",
            FromBranchId = order.CurrentBranchId,
            ToBranchId = branchId ?? order.CurrentBranchId,
            Note = $"Admin completed missing delivery-list step. Actor={adminName}."
        });
    }

    private async Task<decimal> CalculateShippingFeeAsync(Order order)
    {
        var billableWeight = Math.Max(order.Weight, order.VolumeWeight);

        var rule = await _db.PricingRules
            .AsNoTracking()
            .Where(p => p.FromProvince == order.SenderProvince && p.ToProvince == order.ReceiverProvince)
            .SingleOrDefaultAsync();

        rule ??= await _db.PricingRules.AsNoTracking().FirstOrDefaultAsync();

        var basePrice = rule?.BasePrice ?? 15000m;
        var baseWeight = rule?.BaseWeight ?? 1m;
        var pricePerKg = rule?.PricePerKg ?? 5000m;
        var extraWeight = Math.Max(0, billableWeight - baseWeight);
        return Math.Round(basePrice + extraWeight * pricePerKg, 0);
    }

    private static void ValidateCreateOrder(CreateOrderDto request)
    {
        if (!PhoneNumberValidator.IsVietnamesePhoneNumber(request.SenderPhone))
        {
            throw new BadHttpRequestException("SenderPhone must be a valid Vietnamese phone number.");
        }

        if (!PhoneNumberValidator.IsVietnamesePhoneNumber(request.ReceiverPhone))
        {
            throw new BadHttpRequestException("ReceiverPhone must be a valid Vietnamese phone number.");
        }

        if (request.IsCod && request.CodAmount <= 0)
        {
            throw new BadHttpRequestException("CodAmount must be greater than 0 when IsCod is true.");
        }
    }

    private void ApplyConcurrencyCheck(Order order, int version)
    {
        if (version > 0)
        {
            _db.Entry(order).Property(o => o.Version).OriginalValue = version;
        }
    }

    private static void EnsureStatus(Order order, string expectedStatus, string message)
    {
        if (!order.Status.Equals(expectedStatus, StringComparison.OrdinalIgnoreCase))
        {
            throw new BadHttpRequestException($"{message} Current status: {order.Status}.");
        }
    }

    private async Task EnsureBranchExistsAsync(string branchId)
    {
        if (!await _db.Branches.AnyAsync(b => b.Id == branchId))
        {
            throw new BadHttpRequestException($"Branch '{branchId}' was not found.");
        }
    }

    private async Task<Branch> GetBranchAsync(string branchId)
    {
        var branch = await _db.Branches.SingleOrDefaultAsync(b => b.Id == branchId);
        if (branch is null)
        {
            throw new BadHttpRequestException($"Branch '{branchId}' was not found.");
        }

        return branch;
    }

    private static bool ShouldMask(string? role)
    {
        return string.IsNullOrWhiteSpace(role) || role.Equals(UserRoles.Shipper, StringComparison.OrdinalIgnoreCase);
    }

    private static OrderResponseDto ToDto(Order order, bool shouldMask)
    {
        return new OrderResponseDto(
            order.Id,
            order.OrderCode,
            order.UserId,
            shouldMask ? DataMasking.MaskName(order.SenderName) : order.SenderName,
            shouldMask ? DataMasking.MaskPhone(order.SenderPhone) : order.SenderPhone,
            order.SenderProvince,
            order.SenderAddress,
            order.SenderPincode,
            shouldMask ? DataMasking.MaskName(order.ReceiverName) : order.ReceiverName,
            shouldMask ? DataMasking.MaskPhone(order.ReceiverPhone) : order.ReceiverPhone,
            order.ReceiverProvince,
            order.ReceiverAddress,
            order.ReceiverPincode,
            order.Weight,
            order.Length,
            order.Width,
            order.Height,
            order.VolumeWeight,
            order.ShippingFee,
            order.PaymentPayer,
            order.IsCod,
            order.CodAmount,
            order.PickupType,
            order.CurrentBranchId,
            order.Status,
            order.SlaStatus,
            order.PickupShipperId,
            order.DeliveryShipperId,
            order.CreatedAt,
            order.DeadlineAt,
            order.DeliveredAt,
            order.Version);
    }

    private static OrderLogResponseDto ToLogDto(OrderLog log)
    {
        return new OrderLogResponseDto(log.Id, log.Action, log.ActorId, log.FromBranchId, log.ToBranchId, log.Note, log.CreatedAt);
    }

    private static byte[] BuildMarketplaceLabelPdf(Order order)
    {
        var qrPng = GenerateQrPng(order.OrderCode);
        var isCod = order.IsCod;
        var amountToCollect = order.IsCod ? order.CodAmount + order.ShippingFee : 0;

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(100, 150, Unit.Millimetre);
                page.Margin(4, Unit.Millimetre);
                page.DefaultTextStyle(text => text.FontFamily("Arial").FontSize(7.5f));

                page.Content().Border(1).BorderColor(Colors.Grey.Darken2).Column(column =>
                {
                    column.Item().Background(Colors.Black).PaddingVertical(5).PaddingHorizontal(7).Row(row =>
                    {
                        row.RelativeItem().Column(header =>
                        {
                            header.Item().Text("TARS EXPRESS").FontColor(Colors.White).FontSize(15).Bold();
                            header.Item().Text("MARKETPLACE SHIPPING LABEL").FontColor(Colors.Grey.Lighten2).FontSize(6);
                        });
                        row.ConstantItem(75).AlignRight().AlignMiddle().Text(isCod ? "COD" : "PAID")
                            .FontColor(isCod ? Colors.Orange.Lighten2 : Colors.Green.Lighten2)
                            .FontSize(14).Bold();
                    });

                    column.Item().Padding(6).Row(row =>
                    {
                        row.RelativeItem().Column(left =>
                        {
                            left.Item().Text(order.OrderCode).FontSize(13).Bold();
                            left.Item().PaddingTop(2).Text($"{order.SenderProvince} -> {order.ReceiverProvince}").FontSize(8).SemiBold();
                            left.Item().PaddingTop(5).Border(1).BorderColor(Colors.Grey.Darken1).Padding(4).Text($"SORT: {order.CurrentBranchId ?? "HUB"}").FontSize(15).Bold();
                        });

                        row.ConstantItem(82).AlignRight().Image(qrPng);
                    });

                    column.Item().LineHorizontal(1).LineColor(Colors.Grey.Darken2);

                    column.Item().PaddingHorizontal(6).PaddingVertical(5).Row(row =>
                    {
                        row.RelativeItem().Column(cell =>
                        {
                            cell.Item().Text("NGUOI GUI").FontSize(6).FontColor(Colors.Grey.Darken2).Bold();
                            cell.Item().Text(DataMasking.MaskName(order.SenderName)).FontSize(9).Bold();
                            cell.Item().Text(DataMasking.MaskPhone(order.SenderPhone));
                            cell.Item().Text($"{order.SenderAddress}, {order.SenderProvince} {order.SenderPincode}");
                        });
                        row.RelativeItem().BorderLeft(1).BorderColor(Colors.Grey.Lighten1).PaddingLeft(6).Column(cell =>
                        {
                            cell.Item().Text("NGUOI NHAN").FontSize(6).FontColor(Colors.Grey.Darken2).Bold();
                            cell.Item().Text(DataMasking.MaskName(order.ReceiverName)).FontSize(9).Bold();
                            cell.Item().Text(DataMasking.MaskPhone(order.ReceiverPhone));
                            cell.Item().Text($"{order.ReceiverAddress}, {order.ReceiverProvince} {order.ReceiverPincode}");
                        });
                    });

                    column.Item().LineHorizontal(1).LineColor(Colors.Grey.Darken2);

                    column.Item().PaddingHorizontal(6).PaddingVertical(5).Row(row =>
                    {
                        row.RelativeItem().Column(info =>
                        {
                            info.Item().Text($"Weight: {order.Weight:0.##} kg | Vol: {order.VolumeWeight:0.##} kg");
                            info.Item().Text($"Size: {order.Length:0.#} x {order.Width:0.#} x {order.Height:0.#} cm");
                            info.Item().Text($"Payment: {order.PaymentPayer} | Pickup: {order.PickupType}");
                        });
                        row.ConstantItem(115).Border(1).BorderColor(Colors.Grey.Darken1).Padding(4).Column(fee =>
                        {
                            fee.Item().Text("THU HO").FontSize(6).Bold();
                            fee.Item().Text(isCod ? $"{amountToCollect:0,0} VND" : "0 VND").FontSize(13).Bold();
                            fee.Item().Text($"Ship fee: {order.ShippingFee:0,0}");
                        });
                    });

                    column.Item().LineHorizontal(1).LineColor(Colors.Grey.Darken2);

                    column.Item().Padding(6).Column(note =>
                    {
                        note.Item().Text("DELIVERY CHECK").FontSize(6).FontColor(Colors.Grey.Darken2).Bold();
                        note.Item().Text("Can chup dung 2 anh minh chung truoc khi dong don. Kiem tra ma QR va so tien thu ho neu co.").FontSize(7);
                    });

                    column.Item().ExtendVertical().AlignBottom().Background(Colors.Grey.Lighten3).Padding(5).Row(row =>
                    {
                        row.RelativeItem().Text($"Created: {order.CreatedAt:yyyy-MM-dd HH:mm}").FontSize(6);
                        row.RelativeItem().AlignRight().Text($"Deadline: {order.DeadlineAt:yyyy-MM-dd}").FontSize(6).Bold();
                    });
                });
            });
        }).GeneratePdf();
    }

    private static byte[] GenerateQrPng(string payload)
    {
        using var qrGenerator = new QRCodeGenerator();
        using var qrData = qrGenerator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.Q);
        var qrCode = new PngByteQRCode(qrData);
        return qrCode.GetGraphic(8);
    }
}

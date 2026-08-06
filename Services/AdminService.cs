using System.Globalization;
using System.IO.Compression;
using System.Security;
using System.Text;
using Microsoft.EntityFrameworkCore;
using TARS_BACKEND.Data;
using TARS_BACKEND.DTOs;
using TARS_BACKEND.Helpers;
using TARS_BACKEND.Models;

namespace TARS_BACKEND.Services;

public interface IAdminService
{
    Task<AdminOrderDashboardDto> GetOrderDashboardAsync(AdminOrderQueryDto query, long adminId);
    Task<byte[]> ExportOrdersXlsxAsync(AdminOrderQueryDto query, long adminId);
    Task<OrderResponseDto> ScanReceiveAsync(string orderCode, AdminScanOrderDto request, long adminId);
    Task<OrderResponseDto> ScanSendAsync(string orderCode, AdminTransferByCodeDto request, long adminId);
    Task<OrderResponseDto> ScanArrivalAsync(string orderCode, AdminScanOrderDto request, long adminId);
    Task<OrderResponseDto> AssignDeliveryAsync(string orderCode, AdminAssignDeliveryDto request, long adminId);
    Task<AdminDeliveryListDto> GetDeliveryListAsync(long adminId);
    Task<IReadOnlyList<UserResponseDto>> GetBranchAccountsAsync(AdminAccountQueryDto query, long adminId);
    Task<UserResponseDto> CreateBranchShipperAsync(RegisterRequestDto request, long adminId);
    Task<UserResponseDto> UpdateAccountStatusAsync(long userId, UpdateAccountStatusDto request, long adminId);
    Task<UserResponseDto> ResetAccountPasswordAsync(long userId, ResetPasswordDto request, long adminId);
    Task DeleteAccountAsync(long userId, long adminId);
    Task<AdminPricingEstimateResponseDto> EstimatePricingAsync(AdminPricingEstimateDto request);
    Task<IReadOnlyList<AdminDirectoryUserDto>> GetAdminDirectoryAsync(long adminId, string? pincode);
    Task<InternalMessageDto> SendInternalMessageAsync(SendInternalMessageDto request, long adminId);
    Task<IReadOnlyList<InternalMessageDto>> GetConversationAsync(long otherAdminId, long adminId);
}

public class AdminService : IAdminService
{
    private readonly ApplicationDbContext _db;

    public AdminService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<AdminOrderDashboardDto> GetOrderDashboardAsync(AdminOrderQueryDto query, long adminId)
    {
        var ordersQuery = ApplyOrderFilters(_db.Orders.AsNoTracking(), query);
        var statsQuery = ApplyAdminBranchScope(_db.Orders.AsNoTracking(), await GetAdminBranchPincodeAsync(adminId));
        var total = await ordersQuery.CountAsync();
        var orders = await ApplyOrderSort(ordersQuery, query.SortBy, query.SortDirection)
            .Skip((NormalizePage(query.Page) - 1) * NormalizePageSize(query.PageSize))
            .Take(NormalizePageSize(query.PageSize))
            .Select(o => ToOrderDto(o, shouldMask: false))
            .ToListAsync();

        return new AdminOrderDashboardDto(await BuildStatsAsync(statsQuery), orders, NormalizePage(query.Page), NormalizePageSize(query.PageSize), total);
    }

    public async Task<byte[]> ExportOrdersXlsxAsync(AdminOrderQueryDto query, long adminId)
    {
        var rows = await ApplyOrderSort(ApplyOrderFilters(_db.Orders.AsNoTracking(), query), query.SortBy, query.SortDirection)
            .Select(o => new[]
            {
                o.OrderCode,
                o.Status,
                o.SenderName,
                o.SenderPhone,
                o.SenderProvince,
                o.SenderPincode,
                o.ReceiverName,
                o.ReceiverPhone,
                o.ReceiverProvince,
                o.ReceiverPincode,
                o.CurrentBranchId ?? string.Empty,
                o.ShippingFee.ToString(CultureInfo.InvariantCulture),
                o.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
            })
            .ToListAsync();

        rows.Insert(0, new[]
        {
            "OrderCode", "Status", "SenderName", "SenderPhone", "SenderProvince", "SenderPincode",
            "ReceiverName", "ReceiverPhone", "ReceiverProvince", "ReceiverPincode", "CurrentBranchId",
            "ShippingFee", "CreatedAt"
        });

        return BuildXlsx(rows);
    }

    public async Task<OrderResponseDto> ScanReceiveAsync(string orderCode, AdminScanOrderDto request, long adminId)
    {
        var order = await GetOrderByCodeAsync(orderCode);
        ApplyConcurrencyCheck(order, request.Version);
        EnsureMutable(order, adminId);
        EnsureStatus(order, OrderStatuses.WaitingPickup);
        var branchId = await GetAdminBranchIdAsync(adminId) ?? order.CurrentBranchId;
        if (branchId is null)
        {
            throw new BadHttpRequestException("Admin branch is required.");
        }

        order.Status = OrderStatuses.PickedUp;
        order.CurrentBranchId = branchId;
        order.PickupShipperId = adminId;
        order.Version++;
        order.Logs.Add(new OrderLog
        {
            ActorId = adminId,
            Action = "PICKED_UP",
            FromBranchId = branchId,
            ToBranchId = branchId,
            Note = request.Note ?? "Admin scanned and received order."
        });
        await SaveAsync();
        return ToOrderDto(order, shouldMask: false);
    }

    public async Task<OrderResponseDto> ScanSendAsync(string orderCode, AdminTransferByCodeDto request, long adminId)
    {
        var order = await GetOrderByCodeAsync(orderCode);
        ApplyConcurrencyCheck(order, request.Version);
        EnsureMutable(order, adminId);
        EnsureStatus(order, OrderStatuses.PickedUp);
        var fromBranchId = await GetAdminBranchIdAsync(adminId) ?? order.CurrentBranchId;
        if (fromBranchId is null)
        {
            throw new BadHttpRequestException("Admin branch is required.");
        }

        var toBranchId = request.ToBranchId ?? await FindBranchIdByPincodeAsync(order.ReceiverPincode);
        if (toBranchId is null)
        {
            throw new BadHttpRequestException("Destination branch was not found from receiver pincode.");
        }

        var fromBranch = await GetBranchAsync(fromBranchId);
        var toBranch = await GetBranchAsync(toBranchId);
        if (fromBranch.Pincode == toBranch.Pincode)
        {
            throw new BadHttpRequestException("Destination branch pincode must be different from source branch pincode.");
        }

        order.Status = OrderStatuses.InTransit;
        order.CurrentBranchId = fromBranchId;
        order.Version++;
        order.Logs.Add(new OrderLog
        {
            ActorId = adminId,
            Action = "BRANCH_OUTBOUND",
            FromBranchId = fromBranchId,
            ToBranchId = toBranchId,
            Note = request.Note ?? $"Transfer from pincode {fromBranch.Pincode} to {toBranch.Pincode}."
        });
        await SaveAsync();
        return ToOrderDto(order, shouldMask: false);
    }

    public async Task<OrderResponseDto> ScanArrivalAsync(string orderCode, AdminScanOrderDto request, long adminId)
    {
        var order = await _db.Orders.Include(o => o.Logs).SingleOrDefaultAsync(o => o.OrderCode == orderCode)
            ?? throw new KeyNotFoundException("Order was not found.");
        ApplyConcurrencyCheck(order, request.Version);
        EnsureMutable(order, adminId);
        EnsureStatus(order, OrderStatuses.InTransit);
        var branchId = await GetAdminBranchIdAsync(adminId) ?? order.CurrentBranchId;
        if (branchId is null)
        {
            throw new BadHttpRequestException("Admin branch is required.");
        }

        var lastTransfer = order.Logs.Where(l => l.Action == "BRANCH_OUTBOUND").OrderByDescending(l => l.CreatedAt).FirstOrDefault();
        if (lastTransfer?.ToBranchId is not null && lastTransfer.ToBranchId != branchId)
        {
            throw new BadHttpRequestException("Admin branch must match the latest transfer destination branch.");
        }

        order.Status = OrderStatuses.ArrivedAtBranch;
        order.CurrentBranchId = branchId;
        order.Version++;
        order.Logs.Add(new OrderLog
        {
            ActorId = adminId,
            Action = "BRANCH_INBOUND",
            FromBranchId = lastTransfer?.FromBranchId,
            ToBranchId = branchId,
            Note = request.Note ?? "Admin confirmed order arrived at branch."
        });
        await SaveAsync();
        return ToOrderDto(order, shouldMask: false);
    }

    public async Task<OrderResponseDto> AssignDeliveryAsync(string orderCode, AdminAssignDeliveryDto request, long adminId)
    {
        var order = await GetOrderByCodeAsync(orderCode);
        ApplyConcurrencyCheck(order, request.Version);
        EnsureMutable(order, adminId);
        EnsureStatus(order, OrderStatuses.ArrivedAtBranch);

        var adminPincode = await GetAdminBranchPincodeAsync(adminId);
        var assignee = await _db.Users.Include(u => u.Branch).SingleOrDefaultAsync(u => u.Id == request.AssigneeId)
            ?? throw new BadHttpRequestException("Assignee was not found.");
        if (assignee.Id != adminId && assignee.Role != UserRoles.Shipper)
        {
            throw new BadHttpRequestException("Delivery assignee must be current admin or a shipper.");
        }

        if (assignee.Id != adminId && assignee.Branch?.Pincode != adminPincode)
        {
            throw new BadHttpRequestException("Shipper must belong to a branch with the same pincode as admin.");
        }

        order.Status = OrderStatuses.WaitingDelivery;
        order.DeliveryShipperId = assignee.Id;
        order.CurrentBranchId = assignee.BranchId ?? order.CurrentBranchId;
        order.Version++;
        order.Logs.Add(new OrderLog
        {
            ActorId = adminId,
            Action = "SCAN_DELIVERY_LIST",
            FromBranchId = order.CurrentBranchId,
            ToBranchId = assignee.BranchId,
            Note = request.Note ?? $"Admin assigned delivery to {assignee.FullName}."
        });
        await SaveAsync();
        return ToOrderDto(order, shouldMask: false);
    }

    public async Task<AdminDeliveryListDto> GetDeliveryListAsync(long adminId)
    {
        var waiting = await _db.Orders.AsNoTracking()
            .Where(o => o.DeliveryShipperId == adminId && o.Status == OrderStatuses.WaitingDelivery)
            .OrderByDescending(o => o.CreatedAt)
            .Select(o => ToOrderDto(o, shouldMask: false))
            .ToListAsync();
        var completed = await _db.Orders.AsNoTracking()
            .Where(o => o.DeliveryShipperId == adminId && o.Status == OrderStatuses.Delivered)
            .OrderByDescending(o => o.DeliveredAt)
            .Select(o => ToOrderDto(o, shouldMask: false))
            .ToListAsync();
        return new AdminDeliveryListDto(waiting, completed);
    }

    public async Task<IReadOnlyList<UserResponseDto>> GetBranchAccountsAsync(AdminAccountQueryDto query, long adminId)
    {
        var pincode = await GetAdminBranchPincodeAsync(adminId);
        var users = _db.Users.AsNoTracking().Include(u => u.Branch).Where(u => u.Branch != null && u.Branch.Pincode == pincode);
        if (!string.IsNullOrWhiteSpace(query.Role))
        {
            var role = query.Role.Trim().ToUpperInvariant();
            users = users.Where(u => u.Role == role);
        }

        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            var status = query.Status.Trim().ToUpperInvariant();
            users = users.Where(u => u.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            users = users.Where(u => u.FullName.Contains(search) || u.PhoneNumber.Contains(search) || (u.Email != null && u.Email.Contains(search)));
        }

        return await users.OrderBy(u => u.Role).ThenBy(u => u.FullName).Select(u => ToUserDto(u)).ToListAsync();
    }

    public async Task<UserResponseDto> CreateBranchShipperAsync(RegisterRequestDto request, long adminId)
    {
        var branchId = await GetAdminBranchIdAsync(adminId) ?? throw new BadHttpRequestException("Admin branch is required.");
        if (!PhoneNumberValidator.IsVietnamesePhoneNumber(request.PhoneNumber))
        {
            throw new BadHttpRequestException("PhoneNumber must be a valid Vietnamese phone number.");
        }

        if (await _db.Users.AnyAsync(u => u.PhoneNumber == request.PhoneNumber))
        {
            throw new BadHttpRequestException("PhoneNumber already exists.");
        }

        if (!string.IsNullOrWhiteSpace(request.Email) && await _db.Users.AnyAsync(u => u.Email == request.Email))
        {
            throw new BadHttpRequestException("Email already exists.");
        }

        var user = new User
        {
            PhoneNumber = request.PhoneNumber.Trim(),
            FullName = request.FullName.Trim(),
            Email = request.Email?.Trim(),
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
            Role = UserRoles.Shipper,
            BranchId = branchId,
            Status = "ACTIVE"
        };
        _db.Users.Add(user);
        await SaveAsync();
        return ToUserDto(user);
    }

    public async Task<UserResponseDto> UpdateAccountStatusAsync(long userId, UpdateAccountStatusDto request, long adminId)
    {
        var user = await GetScopedUserAsync(userId, adminId);
        var status = request.Status.Trim().ToUpperInvariant();
        if (status is not ("ACTIVE" or "INACTIVE"))
        {
            throw new BadHttpRequestException("Status must be ACTIVE or INACTIVE.");
        }

        user.Status = status;
        await SaveAsync();
        return ToUserDto(user);
    }

    public async Task<UserResponseDto> ResetAccountPasswordAsync(long userId, ResetPasswordDto request, long adminId)
    {
        var user = await GetScopedUserAsync(userId, adminId);
        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
        await SaveAsync();
        return ToUserDto(user);
    }

    public async Task DeleteAccountAsync(long userId, long adminId)
    {
        if (userId == adminId)
        {
            throw new BadHttpRequestException("Admin cannot delete their own account.");
        }

        var user = await GetScopedUserAsync(userId, adminId);
        _db.Users.Remove(user);
        await SaveAsync();
    }

    public async Task<AdminPricingEstimateResponseDto> EstimatePricingAsync(AdminPricingEstimateDto request)
    {
        var volumeDivisor = request.VolumeDivisor <= 0 ? 6000m : request.VolumeDivisor;
        var pricePerKm = request.PricePerKm < 0 ? 10m : request.PricePerKm;
        var volumeWeight = Math.Round((request.Length * request.Width * request.Height) / volumeDivisor, 2);
        var billableWeight = Math.Max(request.Weight, volumeWeight);
        var rule = await _db.PricingRules.AsNoTracking()
            .SingleOrDefaultAsync(p => p.FromProvince == request.SenderProvince && p.ToProvince == request.ReceiverProvince)
            ?? await _db.PricingRules.AsNoTracking().FirstOrDefaultAsync();
        var basePrice = rule?.BasePrice ?? 15000m;
        var baseWeight = rule?.BaseWeight ?? 1m;
        var rulePricePerKg = rule?.PricePerKg ?? 5000m;
        var weightFee = Math.Round(basePrice + Math.Max(0, billableWeight - baseWeight) * rulePricePerKg, 0);
        var distanceFee = Math.Round(Math.Max(0, request.DistanceKm) * pricePerKm, 0);
        return new AdminPricingEstimateResponseDto(
            volumeWeight,
            billableWeight,
            basePrice,
            baseWeight,
            rulePricePerKg,
            weightFee,
            Math.Max(0, request.DistanceKm),
            distanceFee,
            weightFee + distanceFee);
    }

    public async Task<IReadOnlyList<AdminDirectoryUserDto>> GetAdminDirectoryAsync(long adminId, string? pincode)
    {
        var targetPincode = string.IsNullOrWhiteSpace(pincode) ? await GetAdminBranchPincodeAsync(adminId) : pincode.Trim();
        return await _db.Users.AsNoTracking()
            .Include(u => u.Branch)
            .Where(u => u.Role == UserRoles.Admin && u.Id != adminId && u.Branch != null && u.Branch.Pincode == targetPincode)
            .OrderBy(u => u.FullName)
            .Select(u => new AdminDirectoryUserDto(u.Id, u.FullName, u.Email, u.PhoneNumber, u.BranchId!, u.Branch!.Pincode))
            .ToListAsync();
    }

    public async Task<InternalMessageDto> SendInternalMessageAsync(SendInternalMessageDto request, long adminId)
    {
        var receiver = await _db.Users.SingleOrDefaultAsync(u => u.Id == request.ReceiverId && u.Role == UserRoles.Admin)
            ?? throw new BadHttpRequestException("Receiver admin was not found.");
        var message = new InternalMessage
        {
            SenderId = adminId,
            ReceiverId = receiver.Id,
            Content = request.Content.Trim()
        };
        _db.InternalMessages.Add(message);
        await SaveAsync();
        return await ToMessageDtoAsync(message.Id);
    }

    public async Task<IReadOnlyList<InternalMessageDto>> GetConversationAsync(long otherAdminId, long adminId)
    {
        return await _db.InternalMessages.AsNoTracking()
            .Include(m => m.Sender)
            .Include(m => m.Receiver)
            .Where(m => (m.SenderId == adminId && m.ReceiverId == otherAdminId) || (m.SenderId == otherAdminId && m.ReceiverId == adminId))
            .OrderBy(m => m.CreatedAt)
            .Select(m => ToMessageDto(m))
            .ToListAsync();
    }

    private async Task<Order> GetOrderByCodeAsync(string orderCode)
    {
        return await _db.Orders.SingleOrDefaultAsync(o => o.OrderCode == orderCode)
            ?? throw new KeyNotFoundException("Order was not found.");
    }

    private async Task<User> GetScopedUserAsync(long userId, long adminId)
    {
        var pincode = await GetAdminBranchPincodeAsync(adminId);
        var user = await _db.Users.Include(u => u.Branch).SingleOrDefaultAsync(u => u.Id == userId)
            ?? throw new KeyNotFoundException("User was not found.");
        if (user.Branch?.Pincode != pincode)
        {
            throw new BadHttpRequestException("User is not in admin branch pincode scope.");
        }

        return user;
    }

    private async Task<string?> GetAdminBranchIdAsync(long adminId)
    {
        return await _db.Users.AsNoTracking().Where(u => u.Id == adminId).Select(u => u.BranchId).SingleOrDefaultAsync();
    }

    private async Task<string> GetAdminBranchPincodeAsync(long adminId)
    {
        return await _db.Users.AsNoTracking()
            .Include(u => u.Branch)
            .Where(u => u.Id == adminId && u.Branch != null)
            .Select(u => u.Branch!.Pincode)
            .SingleOrDefaultAsync()
            ?? throw new BadHttpRequestException("Admin branch pincode is required.");
    }

    private async Task<string?> FindBranchIdByPincodeAsync(string pincode)
    {
        return await _db.Branches.AsNoTracking().Where(b => b.Pincode == pincode).Select(b => b.Id).FirstOrDefaultAsync();
    }

    private async Task<Branch> GetBranchAsync(string branchId)
    {
        return await _db.Branches.SingleOrDefaultAsync(b => b.Id == branchId)
            ?? throw new BadHttpRequestException($"Branch '{branchId}' was not found.");
    }

    private static IQueryable<Order> ApplyOrderFilters(IQueryable<Order> orders, AdminOrderQueryDto query)
    {
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            orders = orders.Where(o =>
                o.OrderCode.Contains(search)
                || o.SenderName.Contains(search)
                || o.SenderPhone.Contains(search)
                || o.ReceiverName.Contains(search)
                || o.ReceiverPhone.Contains(search)
                || o.SenderPincode.Contains(search)
                || o.ReceiverPincode.Contains(search));
        }

        if (!string.IsNullOrWhiteSpace(query.Status))
        {
            var status = query.Status.Trim().ToUpperInvariant();
            orders = orders.Where(o => o.Status == status);
        }

        return orders;
    }

    private static IQueryable<Order> ApplyAdminBranchScope(IQueryable<Order> orders, string adminPincode)
    {
        return orders.Where(o => o.SenderPincode == adminPincode || o.ReceiverPincode == adminPincode);
    }

    private static IQueryable<Order> ApplyOrderSort(IQueryable<Order> orders, string? sortBy, string? sortDirection)
    {
        var descending = sortDirection?.Equals("asc", StringComparison.OrdinalIgnoreCase) != true;
        return (sortBy ?? "createdAt").Trim().ToLowerInvariant() switch
        {
            "ordercode" => descending ? orders.OrderByDescending(o => o.OrderCode) : orders.OrderBy(o => o.OrderCode),
            "status" => descending ? orders.OrderByDescending(o => o.Status) : orders.OrderBy(o => o.Status),
            "shippingfee" => descending ? orders.OrderByDescending(o => o.ShippingFee) : orders.OrderBy(o => o.ShippingFee),
            "sender" => descending ? orders.OrderByDescending(o => o.SenderName) : orders.OrderBy(o => o.SenderName),
            "receiver" => descending ? orders.OrderByDescending(o => o.ReceiverName) : orders.OrderBy(o => o.ReceiverName),
            _ => descending ? orders.OrderByDescending(o => o.CreatedAt) : orders.OrderBy(o => o.CreatedAt)
        };
    }

    private static int NormalizePage(int page) => page < 1 ? 1 : page;

    private static int NormalizePageSize(int pageSize) => pageSize is < 1 or > 500 ? 50 : pageSize;

    private static void EnsureStatus(Order order, string expectedStatus)
    {
        if (!order.Status.Equals(expectedStatus, StringComparison.OrdinalIgnoreCase))
        {
            throw new BadHttpRequestException("Không hợp lệ.");
        }
    }

    private static void EnsureMutable(Order order, long actorId)
    {
        if (order.Status is OrderStatuses.Delivered or OrderStatuses.Cancelled)
        {
            throw new BadHttpRequestException("Mã đơn này không thể thao tác nữa.");
        }

        if (order.Status == OrderStatuses.WaitingDelivery && order.DeliveryShipperId is not null && order.DeliveryShipperId != actorId)
        {
            throw new BadHttpRequestException("Đơn hàng đã nằm trong list giao hàng của shipper khác.");
        }
    }

    private void ApplyConcurrencyCheck(Order order, int version)
    {
        if (version > 0)
        {
            _db.Entry(order).Property(o => o.Version).OriginalValue = version;
        }
    }

    private async Task SaveAsync()
    {
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new BadHttpRequestException("Order was already updated by another request.");
        }
    }

    private static async Task<AdminOrderStatsDto> BuildStatsAsync(IQueryable<Order> orders)
    {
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

    private async Task<InternalMessageDto> ToMessageDtoAsync(long messageId)
    {
        var message = await _db.InternalMessages.AsNoTracking()
            .Include(m => m.Sender)
            .Include(m => m.Receiver)
            .SingleAsync(m => m.Id == messageId);
        return ToMessageDto(message);
    }

    private static InternalMessageDto ToMessageDto(InternalMessage message)
    {
        return new InternalMessageDto(
            message.Id,
            message.SenderId,
            message.Sender.FullName,
            message.ReceiverId,
            message.Receiver.FullName,
            message.Content,
            message.IsRead,
            message.CreatedAt);
    }

    private static UserResponseDto ToUserDto(User user)
    {
        return new UserResponseDto(user.Id, user.PhoneNumber, user.Email, user.FullName, user.Role, user.BranchId, user.Status);
    }

    private static OrderResponseDto ToOrderDto(Order order, bool shouldMask)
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

    private static byte[] BuildXlsx(IReadOnlyList<string[]> rows)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            AddZipEntry(archive, "[Content_Types].xml", """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
                  <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
                  <Default Extension="xml" ContentType="application/xml"/>
                  <Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>
                  <Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>
                </Types>
                """);
            AddZipEntry(archive, "_rels/.rels", """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                  <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/>
                </Relationships>
                """);
            AddZipEntry(archive, "xl/_rels/workbook.xml.rels", """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                  <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/>
                </Relationships>
                """);
            AddZipEntry(archive, "xl/workbook.xml", """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">
                  <sheets><sheet name="Orders" sheetId="1" r:id="rId1"/></sheets>
                </workbook>
                """);
            AddZipEntry(archive, "xl/worksheets/sheet1.xml", BuildWorksheetXml(rows));
        }

        return stream.ToArray();
    }

    private static string BuildWorksheetXml(IReadOnlyList<string[]> rows)
    {
        var builder = new StringBuilder();
        builder.Append("""<?xml version="1.0" encoding="UTF-8" standalone="yes"?><worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><sheetData>""");
        for (var rowIndex = 0; rowIndex < rows.Count; rowIndex++)
        {
            builder.Append(CultureInfo.InvariantCulture, $"<row r=\"{rowIndex + 1}\">");
            for (var columnIndex = 0; columnIndex < rows[rowIndex].Length; columnIndex++)
            {
                var cellRef = $"{ColumnName(columnIndex)}{rowIndex + 1}";
                builder.Append(CultureInfo.InvariantCulture, $"<c r=\"{cellRef}\" t=\"inlineStr\"><is><t>{SecurityElement.Escape(rows[rowIndex][columnIndex])}</t></is></c>");
            }

            builder.Append("</row>");
        }

        builder.Append("</sheetData></worksheet>");
        return builder.ToString();
    }

    private static void AddZipEntry(ZipArchive archive, string path, string content)
    {
        var entry = archive.CreateEntry(path);
        using var writer = new StreamWriter(entry.Open(), Encoding.UTF8);
        writer.Write(content);
    }

    private static string ColumnName(int columnIndex)
    {
        var dividend = columnIndex + 1;
        var columnName = string.Empty;
        while (dividend > 0)
        {
            var modulo = (dividend - 1) % 26;
            columnName = Convert.ToChar('A' + modulo) + columnName;
            dividend = (dividend - modulo) / 26;
        }

        return columnName;
    }
}

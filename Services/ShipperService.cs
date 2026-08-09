using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using TARS_BACKEND.Data;
using TARS_BACKEND.DTOs;
using TARS_BACKEND.Models;

namespace TARS_BACKEND.Services
{
    // ==========================================
    // 1. INTERFACE DEFINITION
    // ==========================================
    public interface IShipperService
    {
        Task<BatchScanResultDto> PickupBatchAsync(long shipperId, List<string> orderCodes);
        Task<BatchScanResultDto> StartDeliveryBatchAsync(long shipperId, List<string> orderCodes);
        Task<bool> CompleteDeliveryAsync(long shipperId, CompleteDeliveryDto dto);
        Task<List<ShipperOrderDto>> GetActiveDeliveriesAsync(long shipperId);
        Task<List<ShipperOrderDto>> GetHistoryAsync(long shipperId, string? filterType);
    }

    // ==========================================
    // 2. IMPLEMENTATION CLASS
    // ==========================================
    public class ShipperService : IShipperService
    {
        private readonly ApplicationDbContext _db;

        public ShipperService(ApplicationDbContext db)
        {
            _db = db;
        }

        // 1. Quét lấy hàng tại nhà khách hàng loạt (Batch Pick-up)
        public async Task<BatchScanResultDto> PickupBatchAsync(long shipperId, List<string> orderCodes)
        {
            var result = new BatchScanResultDto();
            var shipper = await _db.Users.FindAsync(shipperId);
            var orders = await _db.Orders.Where(o => orderCodes.Contains(o.OrderCode)).ToListAsync();

            foreach (var code in orderCodes)
            {
                var order = orders.FirstOrDefault(o => o.OrderCode == code);
                if (order == null)
                {
                    result.FailureCount++;
                    result.Errors.Add($"Mã đơn {code} không tồn tại.");
                    continue;
                }

                // Kiểm tra trạng thái phải là WaitingPickup ("CREATED")
                if (order.Status != OrderStatuses.WaitingPickup)
                {
                    result.FailureCount++;
                    result.Errors.Add($"Đơn {code} không ở trạng thái 'Chờ lấy hàng' (Trạng thái hiện tại: {order.Status}).");
                    continue;
                }

                // Đổi trạng thái -> PickedUp ("PICKED") & Gán Shipper lấy hàng
                order.Status = OrderStatuses.PickedUp;
                order.PickupShipperId = shipperId;
                order.Version += 1;

                _db.OrderLogs.Add(new OrderLog
                {
                    OrderId = order.Id,
                    ActorId = shipperId,
                    Action = "SCAN_PICKUP",
                    Note = $"Shipper {shipper?.FullName ?? shipperId.ToString()} đã lấy hàng thành công.",
                    CreatedAt = DateTime.UtcNow
                });

                result.SuccessCount++;
            }

            await _db.SaveChangesAsync();
            return result;
        }

        // 2. Quét nhận đơn đi giao từ bưu cục (Bật Lock & Chống xung đột)
        public async Task<BatchScanResultDto> StartDeliveryBatchAsync(long shipperId, List<string> orderCodes)
        {
            var result = new BatchScanResultDto();
            var orders = await _db.Orders
                .Include(o => o.DeliveryShipper)
                .Where(o => orderCodes.Contains(o.OrderCode))
                .ToListAsync();

            foreach (var code in orderCodes)
            {
                var order = orders.FirstOrDefault(o => o.OrderCode == code);
                if (order == null)
                {
                    result.FailureCount++;
                    result.Errors.Add($"Mã đơn {code} không tồn tại.");
                    continue;
                }

                // Xử lý xung đột: Đơn đã được Shipper khác nhận giao (WaitingDelivery - "DELIVERING")
                if (order.Status == OrderStatuses.WaitingDelivery && order.DeliveryShipperId != shipperId)
                {
                    string activeShipperName = order.DeliveryShipper?.FullName ?? "Shipper khác";
                    result.FailureCount++;
                    result.Errors.Add($"Đơn hàng {code} đang được Shipper '{activeShipperName}' đi giao!");
                    continue;
                }

                // Chỉ nhận đơn đang ở trạng thái ArrivedAtBranch ("ARRIVED_BRANCH")
                if (order.Status != OrderStatuses.ArrivedAtBranch)
                {
                    result.FailureCount++;
                    result.Errors.Add($"Đơn hàng {code} chưa ở trạng thái 'Đã tới bưu cục' (Trạng thái hiện tại: {order.Status}).");
                    continue;
                }

                // Đổi trạng thái -> WaitingDelivery ("DELIVERING") & Gán Shipper giao hàng
                order.Status = OrderStatuses.WaitingDelivery;
                order.DeliveryShipperId = shipperId;
                order.Version += 1;

                _db.OrderLogs.Add(new OrderLog
                {
                    OrderId = order.Id,
                    ActorId = shipperId,
                    Action = "SCAN_DELIVERY",
                    Note = "Shipper đã nhận đơn từ bưu cục và bắt đầu chuyến giao hàng.",
                    CreatedAt = DateTime.UtcNow
                });

                result.SuccessCount++;
            }

            await _db.SaveChangesAsync();
            return result;
        }

        // 3. Hoàn thành giao hàng (Upload 2 ảnh + Xác nhận thanh toán)
        public async Task<bool> CompleteDeliveryAsync(long shipperId, CompleteDeliveryDto dto)
        {
            var order = await _db.Orders.FindAsync(dto.OrderId);
            if (order == null || order.DeliveryShipperId != shipperId) return false;

            if (dto.ProofImages == null || dto.ProofImages.Count < 2)
                throw new ArgumentException("Yêu cầu chụp đủ ít nhất 2 tấm ảnh bằng chứng giao hàng.");

            // Lưu mảng ảnh dạng JSON string vào cột ProofDeliveryImages
            order.ProofDeliveryImages = JsonSerializer.Serialize(dto.ProofImages);
            order.Status = OrderStatuses.Delivered;
            order.DeliveredAt = DateTime.UtcNow;
            order.Version += 1;

            _db.OrderLogs.Add(new OrderLog
            {
                OrderId = order.Id,
                ActorId = shipperId,
                Action = "DELIVERED_SUCCESS",
                Note = "Giao hàng thành công & Khách hàng đã thanh toán.",
                CreatedAt = DateTime.UtcNow
            });

            return await _db.SaveChangesAsync() > 0;
        }

        // 4. Lấy danh sách đơn hàng đang đi giao (Tab Hàng đang giao)
        public async Task<List<ShipperOrderDto>> GetActiveDeliveriesAsync(long shipperId)
        {
            return await _db.Orders
                .Where(o => o.DeliveryShipperId == shipperId && o.Status == OrderStatuses.WaitingDelivery)
                .OrderByDescending(o => o.CreatedAt)
                .Select(o => new ShipperOrderDto
                {
                    Id = o.Id,
                    OrderCode = o.OrderCode,
                    SenderName = o.SenderName,
                    SenderPhone = o.SenderPhone,
                    SenderAddress = o.SenderAddress,
                    ReceiverName = o.ReceiverName,
                    ReceiverPhone = o.ReceiverPhone,
                    ReceiverAddress = o.ReceiverAddress,
                    CodAmount = o.CodAmount,
                    ShippingFee = o.ShippingFee,
                    Status = o.Status,
                    CreatedAt = o.CreatedAt
                }).ToListAsync();
        }

        // 5. Lấy lịch sử giao/nhận hàng của Shipper
        public async Task<List<ShipperOrderDto>> GetHistoryAsync(long shipperId, string? filterType)
        {
            var query = _db.Orders.AsQueryable();

            if (filterType == OrderStatuses.PickedUp) // "PICKED" - Đơn đã gom tại nhà khách
            {
                query = query.Where(o => o.PickupShipperId == shipperId);
            }
            else if (filterType == OrderStatuses.Cancelled) // "CANCELLED" - Đơn bị hủy
            {
                query = query.Where(o => (o.DeliveryShipperId == shipperId || o.PickupShipperId == shipperId) && o.Status == OrderStatuses.Cancelled);
            }
            else // Mặc định: OrderStatuses.Delivered ("DELIVERED") - Đơn giao thành công
            {
                query = query.Where(o => o.DeliveryShipperId == shipperId && o.Status == OrderStatuses.Delivered);
            }

            return await query.OrderByDescending(o => o.CreatedAt)
                .Select(o => new ShipperOrderDto
                {
                    Id = o.Id,
                    OrderCode = o.OrderCode,
                    SenderName = o.SenderName,
                    SenderPhone = o.SenderPhone,
                    ReceiverName = o.ReceiverName,
                    ReceiverPhone = o.ReceiverPhone,
                    CodAmount = o.CodAmount,
                    ShippingFee = o.ShippingFee,
                    Status = o.Status,
                    CreatedAt = o.CreatedAt
                }).ToListAsync();
        }
    }
}
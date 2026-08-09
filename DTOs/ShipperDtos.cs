namespace TARS_BACKEND.DTOs
{
    // DTO gửi mảng mã đơn QR quét hàng loạt
    public class BatchScanDto
    {
        public List<string> OrderCodes { get; set; } = new();
    }

    // Response kết quả quét hàng loạt
    public class BatchScanResultDto
    {
        public int SuccessCount { get; set; }
        public int FailureCount { get; set; }
        public List<string> Errors { get; set; } = new();
    }

    // DTO gửi từ client khi hoàn thành giao hàng
    public class CompleteDeliveryDto
    {
        public long OrderId { get; set; }
        public List<string> ProofImages { get; set; } = new(); // Bắt buộc đủ 2 ảnh
    }

    // DTO hiển thị đơn hàng trong danh sách của Shipper
    public class ShipperOrderDto
    {
        public long Id { get; set; }
        public string OrderCode { get; set; } = string.Empty;
        public string SenderName { get; set; } = string.Empty;
        public string SenderPhone { get; set; } = string.Empty;
        public string SenderAddress { get; set; } = string.Empty;
        public string ReceiverName { get; set; } = string.Empty;
        public string ReceiverPhone { get; set; } = string.Empty;
        public string ReceiverAddress { get; set; } = string.Empty;
        public decimal CodAmount { get; set; }
        public decimal ShippingFee { get; set; }
        public string Status { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
    }
}
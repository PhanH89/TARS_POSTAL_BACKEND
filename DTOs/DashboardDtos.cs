namespace TARS_BACKEND.DTOs;

public record ShipperStatsDto(
    long ShipperId,
    DateTime From,
    DateTime To,
    int TotalPicked,
    int TotalDelivered,
    int TotalFailed,
    decimal TotalCodCollected,
    decimal EstimatedSalary);

public record AdminOrderStatsDto(
    int TotalOrders,
    int WaitingPickup,
    int PickedUp,
    int InTransit,
    int ArrivedAtBranch,
    int WaitingDelivery,
    int Delivered,
    int Cancelled,
    int Warning,
    int Overdue);

using TechRental.Web.Domain.Enums;

namespace TechRental.Web.Modules.Booking;

public sealed class CartViewModel
{
    public DateTime? StartDate { get; init; }
    public DateTime? EndDate { get; init; }
    public IReadOnlyList<CartLineViewModel> Items { get; init; } = [];
    public IReadOnlyList<PendingUnpaidOrderViewModel> PendingUnpaidOrders { get; set; } = [];
    public int ItemCount => Items.Sum(item => item.Quantity);
    public decimal DailySubtotal => Items.Sum(item => item.Quantity * item.RentalPricePerDay);
    public decimal DepositTotal => Items.Sum(item => item.Quantity * item.DepositAmount);
}

public sealed class PendingUnpaidOrderViewModel
{
    public int OrderId { get; init; }
    public string OrderCode { get; init; } = string.Empty;
    public DateTime StartDate { get; init; }
    public DateTime EndDate { get; init; }
    public decimal TotalAmount { get; init; }
    public int InitialPaymentId { get; init; }
    public decimal InitialPaymentAmount { get; init; }
    public PaymentMethod InitialPaymentMethod { get; init; }
    public PaymentStatus InitialPaymentStatus { get; init; }
    public DateTime PaymentDeadlineUtc { get; init; }
    public string ItemsSummary { get; init; } = string.Empty;
}

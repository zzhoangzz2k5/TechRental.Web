namespace TechRental.Web.Modules.Booking;

public sealed class CartViewModel
{
    public DateTime? StartDate { get; init; }
    public DateTime? EndDate { get; init; }
    public IReadOnlyList<CartLineViewModel> Items { get; init; } = [];
    public int ItemCount => Items.Sum(item => item.Quantity);
    public decimal DailySubtotal => Items.Sum(item => item.Quantity * item.RentalPricePerDay);
    public decimal DepositTotal => Items.Sum(item => item.Quantity * item.DepositAmount);
}

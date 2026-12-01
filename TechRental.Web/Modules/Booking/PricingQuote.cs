namespace TechRental.Web.Modules.Booking;

public sealed class PricingQuote
{
    public IReadOnlyList<PricingLine> Lines { get; init; } = [];
    public int RentalDays { get; init; }
    public decimal RentalSubtotal { get; init; }
    public decimal TierDiscountAmount { get; init; }
    public decimal CouponDiscountAmount { get; init; }
    public decimal DiscountAmount => TierDiscountAmount + CouponDiscountAmount;
    public decimal TotalAmount { get; init; }
    public decimal DepositAmount { get; init; }
    public decimal BookingFeeAmount { get; init; }
    public decimal AmountDueOnline { get; init; }
    public decimal AppliedDiscountPercent { get; init; }
    public string? CouponCode { get; init; }
}

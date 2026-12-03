using TechRental.Web.Domain;
using TechRental.Web.Domain.Entities;

namespace TechRental.Web.Modules.Operations;

public sealed class RentalPolicyOptions
{
    public decimal LateFeePerProductPerDay { get; set; } = 250000m;
    public decimal LateFeeMultiplier { get; set; } = 1.5m;
    public decimal DefaultDamageFee { get; set; } = 500000m;
    public int UnpaidOrderTimeoutMinutes { get; set; } = 60;

    public int EffectiveUnpaidOrderTimeoutMinutes => UnpaidOrderTimeoutMinutes > 0 ? UnpaidOrderTimeoutMinutes : 60;

    public DateTime GetPaymentDeadlineUtc(RentalOrder order)
    {
        var createdUtc = order.CreatedAtUtc.Kind == DateTimeKind.Utc
            ? order.CreatedAtUtc
            : DateTime.SpecifyKind(order.CreatedAtUtc, DateTimeKind.Utc);
        return createdUtc.AddMinutes(EffectiveUnpaidOrderTimeoutMinutes);
    }

    public bool IsPaymentExpired(RentalOrder order, DateTime? utcNow = null) =>
        (utcNow ?? DateTime.UtcNow) >= GetPaymentDeadlineUtc(order);

    public decimal CalculateDailyLateFee(RentalOrderDetail detail)
    {
        var multiplier = LateFeeMultiplier > 0 ? LateFeeMultiplier : 1.5m;
        var scaledFee = Math.Round(detail.UnitPricePerDay * multiplier, 0, MidpointRounding.AwayFromZero);
        return Math.Max(scaledFee, LateFeePerProductPerDay) * detail.Quantity;
    }

    public decimal CalculateDailyLateFee(IEnumerable<RentalOrderDetail> details) =>
        details.Sum(CalculateDailyLateFee);

    public (int LateDays, decimal DailyLateFee, decimal TotalLateFee) CalculateOverdue(RentalOrder order, DateTime? asOfDate = null)
    {
        var today = (asOfDate ?? VietnamClock.Today).Date;
        var lateDays = Math.Max(0, (today - order.EndDate.Date).Days);
        var dailyLateFee = CalculateDailyLateFee(order.Details);
        return (lateDays, dailyLateFee, lateDays * dailyLateFee);
    }
}

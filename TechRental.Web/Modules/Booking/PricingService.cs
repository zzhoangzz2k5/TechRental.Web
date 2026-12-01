using TechRental.Web.Domain.Entities;
using TechRental.Web.Domain.Enums;

namespace TechRental.Web.Modules.Booking;

public sealed class PricingService
{
    public PricingQuote Calculate(
        IReadOnlyCollection<(Product Product, int Quantity)> items,
        DateTime startDate,
        DateTime endDate,
        DepositOption depositOption,
        Coupon? coupon)
    {
        var days = (endDate.Date - startDate.Date).Days + 1;
        if (days < 1) throw new ArgumentException("Ngày kết thúc phải cùng hoặc sau ngày bắt đầu.");

        var lines = items.Select(item => new PricingLine
        {
            ProductId = item.Product.Id,
            ProductName = item.Product.Name,
            Quantity = item.Quantity,
            UnitPricePerDay = item.Product.RentalPricePerDay,
            RentalDays = days,
            LineTotal = item.Product.RentalPricePerDay * item.Quantity * days
        }).ToList();

        var subtotal = lines.Sum(line => line.LineTotal);
        var tierPercent = days >= 7 ? 20m : days >= 3 ? 10m : 0m;
        var tierDiscount = Math.Round(subtotal * tierPercent / 100m, 0, MidpointRounding.AwayFromZero);
        var afterTierDiscount = Math.Max(0, subtotal - tierDiscount);

        var couponDiscount = 0m;
        if (coupon is { IsActive: true } && subtotal >= coupon.MinimumOrderAmount)
        {
            var now = DateTime.UtcNow;
            if (coupon.StartsAtUtc <= now && coupon.EndsAtUtc >= now)
            {
                couponDiscount = Math.Round(afterTierDiscount * coupon.DiscountPercent / 100m, 0, MidpointRounding.AwayFromZero);
                if (coupon.MaximumDiscountAmount.HasValue)
                {
                    couponDiscount = Math.Min(couponDiscount, coupon.MaximumDiscountAmount.Value);
                }
                couponDiscount = Math.Clamp(couponDiscount, 0m, afterTierDiscount);
            }
        }

        var total = Math.Max(0, afterTierDiscount - couponDiscount);
        var cashDeposit = depositOption == DepositOption.FullMoneyDeposit
            ? items.Sum(item => item.Product.DepositAmount * item.Quantity)
            : 0m;
        var bookingFee = depositOption == DepositOption.BookingFeeAndIdCard
            ? Math.Ceiling(total * 0.30m)
            : 0m;

        return new PricingQuote
        {
            Lines = lines,
            RentalDays = days,
            RentalSubtotal = subtotal,
            TierDiscountAmount = tierDiscount,
            CouponDiscountAmount = couponDiscount,
            TotalAmount = total,
            DepositAmount = cashDeposit,
            BookingFeeAmount = bookingFee,
            AmountDueOnline = depositOption == DepositOption.FullMoneyDeposit ? total + cashDeposit : bookingFee,
            AppliedDiscountPercent = subtotal == 0 ? 0 : Math.Round((tierDiscount + couponDiscount) * 100m / subtotal, 2),
            CouponCode = couponDiscount > 0 ? coupon?.Code : null
        };
    }
}

using System.Data;
using Microsoft.EntityFrameworkCore;
using TechRental.Web.Data;
using TechRental.Web.Domain.Entities;
using TechRental.Web.Domain.Enums;
using TechRental.Web.Domain;
using TechRental.Web.Modules.Auth;
using TechRental.Web.Modules.Operations;

namespace TechRental.Web.Modules.Booking;

public sealed class OrderService
{
    private readonly ApplicationDbContext _db;
    private readonly AvailabilityService _availabilityService;
    private readonly PricingService _pricingService;
    private readonly CartService _cartService;
    private readonly EmailNotifyService _emailNotifyService;

    public OrderService(ApplicationDbContext db, AvailabilityService availabilityService, PricingService pricingService, CartService cartService, EmailNotifyService emailNotifyService)
    {
        _db = db;
        _availabilityService = availabilityService;
        _pricingService = pricingService;
        _cartService = cartService;
        _emailNotifyService = emailNotifyService;
    }

    public async Task<PricingQuote> GetQuoteAsync(CheckoutViewModel model, CancellationToken cancellationToken = default)
    {
        ValidateDates(model.StartDate, model.EndDate);
        var lines = _cartService.GetLines();
        var items = await LoadProductsAsync(lines, cancellationToken);
        foreach (var line in lines)
        {
            var availability = await _availabilityService.CheckAsync(line.ProductId, line.Quantity, model.StartDate!.Value, model.EndDate!.Value, cancellationToken);
            if (!availability.IsAvailable)
                throw new InvalidOperationException($"{items.Single(item => item.Product.Id == line.ProductId).Product.Name}: chỉ còn {availability.AvailableQuantity} thiết bị trong khoảng ngày bạn chọn.");
        }
        var coupon = await FindValidCouponAsync(model.CouponCode, cancellationToken);
        if (!string.IsNullOrWhiteSpace(model.CouponCode) && coupon is null)
        {
            throw new InvalidOperationException("Mã giảm giá không tồn tại, đã hết hạn hoặc chưa đạt giá trị đơn tối thiểu.");
        }
        var quote = _pricingService.Calculate(items, model.StartDate!.Value, model.EndDate!.Value, model.DepositOption, coupon);
        if (coupon is not null && quote.CouponDiscountAmount == 0)
            throw new InvalidOperationException($"Đơn hàng chưa đạt giá trị tối thiểu {coupon.MinimumOrderAmount:N0}đ để dùng mã {coupon.Code}.");
        return quote;
    }

    public async Task<RentalOrder> CreateAsync(string userId, CheckoutViewModel model, CancellationToken cancellationToken = default)
    {
        ValidateDates(model.StartDate, model.EndDate);
        var user = await _db.Users.SingleOrDefaultAsync(candidate => candidate.Id == userId, cancellationToken)
            ?? throw new InvalidOperationException("Không tìm thấy tài khoản.");
        if (!ProfileKycService.IsComplete(user))
        {
            throw new InvalidOperationException("Hãy cập nhật số điện thoại và CCCD/CMND trong hồ sơ trước khi đặt thuê.");
        }

        var lines = _cartService.GetLines();
        if (lines.Count == 0) throw new InvalidOperationException("Giỏ thuê đang trống.");

        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var items = await LoadProductsAsync(lines, cancellationToken);
        foreach (var line in lines)
        {
            var availability = await _availabilityService.CheckAsync(line.ProductId, line.Quantity, model.StartDate!.Value, model.EndDate!.Value, cancellationToken);
            if (!availability.IsAvailable)
            {
                var product = items.Single(item => item.Product.Id == line.ProductId).Product;
                throw new InvalidOperationException($"{product.Name}: chỉ còn {availability.AvailableQuantity} thiết bị trong khoảng ngày bạn chọn.");
            }
        }

        var coupon = await FindValidCouponAsync(model.CouponCode, cancellationToken);
        if (!string.IsNullOrWhiteSpace(model.CouponCode) && coupon is null)
        {
            throw new InvalidOperationException("Mã giảm giá không tồn tại, đã hết hạn hoặc chưa đạt giá trị đơn tối thiểu.");
        }

        var startDate = model.StartDate.GetValueOrDefault();
        var endDate = model.EndDate.GetValueOrDefault();
        var quote = _pricingService.Calculate(items, startDate, endDate, model.DepositOption, coupon);
        if (coupon is not null && quote.CouponDiscountAmount == 0)
            throw new InvalidOperationException($"Đơn hàng chưa đạt giá trị tối thiểu {coupon.MinimumOrderAmount:N0}đ để dùng mã {coupon.Code}.");
        var order = new RentalOrder
        {
            OrderCode = $"TR{DateTime.UtcNow:yyMMddHHmmss}{Random.Shared.Next(100, 999)}",
            UserId = userId,
            StartDate = startDate.Date,
            EndDate = endDate.Date,
            Status = OrderStatus.Pending,
            DepositOption = model.DepositOption,
            RentalSubtotal = quote.RentalSubtotal,
            DiscountAmount = quote.DiscountAmount,
            TotalAmount = quote.TotalAmount,
            BookingFeeAmount = quote.BookingFeeAmount,
            DepositAmount = quote.DepositAmount,
            CouponId = coupon?.Id,
            CreatedAtUtc = DateTime.UtcNow
        };

        foreach (var item in items)
        {
            var lineQuote = quote.Lines.Single(line => line.ProductId == item.Product.Id);
            var detail = new RentalOrderDetail
            {
                ProductId = item.Product.Id,
                Quantity = item.Quantity,
                UnitPricePerDay = item.Product.RentalPricePerDay,
                RentalDays = quote.RentalDays,
                LineTotal = lineQuote.LineTotal
            };
            detail.AccessoryChecklists.Add(new OrderAccessoryChecklist
            {
                AccessoryName = $"Thiết bị: {item.Product.Name}",
                ExpectedQuantity = item.Quantity,
                HandedOverQuantity = 0,
                ReturnedQuantity = 0
            });
            foreach (var accessory in item.Product.Accessories)
            {
                detail.AccessoryChecklists.Add(new OrderAccessoryChecklist
                {
                    AccessoryName = accessory.Name,
                    ExpectedQuantity = accessory.Quantity * item.Quantity,
                    HandedOverQuantity = 0,
                    ReturnedQuantity = 0
                });
            }
            order.Details.Add(detail);
        }

        order.PaymentTransactions.Add(new PaymentTransaction
        {
            Amount = quote.AmountDueOnline,
            Method = model.PaymentMethod,
            Type = PaymentType.RentalAndDeposit,
            Status = PaymentStatus.Pending,
            CreatedAtUtc = DateTime.UtcNow
        });
        if (model.DepositOption == DepositOption.BookingFeeAndIdCard && quote.TotalAmount > quote.BookingFeeAmount)
        {
            order.PaymentTransactions.Add(new PaymentTransaction
            {
                Amount = quote.TotalAmount - quote.BookingFeeAmount,
                Method = PaymentMethod.Cash,
                Type = PaymentType.RemainingBalance,
                Status = PaymentStatus.Pending,
                CreatedAtUtc = DateTime.UtcNow
            });
        }

        _db.RentalOrders.Add(order);
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        _cartService.Clear();
        await _emailNotifyService.SendOrderConfirmationAsync(user, order, cancellationToken);
        return order;
    }

    private async Task<IReadOnlyCollection<(Product Product, int Quantity)>> LoadProductsAsync(IReadOnlyList<CartLine> lines, CancellationToken cancellationToken)
    {
        if (lines.Count == 0) throw new InvalidOperationException("Giỏ thuê đang trống.");
        var quantities = lines.ToDictionary(line => line.ProductId, line => line.Quantity);
        var products = await _db.Products
            .Where(product => product.IsActive && quantities.Keys.Contains(product.Id))
            .Include(product => product.Accessories)
            .ToListAsync(cancellationToken);
        if (products.Count != lines.Count) throw new InvalidOperationException("Một số thiết bị trong giỏ không còn được cho thuê.");
        return products.Select(product => (product, quantities[product.Id])).ToList();
    }

    private async Task<Coupon?> FindValidCouponAsync(string? code, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;
        var now = DateTime.UtcNow;
        return await _db.Coupons.SingleOrDefaultAsync(coupon => coupon.Code == code.Trim().ToUpper()
            && coupon.IsActive && coupon.StartsAtUtc <= now && coupon.EndsAtUtc >= now, cancellationToken);
    }

    private static void ValidateDates(DateTime? startDate, DateTime? endDate)
    {
        if (!startDate.HasValue || !endDate.HasValue)
            throw new InvalidOperationException("Vui lòng chọn ngày nhận và ngày trả.");
        if (startDate.Value.Date < VietnamClock.Today)
            throw new InvalidOperationException("Ngày nhận không thể nằm trong quá khứ.");
        if (endDate.Value.Date < startDate.Value.Date)
            throw new InvalidOperationException("Ngày trả phải cùng hoặc sau ngày nhận.");
        if ((endDate.Value.Date - startDate.Value.Date).Days > 89)
            throw new InvalidOperationException("Một lượt thuê không thể dài hơn 90 ngày.");
    }
}

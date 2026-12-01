using TechRental.Web.Domain.Enums;

namespace TechRental.Web.Domain.Entities;

public class RentalOrder
{
    public int Id { get; set; }
    public string OrderCode { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public ApplicationUser User { get; set; } = null!;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public OrderStatus Status { get; set; } = OrderStatus.Pending;
    public DepositOption DepositOption { get; set; }
    public decimal RentalSubtotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal BookingFeeAmount { get; set; }
    public decimal DepositAmount { get; set; }
    public decimal PenaltyAmount { get; set; }
    public decimal RefundAmount { get; set; }
    public DateTime? ReturnedAtUtc { get; set; }
    public DateTime? HandedOverAtUtc { get; set; }
    public string? HandoverStaffId { get; set; }
    public string? ReturnStaffId { get; set; }
    public DateTime? ReturnReminderSentAtUtc { get; set; }
    public int? CouponId { get; set; }
    public Coupon? Coupon { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public ICollection<RentalOrderDetail> Details { get; set; } = new List<RentalOrderDetail>();
    public ICollection<PaymentTransaction> PaymentTransactions { get; set; } = new List<PaymentTransaction>();
    public ICollection<RentalExtensionRequest> ExtensionRequests { get; set; } = new List<RentalExtensionRequest>();
}

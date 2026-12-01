using System.ComponentModel.DataAnnotations;
using TechRental.Web.Domain.Enums;

namespace TechRental.Web.Modules.Booking;

public sealed class CheckoutViewModel
{
    [Required, EmailAddress, RegularExpression(@"^\s*[^@\s]+@[gG][mM][aA][iI][lL]\.[cC][oO][mM]\s*$", ErrorMessage = "Vui lòng nhập địa chỉ Gmail kết thúc bằng @gmail.com.")]
    [Display(Name = "Gmail nhận thông báo đơn thuê")]
    public string NotificationEmail { get; set; } = string.Empty;

    [Required, DataType(DataType.Date)]
    [Display(Name = "Ngày nhận")]
    public DateTime? StartDate { get; set; }

    [Required, DataType(DataType.Date)]
    [Display(Name = "Ngày trả")]
    public DateTime? EndDate { get; set; }

    [Display(Name = "Hình thức đặt cọc")]
    public DepositOption DepositOption { get; set; } = DepositOption.FullMoneyDeposit;

    [Display(Name = "Phương thức thanh toán")]
    public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.VNPay;

    [StringLength(40)]
    [Display(Name = "Mã ưu đãi")]
    public string? CouponCode { get; set; }

    public CartViewModel Cart { get; set; } = new();
    public PricingQuote? Quote { get; set; }
    public string? CouponMessage { get; set; }
}

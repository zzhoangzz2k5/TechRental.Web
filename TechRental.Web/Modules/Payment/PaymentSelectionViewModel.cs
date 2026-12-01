using TechRental.Web.Domain.Entities;
using TechRental.Web.Domain.Enums;

namespace TechRental.Web.Modules.Payment;

public sealed class PaymentSelectionViewModel
{
    public PaymentTransaction Payment { get; init; } = null!;
    public bool IsLockedToCurrentMethod { get; init; }
    public string Heading => Payment.Type == PaymentType.Extension ? "Chọn phương thức thanh toán gia hạn" : "Chọn phương thức thanh toán đơn thuê";
}

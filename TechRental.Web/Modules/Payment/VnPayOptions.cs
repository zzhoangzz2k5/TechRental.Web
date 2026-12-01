namespace TechRental.Web.Modules.Payment;

public sealed class VnPayOptions
{
    public string BaseUrl { get; set; } = "https://sandbox.vnpayment.vn/paymentv2/vpcpay.html";
    public string TmnCode { get; set; } = string.Empty;
    public string HashSecret { get; set; } = string.Empty;
    public string PublicBaseUrl { get; set; } = string.Empty;
    public string ReturnPath { get; set; } = "/thanh-toan/vnpay-return";
    public int ExpireMinutes { get; set; } = 15;
}

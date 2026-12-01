namespace TechRental.Web.Modules.Payment;

public sealed class MomoOptions
{
    public string ApiUrl { get; set; } = "https://test-payment.momo.vn/v2/gateway/api/create";
    public string PartnerCode { get; set; } = string.Empty;
    public string AccessKey { get; set; } = string.Empty;
    public string SecretKey { get; set; } = string.Empty;
    public string PublicBaseUrl { get; set; } = string.Empty;
    public string ReturnPath { get; set; } = "/thanh-toan/momo-return";
    public string IpnPath { get; set; } = "/thanh-toan/momo-ipn";
}

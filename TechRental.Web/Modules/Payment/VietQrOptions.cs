namespace TechRental.Web.Modules.Payment;

public sealed class VietQrOptions
{
    public string BankBin { get; set; } = string.Empty;
    public string AccountNumber { get; set; } = string.Empty;
    public string AccountName { get; set; } = "TECHRENTAL";
}

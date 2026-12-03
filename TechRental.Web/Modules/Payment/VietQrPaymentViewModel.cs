namespace TechRental.Web.Modules.Payment;

public sealed class VietQrPaymentViewModel
{
    public int OrderId { get; init; }
    public string OrderCode { get; init; } = string.Empty;
    public int? PaymentId { get; init; }
    public string TransferMemo { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public string AccountName { get; init; } = string.Empty;
    public string BankBin { get; init; } = string.Empty;
    public string AccountNumber { get; init; } = string.Empty;
    public string QrPngBase64 { get; init; } = string.Empty;
    public DateTime? PaymentDeadlineUtc { get; set; }
}

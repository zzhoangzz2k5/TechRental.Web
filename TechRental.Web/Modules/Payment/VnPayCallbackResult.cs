namespace TechRental.Web.Modules.Payment;

public sealed class VnPayCallbackResult
{
    public bool IsValid { get; init; }
    public bool IsPaid { get; init; }
    public bool AlreadyProcessed { get; init; }
    public bool IsExtensionPayment { get; init; }
    public int? OrderId { get; init; }
    public int? PaymentId { get; init; }
    public string ResponseCode { get; init; } = "99";
    public string Message { get; init; } = "Unknown error";
}

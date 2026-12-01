namespace TechRental.Web.Modules.Operations;

public sealed class HandoverDocumentViewModel
{
    public string OrderCode { get; init; } = string.Empty;
    public string CustomerName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string PhoneNumber { get; init; } = string.Empty;
    public string IdentityCardNumber { get; init; } = string.Empty;
    public string Address { get; init; } = string.Empty;
    public DateTime StartDate { get; init; }
    public DateTime EndDate { get; init; }
    public decimal RentalTotal { get; init; }
    public decimal DepositAmount { get; init; }
    public decimal BookingFeeAmount { get; init; }
    public IReadOnlyList<HandoverDocumentLineViewModel> Lines { get; init; } = [];
    public DateTime? HandedOverAtUtc { get; init; }
    public IReadOnlyList<HandoverAccessoryViewModel> Checklist { get; init; } = [];
}

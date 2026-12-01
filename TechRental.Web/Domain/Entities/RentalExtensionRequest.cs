using TechRental.Web.Domain.Enums;

namespace TechRental.Web.Domain.Entities;

public class RentalExtensionRequest
{
    public int Id { get; set; }
    public int RentalOrderId { get; set; }
    public RentalOrder RentalOrder { get; set; } = null!;
    public DateTime RequestedEndDate { get; set; }
    public decimal QuotedAmount { get; set; }
    public ExtensionRequestStatus Status { get; set; } = ExtensionRequestStatus.Pending;
    public DateTime RequestedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? DecidedAtUtc { get; set; }
    public string? StaffNote { get; set; }
}

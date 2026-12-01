using System.ComponentModel.DataAnnotations;

namespace TechRental.Web.Modules.Operations;

public sealed class CouponAdminViewModel
{
    public int? Id { get; set; }
    [Required, StringLength(40)] public string Code { get; set; } = string.Empty;
    [Required, StringLength(250)] public string Description { get; set; } = string.Empty;
    [Range(0.01, 100)] public decimal DiscountPercent { get; set; }
    [Range(0, 1000000000)] public decimal? MaximumDiscountAmount { get; set; }
    [Range(0, 1000000000)] public decimal MinimumOrderAmount { get; set; }
    [DataType(DataType.Date)] public DateTime StartsAt { get; set; } = TechRental.Web.Domain.VietnamClock.Today;
    [DataType(DataType.Date)] public DateTime EndsAt { get; set; } = TechRental.Web.Domain.VietnamClock.Today.AddMonths(1);
}

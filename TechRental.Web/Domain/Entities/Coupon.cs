namespace TechRental.Web.Domain.Entities;

public class Coupon
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal DiscountPercent { get; set; }
    public decimal? MaximumDiscountAmount { get; set; }
    public decimal MinimumOrderAmount { get; set; }
    public DateTime StartsAtUtc { get; set; }
    public DateTime EndsAtUtc { get; set; }
    public bool IsActive { get; set; } = true;
    public ICollection<RentalOrder> RentalOrders { get; set; } = new List<RentalOrder>();
}

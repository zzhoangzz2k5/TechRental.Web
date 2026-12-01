namespace TechRental.Web.Domain.Entities;

public class RentalOrderDetail
{
    public int Id { get; set; }
    public int RentalOrderId { get; set; }
    public RentalOrder RentalOrder { get; set; } = null!;
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public int Quantity { get; set; }
    public decimal UnitPricePerDay { get; set; }
    public int RentalDays { get; set; }
    public decimal LineTotal { get; set; }
    public ICollection<OrderAccessoryChecklist> AccessoryChecklists { get; set; } = new List<OrderAccessoryChecklist>();
}

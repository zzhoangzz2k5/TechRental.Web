namespace TechRental.Web.Domain.Entities;

public class Product
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Specifications { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }
    public decimal RentalPricePerDay { get; set; }
    public decimal DepositAmount { get; set; }
    public int TotalQuantity { get; set; }
    public int MaintenanceQuantity { get; set; }
    public bool IsActive { get; set; } = true;
    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;
    public ICollection<ProductAccessory> Accessories { get; set; } = new List<ProductAccessory>();
    public ICollection<RentalOrderDetail> RentalOrderDetails { get; set; } = new List<RentalOrderDetail>();
    public ICollection<Review> Reviews { get; set; } = new List<Review>();
}

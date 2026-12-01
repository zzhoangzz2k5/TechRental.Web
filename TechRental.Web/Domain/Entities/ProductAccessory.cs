namespace TechRental.Web.Domain.Entities;

public class ProductAccessory
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int Quantity { get; set; } = 1;
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
}

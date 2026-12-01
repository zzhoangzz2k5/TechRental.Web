namespace TechRental.Web.Domain.Entities;

public class OrderAccessoryChecklist
{
    public int Id { get; set; }
    public int RentalOrderDetailId { get; set; }
    public RentalOrderDetail RentalOrderDetail { get; set; } = null!;
    public string AccessoryName { get; set; } = string.Empty;
    public int ExpectedQuantity { get; set; }
    public int HandedOverQuantity { get; set; }
    public int ReturnedQuantity { get; set; }
    public decimal DamageFee { get; set; }
    public string? ReturnConditionNote { get; set; }
}

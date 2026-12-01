using System.ComponentModel.DataAnnotations;

namespace TechRental.Web.Modules.Operations;

public sealed class ProductAdminViewModel
{
    public int? Id { get; set; }
    [Required, StringLength(180)] public string Name { get; set; } = string.Empty;
    [Required, StringLength(120)] public string Model { get; set; } = string.Empty;
    [Required] public string Description { get; set; } = string.Empty;
    [Required] public string Specifications { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }
    public IFormFile? ImageFile { get; set; }
    [Range(1000, 100000000, ErrorMessage = "Giá thuê mỗi ngày tối thiểu 1.000đ.")] public decimal RentalPricePerDay { get; set; }
    [Range(0, 1000000000)] public decimal DepositAmount { get; set; }
    [Range(0, 10000)] public int TotalQuantity { get; set; }
    [Range(0, 10000)] public int MaintenanceQuantity { get; set; }
    [Range(1, int.MaxValue)] public int CategoryId { get; set; }
    public bool IsActive { get; set; } = true;
    public List<string> Accessories { get; set; } = [];
    public string AccessoriesText { get; set; } = string.Empty;
}

namespace TechRental.Web.Modules.Catalog;

public sealed class ProductDetailViewModel
{
    public ProductCardViewModel Product { get; init; } = new();
    public string Description { get; init; } = string.Empty;
    public string Specifications { get; init; } = string.Empty;
    public int AvailableNow { get; init; }
    public bool CanReview { get; set; }
    public bool HasReviewed { get; set; }
    public IReadOnlyList<AccessoryViewModel> Accessories { get; init; } = [];
    public IReadOnlyList<ReviewViewModel> Reviews { get; init; } = [];
}

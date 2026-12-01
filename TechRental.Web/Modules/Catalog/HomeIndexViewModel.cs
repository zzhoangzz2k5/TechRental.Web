namespace TechRental.Web.Modules.Catalog;

public sealed class HomeIndexViewModel
{
    public IReadOnlyList<CategoryCardViewModel> Categories { get; init; } = [];
    public IReadOnlyList<ProductCardViewModel> FeaturedProducts { get; init; } = [];
}

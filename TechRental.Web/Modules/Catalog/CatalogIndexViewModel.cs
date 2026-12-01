namespace TechRental.Web.Modules.Catalog;

public sealed class CatalogIndexViewModel
{
    public IReadOnlyList<CategoryCardViewModel> Categories { get; init; } = [];
    public IReadOnlyList<ProductCardViewModel> Products { get; init; } = [];
    public int TotalProductCount { get; init; }
    public int FilteredProductCount { get; init; }
    public int CurrentPage { get; init; } = 1;
    public int TotalPages { get; init; } = 1;
    public string? SearchText { get; init; }
    public int? SelectedCategoryId { get; init; }
    public string Sort { get; init; } = "name";
}

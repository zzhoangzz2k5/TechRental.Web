namespace TechRental.Web.Modules.Catalog;

public sealed class CategoryCardViewModel
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Icon { get; init; } = "bi-camera-reels";
    public int ProductCount { get; init; }
}

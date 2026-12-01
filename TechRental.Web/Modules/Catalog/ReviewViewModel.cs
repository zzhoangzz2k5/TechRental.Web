namespace TechRental.Web.Modules.Catalog;

public sealed class ReviewViewModel
{
    public string CustomerName { get; init; } = string.Empty;
    public int Rating { get; init; }
    public string? Comment { get; init; }
    public DateTime CreatedAtUtc { get; init; }
}

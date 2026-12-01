namespace TechRental.Web.Modules.Operations;

public sealed class PagedViewModel<T>
{
    public IReadOnlyList<T> Items { get; init; } = [];
    public int CurrentPage { get; init; }
    public int TotalPages { get; init; }
    public int TotalCount { get; init; }
}

using Microsoft.EntityFrameworkCore;
using TechRental.Web.Data;
using TechRental.Web.Domain.Entities;

namespace TechRental.Web.Modules.Catalog;

public sealed class ProductQueryService
{
    private readonly ApplicationDbContext _db;

    public ProductQueryService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<HomeIndexViewModel> GetHomeAsync(CancellationToken cancellationToken = default)
    {
        var categories = await GetCategoriesAsync(cancellationToken);
        var products = await BuildProductQuery()
            .OrderBy(product => product.Name)
            .Take(6)
            .ToListAsync(cancellationToken);

        return new HomeIndexViewModel
        {
            Categories = categories,
            FeaturedProducts = products.Select(MapProduct).ToList()
        };
    }

    public async Task<CatalogIndexViewModel> SearchAsync(string? searchText, int? categoryId, int page = 1, string? sort = null, CancellationToken cancellationToken = default)
    {
        const int pageSize = 12;
        var query = BuildProductQuery();
        var trimmedSearch = searchText?.Trim();

        if (!string.IsNullOrWhiteSpace(trimmedSearch))
        {
            query = query.Where(product => product.Name.Contains(trimmedSearch)
                || product.Model.Contains(trimmedSearch)
                || product.Category.Name.Contains(trimmedSearch)
                || product.Description.Contains(trimmedSearch)
                || product.Specifications.Contains(trimmedSearch));
        }

        if (categoryId.HasValue)
        {
            query = query.Where(product => product.CategoryId == categoryId.Value);
        }

        var normalizedSort = sort?.Trim().ToLowerInvariant() switch
        {
            "price_asc" or "price_desc" or "rating" => sort.Trim().ToLowerInvariant(),
            _ => "name"
        };
        var orderedQuery = normalizedSort switch
        {
            "price_asc" => query.OrderBy(product => product.RentalPricePerDay).ThenBy(product => product.Name),
            "price_desc" => query.OrderByDescending(product => product.RentalPricePerDay).ThenBy(product => product.Name),
            "rating" => query.OrderByDescending(product => product.Reviews.Select(review => (double?)review.Rating).Average() ?? 0.0).ThenBy(product => product.Name),
            _ => query.OrderBy(product => product.Name)
        };

        var filteredCount = await query.CountAsync(cancellationToken);
        var totalPages = Math.Max(1, (int)Math.Ceiling(filteredCount / (double)pageSize));
        page = Math.Clamp(page, 1, totalPages);
        var products = await orderedQuery.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return new CatalogIndexViewModel
        {
            Categories = await GetCategoriesAsync(cancellationToken),
            Products = products.Select(MapProduct).ToList(),
            TotalProductCount = await _db.Products.CountAsync(product => product.IsActive, cancellationToken),
            FilteredProductCount = filteredCount,
            CurrentPage = page,
            TotalPages = totalPages,
            SearchText = trimmedSearch,
            SelectedCategoryId = categoryId,
            Sort = normalizedSort
        };
    }

    public async Task<ProductDetailViewModel?> GetDetailsAsync(int productId, CancellationToken cancellationToken = default)
    {
        var product = await _db.Products
            .AsNoTracking()
            .Where(item => item.IsActive && item.Id == productId)
            .Include(item => item.Category)
            .Include(item => item.Accessories)
            .Include(item => item.Reviews)
                .ThenInclude(review => review.User)
            .SingleOrDefaultAsync(cancellationToken);

        if (product is null) return null;
        return new ProductDetailViewModel
        {
            Product = MapProduct(product),
            Description = product.Description,
            Specifications = product.Specifications,
            AvailableNow = Math.Max(0, product.TotalQuantity - product.MaintenanceQuantity),
            Accessories = product.Accessories.OrderBy(accessory => accessory.Name).Select(accessory => new AccessoryViewModel
            {
                Name = accessory.Name,
                Description = accessory.Description,
                Quantity = accessory.Quantity
            }).ToList(),
            Reviews = product.Reviews.OrderByDescending(review => review.CreatedAtUtc).Select(review => new ReviewViewModel
            {
                CustomerName = string.IsNullOrWhiteSpace(review.User.FullName) ? "Khách hàng" : review.User.FullName,
                Rating = review.Rating,
                Comment = review.Comment,
                CreatedAtUtc = review.CreatedAtUtc
            }).ToList()
        };
    }

    private IQueryable<Product> BuildProductQuery() => _db.Products
        .AsNoTracking()
        .Where(product => product.IsActive)
        .Include(product => product.Category)
        .Include(product => product.Reviews);

    private async Task<IReadOnlyList<CategoryCardViewModel>> GetCategoriesAsync(CancellationToken cancellationToken)
    {
        var categories = await _db.Categories
            .AsNoTracking()
            .Select(category => new { category.Id, category.Name, ProductCount = category.Products.Count(product => product.IsActive) })
            .OrderBy(category => category.Name)
            .ToListAsync(cancellationToken);

        return categories.Select(category => new CategoryCardViewModel
        {
            Id = category.Id,
            Name = category.Name,
            ProductCount = category.ProductCount,
            Icon = GetCategoryIcon(category.Name)
        }).ToList();
    }

    private static ProductCardViewModel MapProduct(Product product) => new()
    {
        Id = product.Id,
        Name = product.Name,
        Model = product.Model,
        CategoryName = product.Category?.Name ?? "Khác",
        ImageUrl = ProductImageResolver.Resolve(product),
        RentalPricePerDay = product.RentalPricePerDay,
        DepositAmount = product.DepositAmount,
        Rating = product.Reviews.Count == 0 ? 0 : product.Reviews.Average(review => review.Rating),
        ReviewCount = product.Reviews.Count
    };

    private static string GetCategoryIcon(string categoryName) => categoryName switch
    {
        "Máy ảnh" => "bi-camera",
        "Ống kính" => "bi-record-circle",
        "Flycam" => "bi-airplane",
        "Laptop" => "bi-laptop",
        "Gimbal" => "bi-camera-reels",
        "Máy chiếu" => "bi-projector",
        "Điện thoại" => "bi-phone",
        "Tai nghe" => "bi-headphones",
        "Máy tính bảng" => "bi-tablet",
        "Thiết bị âm thanh" => "bi-music-note-beamed",
        _ => "bi-grid"
    };

}

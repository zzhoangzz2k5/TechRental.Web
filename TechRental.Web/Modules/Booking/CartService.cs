using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TechRental.Web.Data;
using TechRental.Web.Domain;
using TechRental.Web.Modules.Catalog;

namespace TechRental.Web.Modules.Booking;

public sealed class CartService
{
    private const string SessionKey = "techrental.cart.v1";
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ApplicationDbContext _db;
    private readonly AvailabilityService _availabilityService;

    public CartService(IHttpContextAccessor httpContextAccessor, ApplicationDbContext db, AvailabilityService availabilityService)
    {
        _httpContextAccessor = httpContextAccessor;
        _db = db;
        _availabilityService = availabilityService;
    }

    public async Task AddAsync(int productId, int quantity, DateTime? startDate = null, DateTime? endDate = null, CancellationToken cancellationToken = default)
    {
        if (quantity is < 1 or > 10) throw new ArgumentOutOfRangeException(nameof(quantity), "Số lượng phải từ 1 đến 10.");
        if (startDate.HasValue != endDate.HasValue) throw new ArgumentOutOfRangeException(nameof(startDate), "Vui lòng chọn cả ngày nhận và ngày trả.");
        if (startDate.HasValue) ValidateDateRange(startDate.Value, endDate!.Value);
        var product = await _db.Products.AsNoTracking().SingleOrDefaultAsync(item => item.Id == productId && item.IsActive, cancellationToken);
        if (product is null) throw new KeyNotFoundException("Không tìm thấy thiết bị đang hoạt động.");

        var lines = ReadLines();
        var line = lines.SingleOrDefault(item => item.ProductId == productId);
        var resultingQuantity = (line?.Quantity ?? 0) + quantity;
        if (resultingQuantity > 10) throw new ArgumentOutOfRangeException(nameof(quantity), "Mỗi thiết bị chỉ có thể thêm tối đa 10 chiếc.");
        var range = startDate.HasValue ? (startDate.Value, endDate!.Value) : ReadDateRange();
        var available = range.HasValue
            ? (await _availabilityService.CheckAsync(productId, resultingQuantity, range.Value.Item1, range.Value.Item2, cancellationToken)).AvailableQuantity
            : Math.Max(0, product.TotalQuantity - product.MaintenanceQuantity);
        if (resultingQuantity > available) throw new ArgumentOutOfRangeException(nameof(quantity), $"Chỉ còn {available} thiết bị khả dụng trong khoảng ngày đã chọn.");
        if (line is null) lines.Add(new CartLine { ProductId = productId, Quantity = resultingQuantity });
        else line.Quantity = resultingQuantity;
        if (startDate.HasValue) SaveDateRange(startDate.Value, endDate!.Value);
        SaveLines(lines);
    }

    public async Task UpdateQuantityAsync(int productId, int quantity, CancellationToken cancellationToken = default)
    {
        if (quantity is < 1 or > 10) throw new ArgumentOutOfRangeException(nameof(quantity), "Số lượng phải từ 1 đến 10.");
        var lines = ReadLines();
        var line = lines.SingleOrDefault(item => item.ProductId == productId) ?? throw new KeyNotFoundException("Thiết bị không có trong giỏ.");
        var product = await _db.Products.AsNoTracking().SingleOrDefaultAsync(item => item.Id == productId && item.IsActive, cancellationToken)
            ?? throw new KeyNotFoundException("Thiết bị không còn hoạt động.");
        var range = ReadDateRange();
        var available = range.HasValue
            ? (await _availabilityService.CheckAsync(productId, quantity, range.Value.Item1, range.Value.Item2, cancellationToken)).AvailableQuantity
            : Math.Max(0, product.TotalQuantity - product.MaintenanceQuantity);
        if (quantity > available) throw new ArgumentOutOfRangeException(nameof(quantity), $"Chỉ còn {available} thiết bị khả dụng trong khoảng ngày đã chọn.");
        line.Quantity = quantity;
        SaveLines(lines);
    }

    public (DateTime StartDate, DateTime EndDate)? GetDateRange() => ReadDateRange();

    public void RememberDateRange(DateTime startDate, DateTime endDate)
    {
        if (startDate.Date >= VietnamClock.Today && endDate.Date >= startDate.Date && (endDate.Date - startDate.Date).Days <= 89)
            SaveDateRange(startDate, endDate);
    }

    public void Remove(int productId)
    {
        var lines = ReadLines();
        lines.RemoveAll(item => item.ProductId == productId);
        SaveLines(lines);
    }

    public void Clear() => SaveLines([]);

    public int GetItemCount() => ReadLines().Sum(item => item.Quantity);

    public IReadOnlyList<CartLine> GetLines() => ReadLines();

    public async Task<CartViewModel> GetCartAsync(CancellationToken cancellationToken = default)
    {
        var lines = ReadLines();
        if (lines.Count == 0) return new CartViewModel();

        var quantities = lines.ToDictionary(line => line.ProductId, line => line.Quantity);
        var products = await _db.Products.AsNoTracking()
            .Where(product => product.IsActive && quantities.Keys.Contains(product.Id))
            .Include(product => product.Category)
            .OrderBy(product => product.Name)
            .ToListAsync(cancellationToken);

        var activeIds = products.Select(product => product.Id).ToHashSet();
        if (activeIds.Count != lines.Count)
        {
            SaveLines(lines.Where(line => activeIds.Contains(line.ProductId)).ToList());
        }

        var range = ReadDateRange();
        var cartItems = new List<CartLineViewModel>();
        foreach (var product in products)
        {
            var available = range.HasValue
                ? (await _availabilityService.CheckAsync(product.Id, 1, range.Value.StartDate, range.Value.EndDate, cancellationToken)).AvailableQuantity
                : Math.Max(0, product.TotalQuantity - product.MaintenanceQuantity);
            cartItems.Add(new CartLineViewModel
            {
                ProductId = product.Id,
                Name = product.Name,
                Model = product.Model,
                CategoryName = product.Category.Name,
                ImageUrl = ProductImageResolver.Resolve(product),
                RentalPricePerDay = product.RentalPricePerDay,
                DepositAmount = product.DepositAmount,
                Quantity = quantities[product.Id],
                AvailableQuantity = available
            });
        }

        return new CartViewModel
        {
            StartDate = range?.StartDate,
            EndDate = range?.EndDate,
            Items = cartItems
        };
    }

    private List<CartLine> ReadLines()
    {
        var context = _httpContextAccessor.HttpContext ?? throw new InvalidOperationException("No active HTTP request.");
        var json = context.Session.GetString(SessionKey);
        if (string.IsNullOrWhiteSpace(json)) return [];
        try
        {
            return JsonSerializer.Deserialize<List<CartLine>>(json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private void SaveLines(List<CartLine> lines)
    {
        var context = _httpContextAccessor.HttpContext ?? throw new InvalidOperationException("No active HTTP request.");
        context.Session.SetString(SessionKey, JsonSerializer.Serialize(lines));
    }

    private (DateTime StartDate, DateTime EndDate)? ReadDateRange()
    {
        var context = _httpContextAccessor.HttpContext;
        var start = context?.Session.GetString("techrental.cart.start");
        var end = context?.Session.GetString("techrental.cart.end");
        return DateTime.TryParse(start, out var startDate) && DateTime.TryParse(end, out var endDate)
            ? (startDate.Date, endDate.Date) : null;
    }

    private void SaveDateRange(DateTime startDate, DateTime endDate)
    {
        var session = (_httpContextAccessor.HttpContext ?? throw new InvalidOperationException("No active HTTP request.")).Session;
        session.SetString("techrental.cart.start", startDate.Date.ToString("yyyy-MM-dd"));
        session.SetString("techrental.cart.end", endDate.Date.ToString("yyyy-MM-dd"));
    }

    private static void ValidateDateRange(DateTime startDate, DateTime endDate)
    {
        if (startDate.Date < VietnamClock.Today)
            throw new ArgumentOutOfRangeException(nameof(startDate), "Ngày nhận không thể nằm trong quá khứ.");
        if (endDate.Date < startDate.Date)
            throw new ArgumentOutOfRangeException(nameof(endDate), "Ngày trả phải cùng hoặc sau ngày nhận.");
        if ((endDate.Date - startDate.Date).Days > 89)
            throw new ArgumentOutOfRangeException(nameof(endDate), "Một lượt thuê không thể dài hơn 90 ngày.");
    }
}

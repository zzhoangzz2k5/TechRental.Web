using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TechRental.Web.Data;
using TechRental.Web.Domain;
using TechRental.Web.Domain.Entities;
using TechRental.Web.Modules.Catalog;

namespace TechRental.Web.Modules.Booking;

public sealed class CartService
{
    private const string SessionKey = "techrental.cart.v1";
    private const string SessionStartKey = "techrental.cart.start";
    private const string SessionEndKey = "techrental.cart.end";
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
        var product = await _db.Products.AsNoTracking().SingleOrDefaultAsync(item => item.Id == productId && item.IsActive, cancellationToken)
            ?? throw new KeyNotFoundException("Không tìm thấy thiết bị đang hoạt động.");

        var userId = GetAuthenticatedCustomerId();
        if (userId is not null)
        {
            var items = await _db.CartItems.Where(item => item.UserId == userId).ToListAsync(cancellationToken);
            var existing = items.SingleOrDefault(item => item.ProductId == productId);
            var resultingQuantity = (existing?.Quantity ?? 0) + quantity;
            if (resultingQuantity > 10) throw new ArgumentOutOfRangeException(nameof(quantity), "Mỗi thiết bị chỉ có thể thêm tối đa 10 chiếc.");

            var range = startDate.HasValue
                ? (startDate.Value.Date, endDate!.Value.Date)
                : ExtractValidRange(items);
            var available = range.HasValue
                ? (await _availabilityService.CheckAsync(productId, resultingQuantity, range.Value.Item1, range.Value.Item2, cancellationToken)).AvailableQuantity
                : Math.Max(0, product.TotalQuantity - product.MaintenanceQuantity);
            if (resultingQuantity > available) throw new ArgumentOutOfRangeException(nameof(quantity), $"Chỉ còn {available} thiết bị khả dụng trong khoảng ngày đã chọn.");

            if (existing is null)
            {
                existing = new CartItem
                {
                    UserId = userId,
                    ProductId = productId,
                    Quantity = resultingQuantity,
                    StartDate = range?.Item1,
                    EndDate = range?.Item2,
                    UpdatedAtUtc = DateTime.UtcNow
                };
                _db.CartItems.Add(existing);
                items.Add(existing);
            }
            else
            {
                existing.Quantity = resultingQuantity;
                existing.UpdatedAtUtc = DateTime.UtcNow;
            }

            if (startDate.HasValue)
            {
                var start = startDate.Value.Date;
                var end = endDate!.Value.Date;
                foreach (var item in items)
                {
                    item.StartDate = start;
                    item.EndDate = end;
                    item.UpdatedAtUtc = DateTime.UtcNow;
                }
            }
            await _db.SaveChangesAsync(cancellationToken);
            return;
        }

        var lines = ReadLines();
        var line = lines.SingleOrDefault(item => item.ProductId == productId);
        var sessionQty = (line?.Quantity ?? 0) + quantity;
        if (sessionQty > 10) throw new ArgumentOutOfRangeException(nameof(quantity), "Mỗi thiết bị chỉ có thể thêm tối đa 10 chiếc.");
        var sessionRange = startDate.HasValue ? (startDate.Value.Date, endDate!.Value.Date) : ReadDateRange();
        var sessionAvailable = sessionRange.HasValue
            ? (await _availabilityService.CheckAsync(productId, sessionQty, sessionRange.Value.Item1, sessionRange.Value.Item2, cancellationToken)).AvailableQuantity
            : Math.Max(0, product.TotalQuantity - product.MaintenanceQuantity);
        if (sessionQty > sessionAvailable) throw new ArgumentOutOfRangeException(nameof(quantity), $"Chỉ còn {sessionAvailable} thiết bị khả dụng trong khoảng ngày đã chọn.");
        if (line is null) lines.Add(new CartLine { ProductId = productId, Quantity = sessionQty });
        else line.Quantity = sessionQty;
        if (startDate.HasValue) SaveDateRange(startDate.Value, endDate!.Value);
        SaveLines(lines);
    }

    public async Task<(int RestoredCount, IReadOnlyList<string> Warnings)> RestoreFromOrderAsync(
        IReadOnlyCollection<(int ProductId, string ProductName, int Quantity)> orderItems,
        DateTime startDate,
        DateTime endDate,
        CancellationToken cancellationToken = default)
    {
        var userId = GetAuthenticatedCustomerId();
        if (userId is null) return (0, []);

        var start = startDate.Date;
        var end = endDate.Date;
        var hasValidRange = start >= VietnamClock.Today && end >= start && (end - start).Days <= 89;
        (DateTime StartDate, DateTime EndDate)? range = hasValidRange ? (start, end) : null;

        var items = await _db.CartItems.Where(item => item.UserId == userId).ToListAsync(cancellationToken);
        var warnings = new List<string>();
        var restoredCount = 0;

        foreach (var (productId, productName, requestedQty) in orderItems)
        {
            var product = await _db.Products.AsNoTracking()
                .SingleOrDefaultAsync(item => item.Id == productId && item.IsActive, cancellationToken);
            if (product is null)
            {
                warnings.Add($"{productName}: thiết bị không còn hoạt động.");
                continue;
            }

            var available = range.HasValue
                ? (await _availabilityService.CheckAsync(productId, 1, range.Value.StartDate, range.Value.EndDate, cancellationToken)).AvailableQuantity
                : Math.Max(0, product.TotalQuantity - product.MaintenanceQuantity);

            var maxAllowed = Math.Min(10, available);
            if (maxAllowed <= 0)
            {
                warnings.Add($"{product.Name}: hiện không còn lịch khả dụng trong khoảng ngày đã chọn (có thể do đơn chờ khác đang giữ lịch).");
                continue;
            }

            var existing = items.SingleOrDefault(item => item.ProductId == productId);
            var desired = (existing?.Quantity ?? 0) + requestedQty;
            var targetQuantity = Math.Min(maxAllowed, Math.Max(1, desired));

            if (existing is null)
            {
                existing = new CartItem
                {
                    UserId = userId,
                    ProductId = productId,
                    Quantity = targetQuantity,
                    StartDate = range?.StartDate,
                    EndDate = range?.EndDate,
                    UpdatedAtUtc = DateTime.UtcNow
                };
                _db.CartItems.Add(existing);
                items.Add(existing);
            }
            else
            {
                existing.Quantity = targetQuantity;
                existing.UpdatedAtUtc = DateTime.UtcNow;
            }

            restoredCount++;
            if (targetQuantity < desired)
            {
                warnings.Add($"{product.Name}: đã đưa {targetQuantity} chiếc vào giỏ (giới hạn khả dụng hiện tại là {available} chiếc).");
            }
        }

        if (range.HasValue && items.Count > 0)
        {
            foreach (var item in items)
            {
                item.StartDate = range.Value.StartDate;
                item.EndDate = range.Value.EndDate;
                item.UpdatedAtUtc = DateTime.UtcNow;
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
        return (restoredCount, warnings);
    }

    public async Task UpdateQuantityAsync(int productId, int quantity, CancellationToken cancellationToken = default)
    {
        if (quantity is < 1 or > 10) throw new ArgumentOutOfRangeException(nameof(quantity), "Số lượng phải từ 1 đến 10.");
        var product = await _db.Products.AsNoTracking().SingleOrDefaultAsync(item => item.Id == productId && item.IsActive, cancellationToken)
            ?? throw new KeyNotFoundException("Thiết bị không còn hoạt động.");

        var userId = GetAuthenticatedCustomerId();
        if (userId is not null)
        {
            var items = await _db.CartItems.Where(item => item.UserId == userId).ToListAsync(cancellationToken);
            var existing = items.SingleOrDefault(item => item.ProductId == productId) ?? throw new KeyNotFoundException("Thiết bị không có trong giỏ.");
            var range = ExtractValidRange(items);
            var available = range.HasValue
                ? (await _availabilityService.CheckAsync(productId, quantity, range.Value.StartDate, range.Value.EndDate, cancellationToken)).AvailableQuantity
                : Math.Max(0, product.TotalQuantity - product.MaintenanceQuantity);
            if (quantity > available) throw new ArgumentOutOfRangeException(nameof(quantity), $"Chỉ còn {available} thiết bị khả dụng trong khoảng ngày đã chọn.");
            existing.Quantity = quantity;
            existing.UpdatedAtUtc = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
            return;
        }

        var lines = ReadLines();
        var line = lines.SingleOrDefault(item => item.ProductId == productId) ?? throw new KeyNotFoundException("Thiết bị không có trong giỏ.");
        var sessionRange = ReadDateRange();
        var sessionAvailable = sessionRange.HasValue
            ? (await _availabilityService.CheckAsync(productId, quantity, sessionRange.Value.StartDate, sessionRange.Value.EndDate, cancellationToken)).AvailableQuantity
            : Math.Max(0, product.TotalQuantity - product.MaintenanceQuantity);
        if (quantity > sessionAvailable) throw new ArgumentOutOfRangeException(nameof(quantity), $"Chỉ còn {sessionAvailable} thiết bị khả dụng trong khoảng ngày đã chọn.");
        line.Quantity = quantity;
        SaveLines(lines);
    }

    public async Task<(DateTime StartDate, DateTime EndDate)?> GetDateRangeAsync(CancellationToken cancellationToken = default)
    {
        var userId = GetAuthenticatedCustomerId();
        if (userId is not null)
        {
            var items = await _db.CartItems.AsNoTracking()
                .Where(item => item.UserId == userId && item.StartDate != null && item.EndDate != null)
                .Select(item => new { item.StartDate, item.EndDate })
                .ToListAsync(cancellationToken);
            foreach (var item in items)
            {
                if (item.StartDate.HasValue && item.EndDate.HasValue && IsValidRange(item.StartDate.Value, item.EndDate.Value))
                    return (item.StartDate.Value.Date, item.EndDate.Value.Date);
            }
            return null;
        }
        return ReadDateRange();
    }

    public async Task RememberDateRangeAsync(DateTime startDate, DateTime endDate, CancellationToken cancellationToken = default)
    {
        if (!IsValidRange(startDate, endDate)) return;
        var start = startDate.Date;
        var end = endDate.Date;
        var userId = GetAuthenticatedCustomerId();
        if (userId is not null)
        {
            var items = await _db.CartItems.Where(item => item.UserId == userId).ToListAsync(cancellationToken);
            if (items.Count == 0) return;
            foreach (var item in items)
            {
                item.StartDate = start;
                item.EndDate = end;
                item.UpdatedAtUtc = DateTime.UtcNow;
            }
            await _db.SaveChangesAsync(cancellationToken);
            return;
        }
        SaveDateRange(start, end);
    }

    public async Task RemoveAsync(int productId, CancellationToken cancellationToken = default)
    {
        var userId = GetAuthenticatedCustomerId();
        if (userId is not null)
        {
            var existing = await _db.CartItems.SingleOrDefaultAsync(item => item.UserId == userId && item.ProductId == productId, cancellationToken);
            if (existing is not null)
            {
                _db.CartItems.Remove(existing);
                await _db.SaveChangesAsync(cancellationToken);
            }
            return;
        }

        var lines = ReadLines();
        lines.RemoveAll(item => item.ProductId == productId);
        SaveLines(lines);
    }

    public async Task ClearAsync(CancellationToken cancellationToken = default)
    {
        var userId = GetAuthenticatedCustomerId();
        if (userId is not null)
        {
            var items = await _db.CartItems.Where(item => item.UserId == userId).ToListAsync(cancellationToken);
            if (items.Count > 0)
            {
                _db.CartItems.RemoveRange(items);
                await _db.SaveChangesAsync(cancellationToken);
            }
        }
        SaveLines([]);
        ClearDateRangeSession();
    }

    public async Task<int> GetItemCountAsync(CancellationToken cancellationToken = default)
    {
        var userId = GetAuthenticatedCustomerId();
        if (userId is not null)
        {
            return await _db.CartItems.AsNoTracking()
                .Where(item => item.UserId == userId && item.Product.IsActive)
                .SumAsync(item => (int?)item.Quantity, cancellationToken) ?? 0;
        }
        return ReadLines().Sum(item => item.Quantity);
    }

    public async Task<IReadOnlyList<CartLine>> GetLinesAsync(CancellationToken cancellationToken = default)
    {
        var userId = GetAuthenticatedCustomerId();
        if (userId is not null)
        {
            return await _db.CartItems.AsNoTracking()
                .Where(item => item.UserId == userId && item.Product.IsActive)
                .Select(item => new CartLine { ProductId = item.ProductId, Quantity = item.Quantity })
                .ToListAsync(cancellationToken);
        }
        return ReadLines();
    }

    public async Task MergeSessionCartIntoUserAsync(string userId, CancellationToken cancellationToken = default)
    {
        var sessionLines = ReadLines();
        var sessionRange = ReadDateRange();
        if (sessionLines.Count == 0 && !sessionRange.HasValue) return;

        var existingItems = await _db.CartItems.Where(item => item.UserId == userId).ToListAsync(cancellationToken);
        var activeProductIds = sessionLines.Count == 0
            ? []
            : await _db.Products.AsNoTracking()
                .Where(product => product.IsActive && sessionLines.Select(line => line.ProductId).Contains(product.Id))
                .Select(product => product.Id)
                .ToHashSetAsync(cancellationToken);

        var effectiveRange = sessionRange ?? ExtractValidRange(existingItems);
        foreach (var line in sessionLines)
        {
            if (!activeProductIds.Contains(line.ProductId)) continue;
            var existing = existingItems.SingleOrDefault(item => item.ProductId == line.ProductId);
            if (existing is null)
            {
                existing = new CartItem
                {
                    UserId = userId,
                    ProductId = line.ProductId,
                    Quantity = Math.Clamp(line.Quantity, 1, 10),
                    StartDate = effectiveRange?.StartDate,
                    EndDate = effectiveRange?.EndDate,
                    UpdatedAtUtc = DateTime.UtcNow
                };
                _db.CartItems.Add(existing);
                existingItems.Add(existing);
            }
            else
            {
                existing.Quantity = Math.Clamp(existing.Quantity + line.Quantity, 1, 10);
                existing.UpdatedAtUtc = DateTime.UtcNow;
            }
        }

        if (effectiveRange.HasValue)
        {
            foreach (var item in existingItems)
            {
                item.StartDate = effectiveRange.Value.StartDate;
                item.EndDate = effectiveRange.Value.EndDate;
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
        SaveLines([]);
        ClearDateRangeSession();
    }

    public async Task<CartViewModel> GetCartAsync(CancellationToken cancellationToken = default)
    {
        var userId = GetAuthenticatedCustomerId();
        if (userId is not null)
        {
            var dbItems = await _db.CartItems
                .Include(item => item.Product).ThenInclude(product => product.Category)
                .Where(item => item.UserId == userId)
                .OrderBy(item => item.Product.Name)
                .ToListAsync(cancellationToken);

            var inactiveItems = dbItems.Where(item => !item.Product.IsActive).ToList();
            if (inactiveItems.Count > 0)
            {
                _db.CartItems.RemoveRange(inactiveItems);
                await _db.SaveChangesAsync(cancellationToken);
                dbItems = dbItems.Where(item => item.Product.IsActive).ToList();
            }

            if (dbItems.Count == 0) return new CartViewModel();
            var dbRange = ExtractValidRange(dbItems);
            var dbCartItems = new List<CartLineViewModel>(dbItems.Count);
            foreach (var item in dbItems)
            {
                var available = dbRange.HasValue
                    ? (await _availabilityService.CheckAsync(item.ProductId, 1, dbRange.Value.StartDate, dbRange.Value.EndDate, cancellationToken)).AvailableQuantity
                    : Math.Max(0, item.Product.TotalQuantity - item.Product.MaintenanceQuantity);
                dbCartItems.Add(new CartLineViewModel
                {
                    ProductId = item.ProductId,
                    Name = item.Product.Name,
                    Model = item.Product.Model,
                    CategoryName = item.Product.Category.Name,
                    ImageUrl = ProductImageResolver.Resolve(item.Product),
                    RentalPricePerDay = item.Product.RentalPricePerDay,
                    DepositAmount = item.Product.DepositAmount,
                    Quantity = item.Quantity,
                    AvailableQuantity = available
                });
            }

            return new CartViewModel
            {
                StartDate = dbRange?.StartDate,
                EndDate = dbRange?.EndDate,
                Items = dbCartItems
            };
        }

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

    private string? GetAuthenticatedCustomerId()
    {
        var user = _httpContextAccessor.HttpContext?.User;
        if (user?.Identity?.IsAuthenticated != true || !user.IsInRole("Customer")) return null;
        return user.FindFirstValue(ClaimTypes.NameIdentifier);
    }

    private static (DateTime StartDate, DateTime EndDate)? ExtractValidRange(IEnumerable<CartItem> items)
    {
        foreach (var item in items)
        {
            if (item.StartDate.HasValue && item.EndDate.HasValue && IsValidRange(item.StartDate.Value, item.EndDate.Value))
                return (item.StartDate.Value.Date, item.EndDate.Value.Date);
        }
        return null;
    }

    private static bool IsValidRange(DateTime startDate, DateTime endDate) =>
        startDate.Date >= VietnamClock.Today && endDate.Date >= startDate.Date && (endDate.Date - startDate.Date).Days <= 89;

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
        var start = context?.Session.GetString(SessionStartKey);
        var end = context?.Session.GetString(SessionEndKey);
        return DateTime.TryParse(start, out var startDate) && DateTime.TryParse(end, out var endDate) && IsValidRange(startDate, endDate)
            ? (startDate.Date, endDate.Date) : null;
    }

    private void SaveDateRange(DateTime startDate, DateTime endDate)
    {
        var session = (_httpContextAccessor.HttpContext ?? throw new InvalidOperationException("No active HTTP request.")).Session;
        session.SetString(SessionStartKey, startDate.Date.ToString("yyyy-MM-dd"));
        session.SetString(SessionEndKey, endDate.Date.ToString("yyyy-MM-dd"));
    }

    private void ClearDateRangeSession()
    {
        var session = _httpContextAccessor.HttpContext?.Session;
        session?.Remove(SessionStartKey);
        session?.Remove(SessionEndKey);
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

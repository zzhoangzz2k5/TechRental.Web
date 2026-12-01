using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using TechRental.Web.Data;
using TechRental.Web.Domain;
using TechRental.Web.Domain.Entities;
using TechRental.Web.Domain.Enums;
using TechRental.Web.Modules.Catalog;

namespace TechRental.Web.Modules.Operations;

[Authorize(Roles = "Admin"), Route("quan-tri/san-pham")]
public sealed class ProductAdminController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly IWebHostEnvironment _environment;
    public ProductAdminController(ApplicationDbContext db, IWebHostEnvironment environment) { _db = db; _environment = environment; }

    [HttpGet("")]
    public async Task<IActionResult> Index(int page = 1, CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        const int pageSize = 20;
        var query = _db.Products.AsNoTracking().Include(product => product.Category).OrderBy(product => product.Name);
        var count = await query.CountAsync(cancellationToken);
        var products = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return View(new PagedViewModel<Product> { Items = products, CurrentPage = page, TotalCount = count, TotalPages = Math.Max(1, (int)Math.Ceiling(count / (double)pageSize)) });
    }

    [HttpGet("danh-muc")]
    public async Task<IActionResult> Categories(CancellationToken cancellationToken) => View(await _db.Categories.AsNoTracking().Include(category => category.Products).OrderBy(category => category.Name).ToListAsync(cancellationToken));

    [HttpPost("danh-muc/tao"), ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateCategory(string name, string? description, CancellationToken cancellationToken)
    {
        var normalized = name?.Trim();
        if (string.IsNullOrWhiteSpace(normalized) || normalized.Length > 100)
            TempData["Error"] = "Tên danh mục là bắt buộc và tối đa 100 ký tự.";
        else if (await _db.Categories.AnyAsync(category => category.Name == normalized, cancellationToken))
            TempData["Error"] = "Danh mục này đã tồn tại.";
        else
        {
            try
            {
                _db.Categories.Add(new Category { Name = normalized, Description = description?.Trim() });
                await _db.SaveChangesAsync(cancellationToken);
                TempData["Success"] = "Đã thêm danh mục thiết bị.";
            }
            catch (DbUpdateException)
            {
                TempData["Error"] = "Danh mục này đã tồn tại.";
            }
        }
        return RedirectToAction(nameof(Categories));
    }

    [HttpPost("danh-muc/{id:int}/sua"), ValidateAntiForgeryToken]
    public async Task<IActionResult> EditCategory(int id, string name, string? description, CancellationToken cancellationToken)
    {
        var category = await _db.Categories.FindAsync([id], cancellationToken);
        if (category is null) return NotFound();
        var normalized = name?.Trim();
        if (string.IsNullOrWhiteSpace(normalized) || normalized.Length > 100)
            TempData["Error"] = "Tên danh mục là bắt buộc và tối đa 100 ký tự.";
        else if (await _db.Categories.AnyAsync(item => item.Id != id && item.Name == normalized, cancellationToken))
            TempData["Error"] = "Tên danh mục này đã được sử dụng.";
        else
        {
            try
            {
                category.Name = normalized;
                category.Description = description?.Trim();
                await _db.SaveChangesAsync(cancellationToken);
                TempData["Success"] = "Đã cập nhật danh mục. Sản phẩm liên kết được giữ nguyên.";
            }
            catch (DbUpdateException)
            {
                TempData["Error"] = "Không thể cập nhật danh mục do trùng tên.";
            }
        }
        return RedirectToAction(nameof(Categories));
    }

    [HttpPost("danh-muc/{id:int}/xoa"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteCategory(int id, CancellationToken cancellationToken)
    {
        var category = await _db.Categories.Include(item => item.Products).SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (category is null) return NotFound();
        if (category.Products.Count != 0) TempData["Error"] = "Không thể xóa danh mục đang có sản phẩm. Hãy chuyển sản phẩm sang danh mục khác trước.";
        else
        {
            try
            {
                _db.Categories.Remove(category);
                await _db.SaveChangesAsync(cancellationToken);
                TempData["Success"] = "Đã xóa danh mục trống.";
            }
            catch (DbUpdateException)
            {
                TempData["Error"] = "Không thể xóa danh mục đang được sử dụng.";
            }
        }
        return RedirectToAction(nameof(Categories));
    }

    [HttpGet("tao-moi")]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        await LoadCategoriesAsync(cancellationToken);
        return View("Edit", new ProductAdminViewModel());
    }

    [HttpPost("tao-moi"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ProductAdminViewModel input, CancellationToken cancellationToken)
    {
        if (input.MaintenanceQuantity > input.TotalQuantity) ModelState.AddModelError(nameof(input.MaintenanceQuantity), "Số lượng bảo trì không vượt tổng số thiết bị.");
        var accessories = ParseAccessories(input.AccessoriesText);
        if (accessories.Error is not null) ModelState.AddModelError(nameof(input.AccessoriesText), accessories.Error);
        var category = await _db.Categories.SingleOrDefaultAsync(item => item.Id == input.CategoryId, cancellationToken);
        ValidateImageInput(input);
        if (category is null) ModelState.AddModelError(nameof(input.CategoryId), "Vui lòng chọn danh mục thiết bị hợp lệ.");
        if (!ModelState.IsValid) { await LoadCategoriesAsync(cancellationToken); return View("Edit", input); }
        var product = new Product();
        Apply(product, input);
        if (input.ImageFile is { Length: > 0 }) product.ImageUrl = await SaveImageAsync(input.ImageFile, cancellationToken);
        product.Accessories = accessories.Items;
        _db.Products.Add(product);
        await _db.SaveChangesAsync(cancellationToken);
        TempData["Success"] = "Đã tạo thiết bị.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("{id:int}/sua")]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var product = await _db.Products.Include(x => x.Category).Include(x => x.Accessories).SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (product is null) return NotFound();
        await LoadCategoriesAsync(cancellationToken, product.CategoryId);
        return View(new ProductAdminViewModel { Id = id, Name = product.Name, Model = product.Model, Description = product.Description, Specifications = product.Specifications, ImageUrl = product.ImageUrl, RentalPricePerDay = product.RentalPricePerDay, DepositAmount = product.DepositAmount, TotalQuantity = product.TotalQuantity, MaintenanceQuantity = product.MaintenanceQuantity, CategoryId = product.CategoryId, IsActive = product.IsActive, Accessories = product.Accessories.Select(a => a.Name).ToList(), AccessoriesText = string.Join(Environment.NewLine, product.Accessories.Select(a => $"{a.Name} | {a.Quantity}")) });
    }

    [HttpPost("{id:int}/sua"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, ProductAdminViewModel input, CancellationToken cancellationToken)
    {
        if (id != input.Id) return BadRequest();
        if (input.MaintenanceQuantity > input.TotalQuantity) ModelState.AddModelError(nameof(input.MaintenanceQuantity), "Số lượng bảo trì không vượt tổng số thiết bị.");
        var product = await _db.Products.Include(x => x.Accessories).SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (product is null) return NotFound();
        var peakReserved = await GetPeakReservedAsync(id, cancellationToken);
        if (input.TotalQuantity - input.MaintenanceQuantity < peakReserved)
            ModelState.AddModelError(nameof(input.TotalQuantity), $"Hiện có {peakReserved} thiết bị đang được đặt hoặc đang thuê; số lượng sẵn sàng không thể nhỏ hơn {peakReserved}.");
        var category = await _db.Categories.SingleOrDefaultAsync(item => item.Id == input.CategoryId, cancellationToken);
        var accessories = ParseAccessories(input.AccessoriesText);
        if (accessories.Error is not null) ModelState.AddModelError(nameof(input.AccessoriesText), accessories.Error);
        ValidateImageInput(input);
        if (category is null) ModelState.AddModelError(nameof(input.CategoryId), "Vui lòng chọn danh mục hợp lệ.");
        if (!ModelState.IsValid) { await LoadCategoriesAsync(cancellationToken, input.CategoryId); return View(input); }
        var previousImage = product.ImageUrl;
        Apply(product, input);
        if (input.ImageFile is { Length: > 0 }) product.ImageUrl = await SaveImageAsync(input.ImageFile, cancellationToken);
        _db.ProductAccessories.RemoveRange(product.Accessories);
        product.Accessories = accessories.Items;
        await _db.SaveChangesAsync(cancellationToken);
        if (input.ImageFile is { Length: > 0 }) DeleteUploadedImage(previousImage);
        TempData["Success"] = "Đã cập nhật thiết bị và số lượng bảo trì.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("{id:int}/trang-thai"), ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleActive(int id, CancellationToken cancellationToken)
    {
        var product = await _db.Products.FindAsync([id], cancellationToken);
        if (product is null) return NotFound();
        product.IsActive = !product.IsActive;
        await _db.SaveChangesAsync(cancellationToken);
        return RedirectToAction(nameof(Index));
    }

    private async Task LoadCategoriesAsync(CancellationToken cancellationToken, int? includeCategoryId = null)
    {
        ViewBag.Categories = new SelectList(await _db.Categories.AsNoTracking().OrderBy(item => item.Name).ToListAsync(cancellationToken), "Id", "Name", includeCategoryId);
    }

    private static (List<ProductAccessory> Items, string? Error) ParseAccessories(string? text)
    {
        var items = new List<ProductAccessory>();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var rawLine in (text ?? string.Empty).Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var separator = rawLine.LastIndexOf('|');
            var name = (separator < 0 ? rawLine : rawLine[..separator]).Trim();
            var quantity = 1;
            if (separator >= 0 && (!int.TryParse(rawLine[(separator + 1)..].Trim(), out quantity) || quantity < 1 || quantity > 10000))
                return (items, $"Số lượng phụ kiện không hợp lệ trong dòng: {rawLine}");
            if (string.IsNullOrWhiteSpace(name)) return (items, "Tên phụ kiện không được để trống.");
            if (name.Length > 150) return (items, $"Tên phụ kiện '{name[..30]}...' vượt quá 150 ký tự.");
            if (!names.Add(name)) return (items, $"Phụ kiện '{name}' bị lặp. Hãy gộp số lượng trên một dòng.");
            items.Add(new ProductAccessory { Name = name, Quantity = quantity });
        }
        return (items, null);
    }

    private async Task<int> GetPeakReservedAsync(int productId, CancellationToken cancellationToken)
    {
        var today = VietnamClock.Today;
        OrderStatus[] blockingStatuses = [OrderStatus.Pending, OrderStatus.Confirmed, OrderStatus.Renting];
        var reservations = await _db.RentalOrderDetails.AsNoTracking()
            .Where(detail => detail.ProductId == productId
                && blockingStatuses.Contains(detail.RentalOrder.Status)
                && (detail.RentalOrder.EndDate >= today || detail.RentalOrder.Status == OrderStatus.Renting))
            .Select(detail => new
            {
                detail.RentalOrder.StartDate,
                detail.RentalOrder.EndDate,
                detail.RentalOrder.Status,
                detail.Quantity
            })
            .ToListAsync(cancellationToken);

        var peak = 0;
        var points = reservations
            .Select(r => (Start: r.StartDate.Date < today ? today : r.StartDate.Date,
                          End: r.Status == OrderStatus.Renting && r.EndDate.Date < today ? today : r.EndDate.Date,
                          r.Quantity))
            .ToList();
        foreach (var point in points)
        {
            var concurrent = points.Where(other => other.Start <= point.Start && other.End >= point.Start).Sum(other => other.Quantity);
            if (concurrent > peak) peak = concurrent;
        }
        return peak;
    }

    private void ValidateImageInput(ProductAdminViewModel input)
    {
        input.ImageUrl = input.ImageUrl?.Trim().Replace('\\', '/');
        if (input.ImageUrl?.StartsWith("wwwroot/", StringComparison.OrdinalIgnoreCase) == true)
            input.ImageUrl = "/" + input.ImageUrl["wwwroot/".Length..];

        if (input.ImageFile is { Length: > 5_242_880 }) ModelState.AddModelError(nameof(input.ImageFile), "Ảnh phải nhỏ hơn 5 MB.");
        if (input.ImageFile is { Length: > 0 } file)
        {
            var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (extension is not (".jpg" or ".jpeg" or ".png" or ".webp") || !IsSupportedImageSignature(file, extension))
                ModelState.AddModelError(nameof(input.ImageFile), "Chỉ nhận ảnh JPG, PNG hoặc WebP hợp lệ.");
        }
        if (!string.IsNullOrWhiteSpace(input.ImageUrl))
        {
            if (input.ImageUrl.StartsWith("//", StringComparison.Ordinal))
                ModelState.AddModelError(nameof(input.ImageUrl), "Đường dẫn ảnh không hợp lệ.");
            else if (input.ImageUrl.StartsWith('/'))
            {
                if (input.ImageUrl.Contains("..", StringComparison.Ordinal))
                    ModelState.AddModelError(nameof(input.ImageUrl), "Đường dẫn ảnh không hợp lệ.");
            }
            else if (Uri.TryCreate(input.ImageUrl, UriKind.Absolute, out var uri))
            {
                if (uri.Scheme is not ("http" or "https"))
                    ModelState.AddModelError(nameof(input.ImageUrl), "URL ảnh chỉ hỗ trợ HTTP/HTTPS.");
            }
            else if (input.ImageUrl.Contains("..", StringComparison.Ordinal))
                ModelState.AddModelError(nameof(input.ImageUrl), "Đường dẫn ảnh không hợp lệ.");
            else
                input.ImageUrl = "/" + input.ImageUrl;
        }
    }

    private static bool IsSupportedImageSignature(IFormFile file, string extension)
    {
        Span<byte> header = stackalloc byte[12];
        using var stream = file.OpenReadStream();
        var read = stream.Read(header);
        return extension switch
        {
            ".jpg" or ".jpeg" => read >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
            ".png" => read >= 8 && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47
                && header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A,
            ".webp" => read >= 12 && header[0] == 'R' && header[1] == 'I' && header[2] == 'F' && header[3] == 'F'
                && header[8] == 'W' && header[9] == 'E' && header[10] == 'B' && header[11] == 'P',
            _ => false
        };
    }

    private async Task<string> SaveImageAsync(IFormFile file, CancellationToken cancellationToken)
    {
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        var directory = Path.Combine(_environment.WebRootPath, "uploads");
        Directory.CreateDirectory(directory);
        var fileName = $"{Guid.NewGuid():N}{extension}";
        await using var stream = System.IO.File.Create(Path.Combine(directory, fileName));
        await file.CopyToAsync(stream, cancellationToken);
        return $"/uploads/{fileName}";
    }

    private void DeleteUploadedImage(string? imageUrl)
    {
        if (imageUrl is not { } path || !path.StartsWith("/uploads/", StringComparison.OrdinalIgnoreCase)) return;
        var filePath = Path.Combine(_environment.WebRootPath, "uploads", Path.GetFileName(path));
        if (System.IO.File.Exists(filePath)) System.IO.File.Delete(filePath);
    }
    private static void Apply(Product product, ProductAdminViewModel model)
    {
        product.Name = model.Name.Trim(); product.Model = model.Model.Trim(); product.Description = model.Description.Trim(); product.Specifications = model.Specifications.Trim(); product.ImageUrl = model.ImageUrl?.Trim();
        product.RentalPricePerDay = model.RentalPricePerDay; product.DepositAmount = model.DepositAmount; product.TotalQuantity = model.TotalQuantity; product.MaintenanceQuantity = model.MaintenanceQuantity; product.CategoryId = model.CategoryId; product.IsActive = model.IsActive;
    }
}

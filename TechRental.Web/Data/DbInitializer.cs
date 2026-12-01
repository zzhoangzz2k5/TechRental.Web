using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TechRental.Web.Domain.Entities;

namespace TechRental.Web.Data;

public class DbInitializer
{
    private static readonly string[] Roles = ["Admin", "Staff", "Customer"];
    private readonly ApplicationDbContext _db;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IConfiguration _configuration;

    public DbInitializer(ApplicationDbContext db, RoleManager<IdentityRole> roleManager, UserManager<ApplicationUser> userManager, IConfiguration configuration)
    {
        _db = db;
        _roleManager = roleManager;
        _userManager = userManager;
        _configuration = configuration;
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await _db.Database.MigrateAsync(cancellationToken);
        await SeedRolesAsync();
        await SeedBootstrapAdminAsync();
        await SeedCatalogAsync(cancellationToken);
        await NormalizeBrokenProductImagesAsync(cancellationToken);
        await SeedCouponsAsync(cancellationToken);
    }

    private async Task SeedBootstrapAdminAsync()
    {
        var email = _configuration["AdminBootstrap:Email"]?.Trim();
        var password = _configuration["AdminBootstrap:Password"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password)) return;

        var user = await _userManager.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, FullName = "Quản trị TechRental" };
            var result = await _userManager.CreateAsync(user, password);
            if (!result.Succeeded)
                throw new InvalidOperationException($"Không thể tạo tài khoản quản trị ban đầu: {string.Join("; ", result.Errors.Select(error => error.Description))}");
        }
        if (!await _userManager.IsInRoleAsync(user, "Admin"))
        {
            var roleResult = await _userManager.AddToRoleAsync(user, "Admin");
            if (!roleResult.Succeeded)
                throw new InvalidOperationException($"Không thể gán quyền Admin cho tài khoản bootstrap: {string.Join("; ", roleResult.Errors.Select(error => error.Description))}");
        }
    }

    private async Task SeedRolesAsync()
    {
        foreach (var roleName in Roles)
        {
            if (!await _roleManager.RoleExistsAsync(roleName))
            {
                var result = await _roleManager.CreateAsync(new IdentityRole(roleName));
                if (!result.Succeeded)
                {
                    var errors = string.Join("; ", result.Errors.Select(error => error.Description));
                    throw new InvalidOperationException($"Could not create role '{roleName}': {errors}");
                }
            }
        }
    }

    private async Task SeedCatalogAsync(CancellationToken cancellationToken)
    {
        var categoryDescriptions = new Dictionary<string, string>
        {
            ["Máy ảnh"] = "Máy ảnh mirrorless và DSLR", ["Ống kính"] = "Ống kính cho nhu cầu chụp ảnh và quay phim",
            ["Laptop"] = "Máy tính xách tay", ["Điện thoại"] = "Điện thoại thông minh",
            ["Tai nghe"] = "Tai nghe và thiết bị âm thanh cá nhân", ["Thiết bị khác"] = "Thiết bị chưa thuộc nhóm chính"
        };
        var existingCategories = await _db.Categories.ToDictionaryAsync(category => category.Name, cancellationToken);
        foreach (var (name, description) in categoryDescriptions)
        {
            if (!existingCategories.ContainsKey(name))
            {
                var category = new Category { Name = name, Description = description };
                _db.Categories.Add(category);
                existingCategories.Add(name, category);
            }
        }
        await _db.SaveChangesAsync(cancellationToken);
        var legacyCategoryNames = new[] { "Flycam", "Gimbal", "Máy chiếu", "Máy tính bảng", "Thiết bị âm thanh", "Khác", "Iphone" };
        var unusedLegacyCategories = await _db.Categories.Where(category => legacyCategoryNames.Contains(category.Name) && !category.Products.Any()).ToListAsync(cancellationToken);
        if (unusedLegacyCategories.Count > 0)
        {
            _db.Categories.RemoveRange(unusedLegacyCategories);
            await _db.SaveChangesAsync(cancellationToken);
        }
        if (await _db.Products.AnyAsync(cancellationToken)) return;

        var cameras = existingCategories["Máy ảnh"];
        var lenses = existingCategories["Ống kính"];
        var computers = existingCategories["Laptop"];
        var other = existingCategories["Thiết bị khác"];

        var products = new List<Product>
        {
            new()
            {
                Name = "Sony Alpha a7 III", Model = "ILCE-7M3", Category = cameras,
                Description = "Máy ảnh full-frame dành cho chụp ảnh và quay video chuyên nghiệp.",
                Specifications = "Full-frame 24.2MP; quay 4K; ngàm Sony E", ImageUrl = "/images/sony-alpha-a7-iii.jpg",
                RentalPricePerDay = 650000m, DepositAmount = 5000000m, TotalQuantity = 3,
                Accessories = [new() { Name = "Pin NP-FZ100", Quantity = 2 }, new() { Name = "Sạc pin", Quantity = 1 }, new() { Name = "Dây đeo", Quantity = 1 }]
            },
            new()
            {
                Name = "Canon EOS R6", Model = "EOS R6", Category = cameras,
                Description = "Máy ảnh mirrorless full-frame với khả năng lấy nét nhanh.",
                Specifications = "Full-frame 20.1MP; quay 4K; ngàm RF", ImageUrl = "/images/canon-eos-r6.jpg",
                RentalPricePerDay = 750000m, DepositAmount = 6000000m, TotalQuantity = 2,
                Accessories = [new() { Name = "Pin LP-E6NH", Quantity = 2 }, new() { Name = "Sạc pin", Quantity = 1 }]
            },
            new()
            {
                Name = "Sony FE 24-70mm f/2.8 GM", Model = "SEL2470GM", Category = lenses,
                Description = "Ống kính zoom tiêu chuẩn khẩu độ lớn.",
                Specifications = "24–70mm; khẩu độ f/2.8; ngàm Sony E", ImageUrl = "/images/sony-fe-24-70mm-gm.jpg",
                RentalPricePerDay = 450000m, DepositAmount = 3000000m, TotalQuantity = 2,
                Accessories = [new() { Name = "Nắp trước và sau", Quantity = 1 }, new() { Name = "Loa che nắng", Quantity = 1 }, new() { Name = "Túi đựng", Quantity = 1 }]
            },
            new()
            {
                Name = "DJI Air 3", Model = "AIR3", Category = other,
                Description = "Flycam camera kép, phù hợp quay du lịch và sự kiện.",
                Specifications = "Camera kép; quay 4K; thời lượng bay tối đa 46 phút", ImageUrl = "/images/dji-air-3.jpg",
                RentalPricePerDay = 900000m, DepositAmount = 8000000m, TotalQuantity = 2,
                Accessories = [new() { Name = "Pin thông minh", Quantity = 3 }, new() { Name = "Điều khiển", Quantity = 1 }, new() { Name = "Cánh dự phòng", Quantity = 4 }]
            },
            new()
            {
                Name = "MacBook Pro 14-inch", Model = "M3 Pro", Category = computers,
                Description = "Laptop hiệu năng cao cho dựng phim và công việc sáng tạo.",
                Specifications = "Apple M3 Pro; RAM 18GB; SSD 512GB", ImageUrl = "/images/macbook-pro-14-m3-pro.jpg",
                RentalPricePerDay = 850000m, DepositAmount = 10000000m, TotalQuantity = 2,
                Accessories = [new() { Name = "Bộ sạc USB-C", Quantity = 1 }, new() { Name = "Túi chống sốc", Quantity = 1 }]
            },
            new()
            {
                Name = "DJI RS 3", Model = "RS3", Category = other,
                Description = "Gimbal chống rung cho máy ảnh mirrorless và DSLR.",
                Specifications = "Tải trọng tối đa 3kg; màn hình OLED", ImageUrl = "/images/dji-rs-3.jpg",
                RentalPricePerDay = 500000m, DepositAmount = 4000000m, TotalQuantity = 2,
                Accessories = [new() { Name = "Chân máy mini", Quantity = 1 }, new() { Name = "Tấm tháo nhanh", Quantity = 1 }, new() { Name = "Cáp điều khiển", Quantity = 2 }]
            },
            new()
            {
                Name = "Epson EB-FH52", Model = "EB-FH52", Category = other,
                Description = "Máy chiếu Full HD cho phòng họp và sự kiện.",
                Specifications = "Full HD 1080p; độ sáng 4000 lumen", ImageUrl = "/images/epson-eb-fh52.jpg",
                RentalPricePerDay = 700000m, DepositAmount = 5000000m, TotalQuantity = 2,
                Accessories = [new() { Name = "Dây nguồn", Quantity = 1 }, new() { Name = "Điều khiển từ xa", Quantity = 1 }, new() { Name = "Cáp HDMI", Quantity = 1 }]
            }
        };

        _db.Products.AddRange(products);
        await _db.SaveChangesAsync(cancellationToken);
    }

    private async Task NormalizeBrokenProductImagesAsync(CancellationToken cancellationToken)
    {
        var products = await _db.Products.Where(product => product.ImageUrl != null).ToListAsync(cancellationToken);
        var changed = false;
        foreach (var product in products)
        {
            var current = product.ImageUrl?.Trim();
            if (string.IsNullOrWhiteSpace(current)) continue;
            if (TechRental.Web.Modules.Catalog.ProductImageResolver.LegacyBrokenPaths.TryGetValue(current, out var fixedPath))
            {
                product.ImageUrl = fixedPath;
                changed = true;
            }
            else if (current.StartsWith("/images/products/", StringComparison.OrdinalIgnoreCase))
            {
                product.ImageUrl = "/images/" + current["/images/products/".Length..];
                changed = true;
            }
        }
        if (changed) await _db.SaveChangesAsync(cancellationToken);
    }

    private async Task SeedCouponsAsync(CancellationToken cancellationToken)
    {
        if (await _db.Coupons.AnyAsync(cancellationToken))
        {
            return;
        }

        var now = DateTime.UtcNow;
        _db.Coupons.AddRange(
            new Coupon
            {
                Code = "TECH10", Description = "Giảm 10% tiền thuê", DiscountPercent = 10m,
                MaximumDiscountAmount = 1000000m, MinimumOrderAmount = 500000m,
                StartsAtUtc = now.AddDays(-1), EndsAtUtc = now.AddYears(1), IsActive = true
            },
            new Coupon
            {
                Code = "WELCOME15", Description = "Ưu đãi khách hàng mới", DiscountPercent = 15m,
                MaximumDiscountAmount = 1500000m, MinimumOrderAmount = 1000000m,
                StartsAtUtc = now.AddDays(-1), EndsAtUtc = now.AddYears(1), IsActive = true
            });

        await _db.SaveChangesAsync(cancellationToken);
    }
}

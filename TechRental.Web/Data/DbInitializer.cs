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
        await SeedDemoUsersAsync();
        await SeedCatalogAsync(cancellationToken);
        await SeedExtendedCatalogAsync(cancellationToken);
        await NormalizeBrokenProductImagesAsync(cancellationToken);
        await SeedCouponsAsync(cancellationToken);
    }

    private async Task SeedDemoUsersAsync()
    {
        var demoAccounts = new (string Email, string FullName, string Role, string? Phone, string? Address, string? IdentityCardNumber)[]
        {
            ("admin@techrental.vn", "Quản trị viên Demo", "Admin", "0901000001", null, null),
            ("staff@techrental.vn", "Nhân viên Vận hành Demo", "Staff", "0901000002", null, null),
            ("customer.demo@gmail.com", "Nguyễn Văn Khách", "Customer", "0901234567", "475A Điện Biên Phủ, Phường 25, Bình Thạnh, TP.HCM", "079205012345")
        };

        foreach (var (email, fullName, role, phone, address, cccd) in demoAccounts)
        {
            var user = await _userManager.FindByEmailAsync(email);
            if (user is null)
            {
                var safeCccd = !string.IsNullOrWhiteSpace(cccd)
                    && await _db.Users.AnyAsync(existing => existing.IdentityCardNumber == cccd)
                    ? null
                    : cccd;
                user = new ApplicationUser
                {
                    UserName = email,
                    Email = email,
                    EmailConfirmed = true,
                    FullName = fullName,
                    PhoneNumber = phone,
                    Address = address,
                    IdentityCardNumber = safeCccd
                };
                var createResult = await _userManager.CreateAsync(user, "TechRental123");
                if (!createResult.Succeeded)
                {
                    throw new InvalidOperationException($"Không thể tạo tài khoản demo '{email}': {string.Join("; ", createResult.Errors.Select(e => e.Description))}");
                }
            }

            if (!await _userManager.IsInRoleAsync(user, role))
            {
                var roleResult = await _userManager.AddToRoleAsync(user, role);
                if (!roleResult.Succeeded)
                {
                    throw new InvalidOperationException($"Không thể gán quyền '{role}' cho '{email}': {string.Join("; ", roleResult.Errors.Select(e => e.Description))}");
                }
            }
        }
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

    private async Task SeedExtendedCatalogAsync(CancellationToken cancellationToken)
    {
        var categorySeeds = new (string Name, string Description)[]
        {
            ("Máy ảnh", "Máy ảnh mirrorless và DSLR"),
            ("Ống kính", "Ống kính cho nhu cầu chụp ảnh và quay phim"),
            ("Flycam", "Thiết bị bay ghi hình"),
            ("Laptop", "Máy tính xách tay cho công việc và sáng tạo"),
            ("Gimbal", "Thiết bị chống rung máy ảnh và điện thoại"),
            ("Máy chiếu", "Máy chiếu cho lớp học và sự kiện"),
            ("Điện thoại", "Điện thoại thông minh cho công việc và sáng tạo"),
            ("Tai nghe", "Tai nghe và thiết bị âm thanh cá nhân"),
            ("Thiết bị khác", "Thiết bị chưa thuộc nhóm chính")
        };

        var categories = await _db.Categories.ToDictionaryAsync(c => c.Name, cancellationToken);
        var addedCategory = false;
        foreach (var (name, description) in categorySeeds)
        {
            if (!categories.ContainsKey(name))
            {
                var cat = new Category { Name = name, Description = description };
                _db.Categories.Add(cat);
                categories[name] = cat;
                addedCategory = true;
            }
        }
        if (addedCategory)
        {
            await _db.SaveChangesAsync(cancellationToken);
        }

        var fallbackCategory = categories["Thiết bị khác"];
        Category ResolveCategory(string name) => categories.TryGetValue(name, out var cat) ? cat : fallbackCategory;

        var existingKeys = (await _db.Products.AsNoTracking()
            .Select(p => new { p.Name, p.Model })
            .ToListAsync(cancellationToken))
            .Select(p => $"{p.Name.Trim().ToUpperInvariant()}||{p.Model.Trim().ToUpperInvariant()}")
            .ToHashSet();

        var extendedItems = new (
            string Name,
            string Model,
            string CategoryName,
            string Description,
            string Specifications,
            string ImageUrl,
            decimal Price,
            decimal Deposit,
            int Quantity,
            (string Name, int Quantity)[] Accessories)[]
        {
            ("Sony FX3 Cinema Line", "ILME-FX3", "Máy ảnh",
                "Máy quay điện ảnh full-frame nhỏ gọn, tối ưu quay đêm và sản xuất TVC chuyên nghiệp.",
                "Full-frame 10.2MP; quay 4K 120fps; S-Cinetone & S-Log3; 2 khe CFexpress Type A",
                "/images/sony-fx3.jpg",
                1250000m, 12000000m, 3,
                [("Pin NP-FZ100", 3), ("Tay cầm XLR-H1", 1), ("Bộ sạc đôi", 1), ("Thẻ CFexpress 160GB", 1)]),
            ("Fujifilm X-T5", "X-T5", "Máy ảnh",
                "Máy ảnh mirrorless APS-C độ phân giải cao với giả lập màu film trứ danh.",
                "APS-C 40.2MP X-Trans 5; chống rung IBIS 7 stops; quay 6.2K",
                "/images/fujifilm-x-t5.jpg",
                550000m, 4500000m, 4,
                [("Pin NP-W235", 2), ("Sạc đôi USB-C", 1), ("Dây đeo máy", 1)]),
            ("Nikon Z6 II", "Z6II", "Máy ảnh",
                "Máy ảnh full-frame đa dụng cân bằng giữa chụp sự kiện và quay video 4K.",
                "Full-frame 24.5MP; bộ xử lý kép EXPEED 6; quay 4K UHD; 2 khe thẻ nhớ",
                "/images/nikon-z6-ii.jpg",
                620000m, 5000000m, 3,
                [("Pin EN-EL15c", 2), ("Bộ sạc MH-25a", 1), ("Dây đeo Nikon", 1)]),
            ("Sony FE 70-200mm f/2.8 GM OSS II", "SEL70200GM2", "Ống kính",
                "Ống kính tele G Master thế hệ 2 siêu nhẹ cho chân dung, thể thao và sự kiện.",
                "70–200mm; khẩu độ f/2.8; chống rung quang học OSS; ngàm Sony E",
                "/images/sony-fe-70-200mm-gm-ii.jpg",
                520000m, 4000000m, 3,
                [("Loa che nắng ALC-SH167", 1), ("Collar gắn tripod", 1), ("Túi đựng lens cứng", 1)]),
            ("Canon RF 50mm f/1.2L USM", "RF50F12L", "Ống kính",
                "Ống kính fix khẩu lớn L-Series cho độ nét vượt trội và bokeh mượt mà.",
                "50mm; khẩu độ f/1.2; mô-tơ lấy nét USM; ngàm Canon RF",
                "/images/canon-rf-50mm-f12l.jpg",
                480000m, 3500000m, 3,
                [("Loa che nắng ES-83", 1), ("Nắp trước và sau", 1), ("Túi nhung bảo vệ", 1)]),
            ("DJI Mavic 3 Pro Cine", "MAVIC3PROCINE", "Flycam",
                "Flycam 3 camera Hasselblad hỗ trợ Apple ProRes, lý tưởng cho quay phim điện ảnh.",
                "3 cảm biến CMOS 4/3 & Tele kép; SSD tích hợp 1TB; bay tối đa 43 phút",
                "/images/dji-mavic-3-pro-cine.jpg",
                1450000m, 14000000m, 2,
                [("Pin thông minh Mavic 3", 3), ("Tay điều khiển DJI RC Pro", 1), ("Bộ lọc ND Filter", 1), ("Cánh dự phòng", 4)]),
            ("DJI Mini 4 Pro Fly More", "MINI4PRO", "Flycam",
                "Flycam siêu gọn nhẹ dưới 249g, quay dọc 4K HDR và cảm biến né vật cản đa hướng.",
                "Quay 4K 60fps HDR; cảm biến đa hướng; truyền sóng O4 20km",
                "/images/dji-mini-4-pro.jpg",
                550000m, 4000000m, 4,
                [("Pin thông minh Plus", 3), ("Hub sạc 3 pin", 1), ("Tay điều khiển DJI RC 2", 1), ("Túi đeo chéo DJI", 1)]),
            ("MacBook Pro 16-inch M3 Max", "MBP16-M3MAX", "Laptop",
                "Máy trạm di động cấu hình khủng chuyên dựng 4K/8K ProRes, 3D và AI.",
                "Apple M3 Max 16-core; RAM 48GB; SSD 1TB; màn hình Liquid Retina XDR 16.2\"",
                "/images/macbook-pro-16-m3-max.jpg",
                1200000m, 15000000m, 2,
                [("Sạc MagSafe 140W", 1), ("Túi chống sốc 16-inch", 1), ("Cáp USB-C to C", 1)]),
            ("ASUS ROG Zephyrus G16", "GU605", "Laptop",
                "Laptop gaming & đồ họa mỏng nhẹ với màn hình OLED 240Hz và RTX 4070.",
                "Intel Core Ultra 9; RTX 4070 8GB; RAM 32GB; SSD 1TB; OLED 2.5K 240Hz",
                "/images/asus-rog-zephyrus-g16.jpg",
                780000m, 9000000m, 3,
                [("Bộ sạc 200W", 1), ("Chuột không dây gaming", 1), ("Túi chống sốc", 1)]),
            ("DJI RS 4 Pro Combo", "RS4PRO", "Gimbal",
                "Gimbal chống rung trục carbon tải trọng lớn kèm mô-đun truyền hình ảnh Focus Pro.",
                "Tải trọng tối đa 4.5kg; trục carbon; khóa trục tự động thế hệ 2; LiDAR Focus",
                "/images/dji-rs-4-pro.jpg",
                680000m, 5500000m, 3,
                [("Pin BG30", 2), ("Mô-tơ Focus Pro", 1), ("Đế tháo nhanh mở rộng", 1), ("Vali chống sốc DJI", 1)]),
            ("XGIMI Horizon Pro 4K", "HORIZON-PRO-4K", "Máy chiếu",
                "Máy chiếu thông minh độ phân giải 4K thực, tự động lấy nét và cân chỉnh góc chiếu.",
                "4K UHD 3840×2160; độ sáng 1500 ISO lumen; loa Harman Kardon; Android TV",
                "/images/xgimi-horizon-pro-4k.jpg",
                650000m, 5000000m, 3,
                [("Bộ nguồn & dây nguồn", 1), ("Remote Bluetooth", 1), ("Cáp HDMI 2.1", 1), ("Chân đế mini", 1)]),
            ("Samsung Galaxy S25 Ultra", "SM-S938B", "Điện thoại",
                "Flagship camera 200MP tích hợp bút S Pen và khả năng quay log video 8K.",
                "Màn hình AMOLED 6.9\"; Snapdragon 8 Elite; Camera 200MP + Tele 5x; 512GB",
                "/images/samsung-galaxy-s25-ultra.jpg",
                580000m, 12000000m, 4,
                [("Ốp lưng chống sốc", 1), ("Củ sạc nhanh 45W", 1), ("Cáp USB-C", 1)]),
            ("Sony WH-1000XM5", "WH1000XM5", "Tai nghe",
                "Tai nghe chống ồn chủ động hàng đầu, phù hợp kiểm âm di động, họp và di chuyển.",
                "Chống ồn 8 micro; thời lượng pin 30 giờ; hỗ trợ LDAC & Multipoint",
                "/images/sony-wh-1000xm5.jpg",
                220000m, 2000000m, 6,
                [("Hộp đựng cứng chính hãng", 1), ("Cáp âm thanh 3.5mm", 1), ("Cáp sạc USB-C", 1)]),
            ("RØDE Wireless PRO", "WIRELESS-PRO", "Tai nghe",
                "Bộ micro không dây 32-bit float thu âm kép kèm Timecode cho quay phỏng vấn & vlog.",
                "Thu âm nội bộ 32-bit float; bộ nhớ 32GB/bộ phát; tầm thu 260m; 2 mic + 1 thu",
                "/images/rode-wireless-pro.png",
                320000m, 2500000m, 5,
                [("Bộ phát TX", 2), ("Bộ thu RX", 1), ("Micro cài áo Lavalier II", 2), ("Hộp sạc kiêm pin dự phòng", 1)]),
            ("GoPro HERO13 Black Creator", "CHDHX-131", "Thiết bị khác",
                "Action camera quay 5.3K60 chống rung HyperSmooth 6.0 kèm tay cầm pin Volta.",
                "Video 5.3K60; chống nước 10m; pin Enduro; ống kính HB-Series tương thích",
                "/images/gopro-hero13-black.png",
                380000m, 3000000m, 5,
                [("Tay cầm pin Volta", 1), ("Media Mod", 1), ("Pin Enduro", 2), ("Thẻ nhớ microSD 128GB", 1)]),
            ("iPad Pro 13-inch M4", "IPADPRO-M4-13", "Thiết bị khác",
                "Máy tính bảng màn hình Tandem OLED siêu mỏng dùng làm monitor phụ, chỉnh ảnh hoặc ký duyệt.",
                "Apple M4; Tandem OLED Ultra Retina XDR 13\"; Wi-Fi + 5G; 256GB",
                "/images/ipad-pro-13-m4.png",
                600000m, 8000000m, 3,
                [("Apple Pencil Pro", 1), ("Magic Keyboard / Bao da", 1), ("Bộ sạc USB-C 30W", 1)])
        };

        var newProducts = new List<Product>();
        foreach (var item in extendedItems)
        {
            var key = $"{item.Name.Trim().ToUpperInvariant()}||{item.Model.Trim().ToUpperInvariant()}";
            if (existingKeys.Contains(key)) continue;

            newProducts.Add(new Product
            {
                Name = item.Name,
                Model = item.Model,
                CategoryId = ResolveCategory(item.CategoryName).Id,
                Description = item.Description,
                Specifications = item.Specifications,
                ImageUrl = item.ImageUrl,
                RentalPricePerDay = item.Price,
                DepositAmount = item.Deposit,
                TotalQuantity = item.Quantity,
                IsActive = true,
                Accessories = item.Accessories.Select(a => new ProductAccessory { Name = a.Name, Quantity = a.Quantity }).ToList()
            });
        }

        if (newProducts.Count > 0)
        {
            _db.Products.AddRange(newProducts);
            await _db.SaveChangesAsync(cancellationToken);
        }
    }

    private async Task NormalizeBrokenProductImagesAsync(CancellationToken cancellationToken)
    {
        var canonicalByModel = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["EOS R6"] = "/images/canon-eos-r6.jpg",
            ["IPhone 18 Pro Max"] = "/images/iphone18pro-1280x720.png",
            ["ILME-FX3"] = "/images/sony-fx3.jpg",
            ["X-T5"] = "/images/fujifilm-x-t5.jpg",
            ["Z6II"] = "/images/nikon-z6-ii.jpg",
            ["SEL70200GM2"] = "/images/sony-fe-70-200mm-gm-ii.jpg",
            ["RF50F12L"] = "/images/canon-rf-50mm-f12l.jpg",
            ["MAVIC3PROCINE"] = "/images/dji-mavic-3-pro-cine.jpg",
            ["MINI4PRO"] = "/images/dji-mini-4-pro.jpg",
            ["MBP16-M3MAX"] = "/images/macbook-pro-16-m3-max.jpg",
            ["GU605"] = "/images/asus-rog-zephyrus-g16.jpg",
            ["RS4PRO"] = "/images/dji-rs-4-pro.jpg",
            ["HORIZON-PRO-4K"] = "/images/xgimi-horizon-pro-4k.jpg",
            ["SM-S938B"] = "/images/samsung-galaxy-s25-ultra.jpg",
            ["WH1000XM5"] = "/images/sony-wh-1000xm5.jpg",
            ["WIRELESS-PRO"] = "/images/rode-wireless-pro.png",
            ["CHDHX-131"] = "/images/gopro-hero13-black.png",
            ["IPADPRO-M4-13"] = "/images/ipad-pro-13-m4.png"
        };

        var products = await _db.Products.ToListAsync(cancellationToken);
        var changed = false;
        foreach (var product in products)
        {
            var current = product.ImageUrl?.Trim() ?? string.Empty;
            var model = product.Model?.Trim() ?? string.Empty;

            if (model.StartsWith("ZV-E10", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(current, "/images/sony-zv-e10.jpg", StringComparison.OrdinalIgnoreCase))
            {
                product.ImageUrl = "/images/sony-zv-e10.jpg";
                changed = true;
                continue;
            }

            if (canonicalByModel.TryGetValue(model, out var canonical) &&
                !string.Equals(current, canonical, StringComparison.OrdinalIgnoreCase))
            {
                product.ImageUrl = canonical;
                changed = true;
                continue;
            }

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
        var existingCodes = await _db.Coupons
            .Select(c => c.Code.ToUpper())
            .ToHashSetAsync(cancellationToken);

        var now = DateTime.UtcNow;
        var defaultCoupons = new[]
        {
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
            },
            new Coupon
            {
                Code = "RENTAL20", Description = "Giảm 20% tiền thuê", DiscountPercent = 20m,
                MaximumDiscountAmount = 500000m, MinimumOrderAmount = 250000m,
                StartsAtUtc = now.AddDays(-1), EndsAtUtc = now.AddYears(1), IsActive = true
            },
            new Coupon
            {
                Code = "WINDY", Description = "Ưu đãi khách hàng VIP", DiscountPercent = 50m,
                MaximumDiscountAmount = 1000000m, MinimumOrderAmount = 5000000m,
                StartsAtUtc = now.AddDays(-1), EndsAtUtc = now.AddYears(1), IsActive = true
            }
        };

        var toAdd = defaultCoupons.Where(c => !existingCodes.Contains(c.Code)).ToList();
        if (toAdd.Count == 0)
        {
            return;
        }

        _db.Coupons.AddRange(toAdd);
        await _db.SaveChangesAsync(cancellationToken);
    }
}

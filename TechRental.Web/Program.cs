using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TechRental.Web.Data;
using TechRental.Web.Domain.Entities;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
builder.Services.AddSignalR();
builder.Services.AddHttpContextAccessor();
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.Cookie.Name = ".TechRental.Session";
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.IdleTimeout = TimeSpan.FromHours(8);
});
var resolvedConnectionString = ResolveSqlConnectionString(builder.Configuration);
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(resolvedConnectionString));

builder.Services
    .AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireNonAlphanumeric = false;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

builder.Services.Configure<SecurityStampValidatorOptions>(options =>
{
    options.ValidationInterval = TimeSpan.FromMinutes(1);
});

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/dang-nhap";
    options.AccessDeniedPath = "/tu-choi-truy-cap";
    options.Cookie.SameSite = SameSiteMode.Lax;
});

builder.Services.AddScoped<DbInitializer>();
builder.Services.AddScoped<TechRental.Web.Modules.Catalog.ProductQueryService>();
builder.Services.AddScoped<TechRental.Web.Modules.Catalog.ReviewService>();
builder.Services.AddScoped<TechRental.Web.Modules.Booking.AvailabilityService>();
builder.Services.AddScoped<TechRental.Web.Modules.Booking.CartService>();
builder.Services.AddScoped<TechRental.Web.Modules.Booking.PricingService>();
builder.Services.AddScoped<TechRental.Web.Modules.Booking.OrderService>();
builder.Services.AddScoped<TechRental.Web.Modules.Booking.ExtendRentalService>();
builder.Services.Configure<TechRental.Web.Modules.Payment.VnPayOptions>(builder.Configuration.GetSection("VnPay"));
builder.Services.Configure<TechRental.Web.Modules.Payment.VietQrOptions>(builder.Configuration.GetSection("VietQr"));
builder.Services.AddScoped<TechRental.Web.Modules.Payment.VnPayService>();
builder.Services.AddScoped<TechRental.Web.Modules.Payment.VietQrService>();
builder.Services.AddScoped<TechRental.Web.Modules.Payment.CashPaymentService>();
builder.Services.Configure<TechRental.Web.Modules.Operations.SmtpOptions>(builder.Configuration.GetSection("Smtp"));
builder.Services.AddScoped<TechRental.Web.Modules.Operations.EmailNotifyService>();
builder.Services.AddHostedService<TechRental.Web.Modules.Operations.ReturnReminderBackgroundService>();
builder.Services.AddScoped<TechRental.Web.Modules.Operations.OrderExpirationService>();
builder.Services.AddHostedService<TechRental.Web.Modules.Operations.OrderExpirationBackgroundService>();
builder.Services.Configure<TechRental.Web.Modules.Operations.RentalPolicyOptions>(builder.Configuration.GetSection("RentalPolicy"));
builder.Services.AddScoped<TechRental.Web.Modules.Operations.OrderProcessService>();
builder.Services.AddScoped<TechRental.Web.Modules.Operations.RefundService>();
builder.Services.AddScoped<TechRental.Web.Modules.Operations.DashboardService>();
builder.Services.AddScoped<TechRental.Web.Modules.Operations.HandoverPrintService>();
builder.Services.AddScoped<TechRental.Web.Modules.Operations.OverdueCheckService>();
builder.Services.AddScoped<TechRental.Web.Modules.Auth.RegisterService>();
builder.Services.AddScoped<TechRental.Web.Modules.Auth.ProfileKycService>();
builder.Services.Configure<TechRental.Web.Modules.Chat.AiChatOptions>(builder.Configuration.GetSection("AiChat"));
builder.Services.AddHttpClient<TechRental.Web.Modules.Chat.AiChatService>();
builder.Services.AddScoped<TechRental.Web.Modules.Chat.SupportChatService>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseSession();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

await using (var scope = app.Services.CreateAsyncScope())
{
    var initializer = scope.ServiceProvider.GetRequiredService<DbInitializer>();
    await initializer.InitializeAsync();
}

app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Home}/{action=Index}/{id?}");
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");
app.MapHub<TechRental.Web.Modules.Chat.SupportChatHub>("/hubs/support-chat");

app.Run();

static string ResolveSqlConnectionString(IConfiguration configuration)
{
    var primary = configuration.GetConnectionString("DefaultConnection")
        ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is missing.");
    var fallback = configuration.GetConnectionString("LocalFallbackConnection");
    if (string.IsNullOrWhiteSpace(fallback))
    {
        return primary;
    }

    try
    {
        var builder = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(primary);
        var dataSource = builder.DataSource ?? string.Empty;
        if (dataSource.Contains("(localdb)", StringComparison.OrdinalIgnoreCase))
        {
            return primary;
        }

        var parts = dataSource.Split(',', 2, StringSplitOptions.TrimEntries);
        var hostPart = parts[0].Split('\\', 2, StringSplitOptions.TrimEntries)[0];
        if (string.IsNullOrWhiteSpace(hostPart) || hostPart == ".")
        {
            hostPart = "127.0.0.1";
        }

        var port = parts.Length > 1 && int.TryParse(parts[1], out var parsedPort) ? parsedPort : 1433;
        using (var tcp = new System.Net.Sockets.TcpClient())
        {
            if (!tcp.ConnectAsync(hostPart, port).Wait(TimeSpan.FromMilliseconds(1500)))
            {
                Console.WriteLine($"[TechRental DB] Primary SQL '{dataSource}' timed out after 1.5s -> switching to LocalFallbackConnection ((localdb)\\MSSQLLocalDB).");
                return fallback;
            }
        }

        var probeBuilder = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(primary)
        {
            InitialCatalog = "master",
            ConnectTimeout = 2,
            Pooling = false
        };
        using var conn = new Microsoft.Data.SqlClient.SqlConnection(probeBuilder.ConnectionString);
        conn.Open();
        Console.WriteLine($"[TechRental DB] Connected to primary SQL Server '{dataSource}'.");
        return primary;
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[TechRental DB] Primary SQL unavailable ({ex.GetBaseException().Message}) -> switching to LocalFallbackConnection ((localdb)\\MSSQLLocalDB).");
        return fallback;
    }
}

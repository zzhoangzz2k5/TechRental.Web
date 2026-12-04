using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using TechRental.Web.Domain.Entities;

namespace TechRental.Web.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
    {
    }

    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductAccessory> ProductAccessories => Set<ProductAccessory>();
    public DbSet<RentalOrder> RentalOrders => Set<RentalOrder>();
    public DbSet<RentalOrderDetail> RentalOrderDetails => Set<RentalOrderDetail>();
    public DbSet<PaymentTransaction> PaymentTransactions => Set<PaymentTransaction>();
    public DbSet<Coupon> Coupons => Set<Coupon>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<RentalExtensionRequest> RentalExtensionRequests => Set<RentalExtensionRequest>();
    public DbSet<OrderAccessoryChecklist> OrderAccessoryChecklists => Set<OrderAccessoryChecklist>();
    public DbSet<CartItem> CartItems => Set<CartItem>();
    public DbSet<ChatConversation> ChatConversations => Set<ChatConversation>();
    public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>(entity =>
        {
            entity.Property(x => x.FullName).HasMaxLength(150).IsRequired();
            entity.Property(x => x.Address).HasMaxLength(300);
            entity.Property(x => x.IdentityCardNumber).HasMaxLength(20);
            entity.HasIndex(x => x.IdentityCardNumber).IsUnique().HasFilter("[IdentityCardNumber] IS NOT NULL");
        });

        builder.Entity<Category>(entity =>
        {
            entity.Property(x => x.Name).HasMaxLength(100).IsRequired();
            entity.HasIndex(x => x.Name).IsUnique();
        });

        builder.Entity<Product>(entity =>
        {
            entity.Property(x => x.Name).HasMaxLength(180).IsRequired();
            entity.Property(x => x.Model).HasMaxLength(120).IsRequired();
            entity.Property(x => x.RentalPricePerDay).HasPrecision(18, 2);
            entity.Property(x => x.DepositAmount).HasPrecision(18, 2);
            entity.HasOne(x => x.Category).WithMany(x => x.Products).HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
            entity.ToTable(table => table.HasCheckConstraint("CK_Products_Quantity", "[TotalQuantity] >= 0 AND [MaintenanceQuantity] >= 0 AND [MaintenanceQuantity] <= [TotalQuantity]"));
        });

        builder.Entity<ProductAccessory>(entity =>
        {
            entity.Property(x => x.Name).HasMaxLength(150).IsRequired();
            entity.HasOne(x => x.Product).WithMany(x => x.Accessories).HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<RentalOrder>(entity =>
        {
            entity.Property(x => x.OrderCode).HasMaxLength(40).IsRequired();
            entity.HasIndex(x => x.OrderCode).IsUnique();
            entity.Property(x => x.RentalSubtotal).HasPrecision(18, 2);
            entity.Property(x => x.DiscountAmount).HasPrecision(18, 2);
            entity.Property(x => x.TotalAmount).HasPrecision(18, 2);
            entity.Property(x => x.BookingFeeAmount).HasPrecision(18, 2);
            entity.Property(x => x.DepositAmount).HasPrecision(18, 2);
            entity.Property(x => x.PenaltyAmount).HasPrecision(18, 2);
            entity.Property(x => x.RefundAmount).HasPrecision(18, 2);
            entity.Property(x => x.HandoverStaffId).HasMaxLength(450);
            entity.Property(x => x.ReturnStaffId).HasMaxLength(450);
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(30);
            entity.Property(x => x.DepositOption).HasConversion<string>().HasMaxLength(40);
            entity.HasOne(x => x.User).WithMany(x => x.RentalOrders).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Coupon).WithMany(x => x.RentalOrders).HasForeignKey(x => x.CouponId).OnDelete(DeleteBehavior.SetNull);
            entity.HasIndex(x => new { x.Status, x.StartDate, x.EndDate });
        });

        builder.Entity<RentalOrderDetail>(entity =>
        {
            entity.Property(x => x.UnitPricePerDay).HasPrecision(18, 2);
            entity.Property(x => x.LineTotal).HasPrecision(18, 2);
            entity.HasOne(x => x.RentalOrder).WithMany(x => x.Details).HasForeignKey(x => x.RentalOrderId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.Product).WithMany(x => x.RentalOrderDetails).HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<RentalExtensionRequest>(entity =>
        {
            entity.Property(x => x.QuotedAmount).HasPrecision(18, 2);
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            entity.Property(x => x.StaffNote).HasMaxLength(500);
            entity.HasOne(x => x.RentalOrder).WithMany(x => x.ExtensionRequests).HasForeignKey(x => x.RentalOrderId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<OrderAccessoryChecklist>(entity =>
        {
            entity.Property(x => x.AccessoryName).HasMaxLength(150).IsRequired();
            entity.Property(x => x.DamageFee).HasPrecision(18, 2);
            entity.Property(x => x.ReturnConditionNote).HasMaxLength(500);
            entity.HasOne(x => x.RentalOrderDetail).WithMany(x => x.AccessoryChecklists).HasForeignKey(x => x.RentalOrderDetailId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<PaymentTransaction>(entity =>
        {
            entity.Property(x => x.Amount).HasPrecision(18, 2);
            entity.Property(x => x.Method).HasConversion<string>().HasMaxLength(30);
            entity.Property(x => x.Type).HasConversion<string>().HasMaxLength(30);
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(30);
            entity.Property(x => x.ProviderTransactionCode).HasMaxLength(100);
            entity.Property(x => x.MerchantReference).HasMaxLength(80);
            entity.HasIndex(x => x.MerchantReference).IsUnique().HasFilter("[MerchantReference] IS NOT NULL");
            entity.HasOne(x => x.RentalOrder).WithMany(x => x.PaymentTransactions).HasForeignKey(x => x.RentalOrderId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Coupon>(entity =>
        {
            entity.Property(x => x.Code).HasMaxLength(40).IsRequired();
            entity.Property(x => x.DiscountPercent).HasPrecision(5, 2);
            entity.Property(x => x.MaximumDiscountAmount).HasPrecision(18, 2);
            entity.Property(x => x.MinimumOrderAmount).HasPrecision(18, 2);
            entity.HasIndex(x => x.Code).IsUnique();
        });

        builder.Entity<Review>(entity =>
        {
            entity.Property(x => x.Comment).HasMaxLength(1200);
            entity.ToTable(table => table.HasCheckConstraint("CK_Reviews_Rating", "[Rating] >= 1 AND [Rating] <= 5"));
            entity.HasOne(x => x.Product).WithMany(x => x.Reviews).HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.User).WithMany(x => x.Reviews).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.UserId, x.ProductId }).IsUnique();
        });

        builder.Entity<CartItem>(entity =>
        {
            entity.ToTable(table => table.HasCheckConstraint("CK_CartItems_Quantity", "[Quantity] >= 1 AND [Quantity] <= 10"));
            entity.HasOne(x => x.User).WithMany(x => x.CartItems).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(x => new { x.UserId, x.ProductId }).IsUnique();
        });

        builder.Entity<ChatConversation>(entity =>
        {
            entity.Property(x => x.CustomerName).HasMaxLength(150).IsRequired();
            entity.Property(x => x.CustomerEmail).HasMaxLength(150);
            entity.Property(x => x.GuestToken).HasMaxLength(80);
            entity.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.SetNull);
            entity.HasIndex(x => x.UserId);
            entity.HasIndex(x => x.GuestToken);
            entity.HasIndex(x => x.LastMessageAtUtc);
        });

        builder.Entity<ChatMessage>(entity =>
        {
            entity.Property(x => x.SenderName).HasMaxLength(150).IsRequired();
            entity.Property(x => x.SenderUserId).HasMaxLength(450);
            entity.Property(x => x.Content).HasMaxLength(2000).IsRequired();
            entity.HasOne(x => x.Conversation).WithMany(x => x.Messages).HasForeignKey(x => x.ConversationId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(x => new { x.ConversationId, x.Id });
        });

    }
}

using Microsoft.EntityFrameworkCore;
using TechRental.Web.Data;
using TechRental.Web.Domain.Entities;
using TechRental.Web.Domain.Enums;

namespace TechRental.Web.Modules.Catalog;

public sealed class ReviewService
{
    private readonly ApplicationDbContext _db;

    public ReviewService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<(bool CanReview, bool HasReviewed)> GetEligibilityAsync(string userId, int productId, CancellationToken cancellationToken = default)
    {
        var hasReviewed = await _db.Reviews.AnyAsync(review => review.UserId == userId && review.ProductId == productId, cancellationToken);
        if (hasReviewed) return (false, true);

        var eligible = await _db.RentalOrders
            .Where(order => order.UserId == userId && (order.Status == OrderStatus.Returned || order.Status == OrderStatus.Completed))
            .AnyAsync(order => order.Details.Any(detail => detail.ProductId == productId), cancellationToken);
        return (eligible, false);
    }

    public async Task<(bool Success, string Message)> AddAsync(string userId, int productId, ReviewCreateViewModel model, CancellationToken cancellationToken = default)
    {
        var eligible = await _db.RentalOrders
            .Where(order => order.UserId == userId && (order.Status == OrderStatus.Returned || order.Status == OrderStatus.Completed))
            .AnyAsync(order => order.Details.Any(detail => detail.ProductId == productId), cancellationToken);
        if (!eligible)
        {
            return (false, "Bạn chỉ có thể đánh giá thiết bị sau khi đã trả thiết bị cho cửa hàng.");
        }

        var alreadyReviewed = await _db.Reviews.AnyAsync(review => review.UserId == userId && review.ProductId == productId, cancellationToken);
        if (alreadyReviewed)
        {
            return (false, "Bạn đã gửi đánh giá cho thiết bị này.");
        }

        var productExists = await _db.Products.AnyAsync(product => product.Id == productId && product.IsActive, cancellationToken);
        if (!productExists) return (false, "Thiết bị không còn khả dụng.");

        _db.Reviews.Add(new Review
        {
            UserId = userId,
            ProductId = productId,
            Rating = model.Rating,
            Comment = model.Comment?.Trim(),
            CreatedAtUtc = DateTime.UtcNow
        });
        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return (false, "Bạn đã gửi đánh giá cho thiết bị này.");
        }
        return (true, "Cảm ơn bạn đã chia sẻ trải nghiệm thuê thiết bị.");
    }
}

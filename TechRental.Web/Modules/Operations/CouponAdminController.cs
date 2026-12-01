using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TechRental.Web.Data;
using TechRental.Web.Domain;
using TechRental.Web.Domain.Entities;

namespace TechRental.Web.Modules.Operations;

[Authorize(Roles = "Admin"), Route("quan-tri/ma-giam-gia")]
public sealed class CouponAdminController : Controller
{
    private readonly ApplicationDbContext _db;
    public CouponAdminController(ApplicationDbContext db) => _db = db;

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken) => await RenderIndexAsync(null, cancellationToken);

    [HttpGet("{id:int}/sua")]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var coupon = await _db.Coupons.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (coupon is null) return NotFound();
        var input = new CouponAdminViewModel
        {
            Id = coupon.Id, Code = coupon.Code, Description = coupon.Description,
            DiscountPercent = coupon.DiscountPercent, MaximumDiscountAmount = coupon.MaximumDiscountAmount,
            MinimumOrderAmount = coupon.MinimumOrderAmount, StartsAt = VietnamClock.FromUtc(coupon.StartsAtUtc).Date,
            EndsAt = VietnamClock.FromUtc(coupon.EndsAtUtc).Date
        };
        return await RenderIndexAsync(input, cancellationToken);
    }

    [HttpPost("tao"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CouponAdminViewModel input, CancellationToken cancellationToken)
    {
        if (input.EndsAt.Date < input.StartsAt.Date) ModelState.AddModelError(nameof(input.EndsAt), "Ngày hết hạn phải sau ngày bắt đầu.");
        var code = input.Code?.Trim().ToUpperInvariant() ?? string.Empty;
        if (code.Length > 0 && await _db.Coupons.AnyAsync(item => item.Code == code, cancellationToken)) ModelState.AddModelError(nameof(input.Code), "Mã này đã tồn tại.");
        if (!ModelState.IsValid)
        {
            return await RenderIndexAsync(input, cancellationToken);
        }
        _db.Coupons.Add(new Coupon
        {
            Code = code,
            Description = input.Description.Trim(),
            DiscountPercent = input.DiscountPercent,
            MaximumDiscountAmount = input.MaximumDiscountAmount,
            MinimumOrderAmount = input.MinimumOrderAmount,
            StartsAtUtc = VietnamClock.ToUtc(input.StartsAt.Date),
            EndsAtUtc = VietnamClock.ToUtc(input.EndsAt.Date.AddDays(1)).AddTicks(-1),
            IsActive = true
        });
        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            ModelState.AddModelError(nameof(input.Code), "Mã giảm giá đã tồn tại hoặc dữ liệu không hợp lệ.");
            return await RenderIndexAsync(input, cancellationToken);
        }
        TempData["Success"] = "Đã tạo mã giảm giá.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("{id:int}/sua"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(int id, CouponAdminViewModel input, CancellationToken cancellationToken)
    {
        var coupon = await _db.Coupons.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (coupon is null) return NotFound();
        if (input.EndsAt.Date < input.StartsAt.Date) ModelState.AddModelError(nameof(input.EndsAt), "Ngày hết hạn phải sau ngày bắt đầu.");
        var code = input.Code?.Trim().ToUpperInvariant() ?? string.Empty;
        if (code.Length > 0 && await _db.Coupons.AnyAsync(item => item.Id != id && item.Code == code, cancellationToken)) ModelState.AddModelError(nameof(input.Code), "Mã này đã tồn tại.");
        var isUsed = await _db.RentalOrders.AnyAsync(order => order.CouponId == id, cancellationToken);
        if (isUsed && (!string.Equals(coupon.Code, code, StringComparison.Ordinal) || coupon.DiscountPercent != input.DiscountPercent))
            ModelState.AddModelError(string.Empty, "Mã đã từng áp dụng cho đơn thuê nên không thể đổi mã code hoặc phần trăm giảm.");
        if (!ModelState.IsValid)
        {
            input.Id = id;
            return await RenderIndexAsync(input, cancellationToken);
        }
        coupon.Code = code;
        coupon.Description = input.Description.Trim();
        coupon.DiscountPercent = input.DiscountPercent;
        coupon.MaximumDiscountAmount = input.MaximumDiscountAmount;
        coupon.MinimumOrderAmount = input.MinimumOrderAmount;
        coupon.StartsAtUtc = VietnamClock.ToUtc(input.StartsAt.Date);
        coupon.EndsAtUtc = VietnamClock.ToUtc(input.EndsAt.Date.AddDays(1)).AddTicks(-1);
        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            ModelState.AddModelError(nameof(input.Code), "Không thể cập nhật mã giảm giá do trùng dữ liệu.");
            input.Id = id;
            return await RenderIndexAsync(input, cancellationToken);
        }
        TempData["Success"] = "Đã cập nhật mã giảm giá.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("{id:int}/xoa"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var coupon = await _db.Coupons.SingleOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (coupon is null) return NotFound();
        if (await _db.RentalOrders.AnyAsync(order => order.CouponId == id, cancellationToken))
        {
            TempData["Error"] = "Mã đã được dùng trong đơn thuê nên không thể xóa; hãy tắt mã thay vì xóa để giữ lịch sử đơn.";
            return RedirectToAction(nameof(Index));
        }
        _db.Coupons.Remove(coupon);
        await _db.SaveChangesAsync(cancellationToken);
        TempData["Success"] = "Đã xóa mã giảm giá.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("{id:int}/trang-thai"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Toggle(int id, CancellationToken cancellationToken)
    {
        var coupon = await _db.Coupons.FindAsync([id], cancellationToken);
        if (coupon is null) return NotFound();
        coupon.IsActive = !coupon.IsActive;
        await _db.SaveChangesAsync(cancellationToken);
        return RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> RenderIndexAsync(CouponAdminViewModel? input, CancellationToken cancellationToken)
    {
        ViewData["Input"] = input ?? new CouponAdminViewModel();
        ViewData["Errors"] = ModelState.Values.SelectMany(value => value.Errors).Select(error => error.ErrorMessage).ToArray();
        ViewBag.UsedCouponIds = await _db.RentalOrders.Where(order => order.CouponId.HasValue).Select(order => order.CouponId!.Value).Distinct().ToListAsync(cancellationToken);
        return View("Index", await _db.Coupons.AsNoTracking().OrderByDescending(item => item.StartsAtUtc).ToListAsync(cancellationToken));
    }
}

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using TechRental.Web.Domain.Entities;
using TechRental.Web.Modules.Booking;
using Microsoft.AspNetCore.Identity;

namespace TechRental.Web.Modules.Catalog;

[Route("thiet-bi")]
public sealed class CatalogController : Controller
{
    private readonly ProductQueryService _productQueryService;
    private readonly AvailabilityService _availabilityService;
    private readonly ReviewService _reviewService;
    private readonly UserManager<ApplicationUser> _userManager;

    public CatalogController(ProductQueryService productQueryService, AvailabilityService availabilityService, ReviewService reviewService, UserManager<ApplicationUser> userManager)
    {
        _productQueryService = productQueryService;
        _availabilityService = availabilityService;
        _reviewService = reviewService;
        _userManager = userManager;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(string? q, int? categoryId, int page = 1, string? sort = null, CancellationToken cancellationToken = default)
    {
        var model = await _productQueryService.SearchAsync(q, categoryId, page, sort, cancellationToken);
        return View(model);
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var model = await _productQueryService.GetDetailsAsync(id, cancellationToken);
        if (model is null) return NotFound();
        if (User.Identity?.IsAuthenticated == true && User.IsInRole("Customer"))
        {
            var userId = _userManager.GetUserId(User);
            if (!string.IsNullOrWhiteSpace(userId))
            {
                (model.CanReview, model.HasReviewed) = await _reviewService.GetEligibilityAsync(userId, id, cancellationToken);
            }
        }
        return View(model);
    }

    [HttpGet("availability")]
    public async Task<IActionResult> Availability(int productId, DateTime startDate, DateTime endDate, int quantity = 1, CancellationToken cancellationToken = default)
    {
        var result = await _availabilityService.CheckAsync(productId, quantity, startDate, endDate, cancellationToken);
        return Json(new { available = result.IsAvailable, availableQuantity = result.AvailableQuantity, requestedQuantity = result.RequestedQuantity });
    }

    [Authorize(Roles = "Customer"), HttpPost("{id:int}/danh-gia"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Review(int id, ReviewCreateViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            TempData["Error"] = "Vui lòng chọn số sao hợp lệ (1–5) và nhập nội dung tối đa 1200 ký tự.";
            return RedirectToAction(nameof(Details), new { id });
        }
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        var result = await _reviewService.AddAsync(user.Id, id, model, cancellationToken);
        TempData[result.Success ? "Success" : "Error"] = result.Message;
        return RedirectToAction(nameof(Details), new { id });
    }
}

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace TechRental.Web.Modules.Operations;

[Authorize(Roles = "Admin,Staff"), Route("quan-tri")]
public sealed class AdminDashboardController : Controller
{
    private readonly DashboardService _dashboardService;

    public AdminDashboardController(DashboardService dashboardService)
    {
        _dashboardService = dashboardService;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken) => View(await _dashboardService.GetAsync(cancellationToken));
}

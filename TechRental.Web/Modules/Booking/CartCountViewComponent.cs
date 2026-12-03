using Microsoft.AspNetCore.Mvc;

namespace TechRental.Web.Modules.Booking;

public sealed class CartCountViewComponent : ViewComponent
{
    private readonly CartService _cartService;

    public CartCountViewComponent(CartService cartService)
    {
        _cartService = cartService;
    }

    public async Task<IViewComponentResult> InvokeAsync() => View(await _cartService.GetItemCountAsync());
}

using System.Security.Claims;
using Microsoft.AspNetCore.SignalR;

namespace TechRental.Web.Modules.Chat;

public sealed class SupportChatHub : Hub
{
    public const string StaffGroup = "staff";
    public static string ConversationGroup(int conversationId) => $"conv-{conversationId}";

    private readonly SupportChatService _supportChatService;

    public SupportChatHub(SupportChatService supportChatService)
    {
        _supportChatService = supportChatService;
    }

    public override async Task OnConnectedAsync()
    {
        if (Context.User?.IsInRole("Admin") == true || Context.User?.IsInRole("Staff") == true)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, StaffGroup);
        }
        await base.OnConnectedAsync();
    }

    public async Task JoinConversation(int conversationId, string? guestToken = null)
    {
        var isStaffOrAdmin = Context.User?.IsInRole("Admin") == true || Context.User?.IsInRole("Staff") == true;
        var userId = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        var cookieToken = Context.GetHttpContext()?.Request.Cookies[ChatApiController.GuestTokenCookieName];
        var effectiveToken = string.IsNullOrWhiteSpace(guestToken) ? cookieToken : guestToken;

        var allowed = await _supportChatService.CanAccessConversationAsync(
            conversationId, isStaffOrAdmin, userId, effectiveToken);
        if (allowed)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, ConversationGroup(conversationId));
        }
    }
}

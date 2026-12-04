using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using TechRental.Web.Domain.Entities;

namespace TechRental.Web.Modules.Chat;

[ApiController]
[Route("api/chat")]
public sealed class ChatApiController : ControllerBase
{
    public const string GuestTokenCookieName = "techrental.chat.guest";

    private readonly AiChatService _aiChatService;
    private readonly SupportChatService _supportChatService;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IHubContext<SupportChatHub> _hubContext;

    public ChatApiController(
        AiChatService aiChatService,
        SupportChatService supportChatService,
        UserManager<ApplicationUser> userManager,
        IHubContext<SupportChatHub> hubContext)
    {
        _aiChatService = aiChatService;
        _supportChatService = supportChatService;
        _userManager = userManager;
        _hubContext = hubContext;
    }

    public sealed record AiAskRequest(string Message, IReadOnlyList<AiChatTurn>? History);
    public sealed record StaffSendRequest(string Content, string? GuestName, string? GuestEmail);
    public sealed record StaffReplyRequest(string Content);

    [HttpPost("ai")]
    public async Task<IActionResult> AskAi([FromBody] AiAskRequest request, CancellationToken cancellationToken)
    {
        if (request is null) return BadRequest(new { message = "Yêu cầu không hợp lệ." });
        var customerId = GetAuthenticatedCustomerId();
        var result = await _aiChatService.AskAsync(request.Message, customerId, request.History, cancellationToken);
        return Ok(new
        {
            reply = result.Reply,
            suggestions = result.Suggestions,
            source = result.Source
        });
    }

    [HttpGet("staff/session")]
    public async Task<IActionResult> GetCustomerSession([FromQuery] bool markRead = false, CancellationToken cancellationToken = default)
    {
        var user = await GetAuthenticatedCustomerAsync();
        var guestToken = Request.Cookies[GuestTokenCookieName];
        var conversation = await _supportChatService.FindCustomerConversationAsync(user?.Id, guestToken, includeMessages: true, cancellationToken);

        if (conversation is not null && markRead)
        {
            await _supportChatService.MarkReadByCustomerAsync(conversation.Id, cancellationToken);
        }

        return Ok(new
        {
            isAuthenticatedCustomer = user is not null,
            customerName = user?.FullName ?? conversation?.CustomerName ?? string.Empty,
            hasConversation = conversation is not null,
            conversationId = conversation?.Id,
            hasUnread = conversation?.HasUnreadForCustomer ?? false,
            messages = conversation?.Messages.OrderBy(m => m.Id).Select(SupportChatService.ToDto).ToList()
                ?? new List<ChatMessageDto>()
        });
    }

    [HttpPost("staff/send")]
    public async Task<IActionResult> SendCustomerMessage([FromBody] StaffSendRequest request, CancellationToken cancellationToken)
    {
        if (request is null) return BadRequest(new { message = "Yêu cầu không hợp lệ." });
        if (User.Identity?.IsAuthenticated == true && (User.IsInRole("Admin") || User.IsInRole("Staff")))
        {
            return BadRequest(new { message = "Tài khoản quản trị vui lòng trả lời trong mục Hỗ trợ tư vấn." });
        }

        var customerId = GetAuthenticatedCustomerId();
        var guestToken = Request.Cookies[GuestTokenCookieName];

        try
        {
            var (conversation, dto) = await _supportChatService.SendFromCustomerAsync(
                customerId,
                guestToken,
                request.GuestName,
                request.GuestEmail,
                request.Content,
                cancellationToken);

            if (customerId is null && !string.IsNullOrWhiteSpace(conversation.GuestToken))
            {
                Response.Cookies.Append(GuestTokenCookieName, conversation.GuestToken, new CookieOptions
                {
                    HttpOnly = true,
                    IsEssential = true,
                    SameSite = SameSiteMode.Lax,
                    Expires = DateTimeOffset.UtcNow.AddDays(30)
                });
            }

            await _hubContext.Clients.Group(SupportChatHub.ConversationGroup(conversation.Id))
                .SendAsync("ReceiveMessage", dto, cancellationToken);
            await _hubContext.Clients.Group(SupportChatHub.StaffGroup)
                .SendAsync("StaffInboxUpdated", new
                {
                    conversationId = conversation.Id,
                    customerName = conversation.CustomerName,
                    lastMessage = dto.Content
                }, cancellationToken);

            return Ok(new
            {
                conversationId = conversation.Id,
                customerName = conversation.CustomerName,
                message = dto
            });
        }
        catch (InvalidOperationException exception)
        {
            return BadRequest(new { message = exception.Message });
        }
    }

    [HttpPost("staff/leave")]
    public async Task<IActionResult> LeaveStaffConversation(CancellationToken cancellationToken)
    {
        var customerId = GetAuthenticatedCustomerId();
        var guestToken = Request.Cookies[GuestTokenCookieName];

        await _supportChatService.LeaveConversationAsync(customerId, guestToken, cancellationToken);
        Response.Cookies.Delete(GuestTokenCookieName);

        return Ok(new { left = true });
    }

    [Authorize(Roles = "Admin,Staff")]
    [HttpGet("admin/conversations")]
    public async Task<IActionResult> GetAdminConversations(CancellationToken cancellationToken)
    {
        var items = await _supportChatService.GetAdminConversationsAsync(cancellationToken);
        var unreadCount = items.Count(x => x.HasUnreadForStaff);
        return Ok(new { unreadCount, conversations = items });
    }

    [Authorize(Roles = "Admin,Staff")]
    [HttpGet("admin/conversations/{id:int}")]
    public async Task<IActionResult> GetAdminConversationDetail(int id, CancellationToken cancellationToken)
    {
        var detail = await _supportChatService.GetAdminConversationDetailAsync(id, markRead: true, cancellationToken);
        return detail is null ? NotFound() : Ok(detail);
    }

    [Authorize(Roles = "Admin,Staff")]
    [HttpPost("admin/conversations/{id:int}/reply")]
    public async Task<IActionResult> ReplyFromStaff(int id, [FromBody] StaffReplyRequest request, CancellationToken cancellationToken)
    {
        if (request is null) return BadRequest(new { message = "Yêu cầu không hợp lệ." });
        var staff = await _userManager.GetUserAsync(User);
        if (staff is null) return Challenge();

        try
        {
            var dto = await _supportChatService.SendFromStaffAsync(id, staff.Id, staff.FullName, request.Content, cancellationToken);

            await _hubContext.Clients.Group(SupportChatHub.ConversationGroup(id))
                .SendAsync("ReceiveMessage", dto, cancellationToken);
            await _hubContext.Clients.Group(SupportChatHub.StaffGroup)
                .SendAsync("StaffInboxUpdated", new
                {
                    conversationId = id,
                    customerName = staff.FullName,
                    lastMessage = dto.Content
                }, cancellationToken);

            return Ok(new { message = dto });
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
        catch (InvalidOperationException exception)
        {
            return BadRequest(new { message = exception.Message });
        }
    }

    private string? GetAuthenticatedCustomerId() =>
        User.Identity?.IsAuthenticated == true && User.IsInRole("Customer")
            ? User.FindFirstValue(ClaimTypes.NameIdentifier)
            : null;

    private async Task<ApplicationUser?> GetAuthenticatedCustomerAsync()
    {
        var userId = GetAuthenticatedCustomerId();
        return string.IsNullOrWhiteSpace(userId) ? null : await _userManager.GetUserAsync(User);
    }
}

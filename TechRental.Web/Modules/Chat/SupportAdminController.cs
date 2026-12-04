using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace TechRental.Web.Modules.Chat;

[Authorize(Roles = "Admin,Staff")]
[Route("quan-tri/ho-tro")]
public sealed class SupportAdminController : Controller
{
    private readonly SupportChatService _supportChatService;

    public SupportAdminController(SupportChatService supportChatService)
    {
        _supportChatService = supportChatService;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(int? id, CancellationToken cancellationToken)
    {
        var conversations = await _supportChatService.GetAdminConversationsAsync(cancellationToken);
        var selectedId = id ?? conversations.FirstOrDefault()?.Id;
        var detail = selectedId.HasValue
            ? await _supportChatService.GetAdminConversationDetailAsync(selectedId.Value, markRead: true, cancellationToken)
            : null;

        if (selectedId.HasValue && detail is not null)
        {
            // Refresh summary list after marking the selected thread read.
            conversations = await _supportChatService.GetAdminConversationsAsync(cancellationToken);
        }

        ViewBag.Conversations = conversations;
        ViewBag.SelectedConversation = detail;
        return View();
    }
}

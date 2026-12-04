using Microsoft.EntityFrameworkCore;
using TechRental.Web.Data;
using TechRental.Web.Domain;
using TechRental.Web.Domain.Entities;

namespace TechRental.Web.Modules.Chat;

public sealed record ChatMessageDto(
    int Id,
    int ConversationId,
    bool IsFromStaff,
    string SenderName,
    string Content,
    DateTime SentAtUtc,
    string SentAtDisplay);

public sealed record StaffConversationSummaryDto(
    int Id,
    string CustomerName,
    string? CustomerEmail,
    bool IsRegisteredCustomer,
    bool HasUnreadForStaff,
    DateTime LastMessageAtUtc,
    string LastMessageAtDisplay,
    string LastMessagePreview);

public sealed record CustomerOrderBriefDto(
    int Id,
    string OrderCode,
    string StatusText,
    string DateRangeText,
    decimal TotalAmount);

public sealed record StaffConversationDetailDto(
    int Id,
    string CustomerName,
    string? CustomerEmail,
    bool IsRegisteredCustomer,
    bool HasUnreadForStaff,
    IReadOnlyList<ChatMessageDto> Messages,
    IReadOnlyList<CustomerOrderBriefDto> RecentOrders);

public sealed class SupportChatService
{
    private readonly ApplicationDbContext _db;

    public SupportChatService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<ChatConversation?> FindCustomerConversationAsync(
        string? userId,
        string? guestToken,
        bool includeMessages = true,
        CancellationToken cancellationToken = default)
    {
        IQueryable<ChatConversation> query = _db.ChatConversations.Where(c => !c.IsClosed);
        if (includeMessages)
        {
            query = query.Include(c => c.Messages.OrderBy(m => m.Id));
        }

        if (!string.IsNullOrWhiteSpace(userId))
        {
            var byUser = await query
                .Where(c => c.UserId == userId)
                .OrderByDescending(c => c.LastMessageAtUtc)
                .FirstOrDefaultAsync(cancellationToken);
            if (byUser is not null) return byUser;
        }

        if (!string.IsNullOrWhiteSpace(guestToken))
        {
            return await query
                .Where(c => c.GuestToken == guestToken)
                .OrderByDescending(c => c.LastMessageAtUtc)
                .FirstOrDefaultAsync(cancellationToken);
        }

        return null;
    }

    public async Task<(ChatConversation Conversation, ChatMessageDto Message)> SendFromCustomerAsync(
        string? userId,
        string? guestToken,
        string? guestName,
        string? guestEmail,
        string content,
        CancellationToken cancellationToken = default)
    {
        var trimmed = content.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
            throw new InvalidOperationException("Vui lòng nhập nội dung tin nhắn.");
        if (trimmed.Length > 2000)
            throw new InvalidOperationException("Tin nhắn tối đa 2000 ký tự.");

        ApplicationUser? customer = null;
        if (!string.IsNullOrWhiteSpace(userId))
        {
            customer = await _db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);
        }

        var conversation = await FindCustomerConversationAsync(userId, guestToken, includeMessages: false, cancellationToken);
        var nowUtc = DateTime.UtcNow;

        if (conversation is null)
        {
            var resolvedName = customer?.FullName?.Trim();
            if (string.IsNullOrWhiteSpace(resolvedName))
            {
                resolvedName = guestName?.Trim();
            }
            if (string.IsNullOrWhiteSpace(resolvedName))
            {
                throw new InvalidOperationException("Vui lòng nhập tên của bạn trước khi nhắn cho nhân viên.");
            }

            var resolvedEmail = customer?.Email ?? (string.IsNullOrWhiteSpace(guestEmail) ? null : guestEmail.Trim());
            var tokenToUse = customer is null
                ? (string.IsNullOrWhiteSpace(guestToken) ? Guid.NewGuid().ToString("N") : guestToken)
                : guestToken;

            conversation = new ChatConversation
            {
                UserId = customer?.Id,
                GuestToken = tokenToUse,
                CustomerName = resolvedName.Length > 150 ? resolvedName[..150] : resolvedName,
                CustomerEmail = resolvedEmail is { Length: > 150 } ? resolvedEmail[..150] : resolvedEmail,
                HasUnreadForStaff = true,
                HasUnreadForCustomer = false,
                CreatedAtUtc = nowUtc,
                LastMessageAtUtc = nowUtc
            };
            _db.ChatConversations.Add(conversation);
            await _db.SaveChangesAsync(cancellationToken);
        }
        else if (customer is not null && conversation.UserId is null)
        {
            conversation.UserId = customer.Id;
            conversation.CustomerName = customer.FullName;
            conversation.CustomerEmail = customer.Email;
        }

        var message = new ChatMessage
        {
            ConversationId = conversation.Id,
            IsFromStaff = false,
            SenderUserId = customer?.Id,
            SenderName = conversation.CustomerName,
            Content = trimmed,
            SentAtUtc = nowUtc
        };
        conversation.HasUnreadForStaff = true;
        conversation.HasUnreadForCustomer = false;
        conversation.LastMessageAtUtc = nowUtc;

        _db.ChatMessages.Add(message);
        await _db.SaveChangesAsync(cancellationToken);
        return (conversation, ToDto(message));
    }

    public async Task<ChatMessageDto> SendFromStaffAsync(
        int conversationId,
        string staffUserId,
        string staffName,
        string content,
        CancellationToken cancellationToken = default)
    {
        var trimmed = content.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
            throw new InvalidOperationException("Vui lòng nhập nội dung phản hồi.");
        if (trimmed.Length > 2000)
            throw new InvalidOperationException("Tin nhắn tối đa 2000 ký tự.");

        var conversation = await _db.ChatConversations.SingleOrDefaultAsync(c => c.Id == conversationId, cancellationToken)
            ?? throw new KeyNotFoundException("Không tìm thấy cuộc trò chuyện.");

        var nowUtc = DateTime.UtcNow;
        var message = new ChatMessage
        {
            ConversationId = conversationId,
            IsFromStaff = true,
            SenderUserId = staffUserId,
            SenderName = "Nhân viên",
            Content = trimmed,
            SentAtUtc = nowUtc
        };
        conversation.HasUnreadForStaff = false;
        conversation.HasUnreadForCustomer = true;
        conversation.LastMessageAtUtc = nowUtc;

        _db.ChatMessages.Add(message);
        await _db.SaveChangesAsync(cancellationToken);
        return ToDto(message);
    }

    public async Task MarkReadByCustomerAsync(int conversationId, CancellationToken cancellationToken = default)
    {
        var conversation = await _db.ChatConversations.SingleOrDefaultAsync(c => c.Id == conversationId, cancellationToken);
        if (conversation is not null && conversation.HasUnreadForCustomer)
        {
            conversation.HasUnreadForCustomer = false;
            await _db.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task LeaveConversationAsync(
        string? userId,
        string? guestToken,
        CancellationToken cancellationToken = default)
    {
        var conversation = await FindCustomerConversationAsync(userId, guestToken, includeMessages: false, cancellationToken);
        if (conversation is null) return;

        conversation.IsClosed = true;
        conversation.HasUnreadForCustomer = false;
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<StaffConversationSummaryDto>> GetAdminConversationsAsync(CancellationToken cancellationToken = default)
    {
        var items = await _db.ChatConversations.AsNoTracking()
            .Select(c => new
            {
                c.Id,
                c.CustomerName,
                c.CustomerEmail,
                IsRegistered = c.UserId != null,
                c.HasUnreadForStaff,
                c.LastMessageAtUtc,
                LastMessage = c.Messages.OrderByDescending(m => m.Id).Select(m => m.Content).FirstOrDefault()
            })
            .OrderByDescending(c => c.HasUnreadForStaff)
            .ThenByDescending(c => c.LastMessageAtUtc)
            .Take(50)
            .ToListAsync(cancellationToken);

        return items.Select(c =>
        {
            var preview = string.IsNullOrWhiteSpace(c.LastMessage)
                ? "Chưa có tin nhắn"
                : c.LastMessage.Length > 60 ? c.LastMessage[..60] + "…" : c.LastMessage;
            return new StaffConversationSummaryDto(
                c.Id,
                c.CustomerName,
                c.CustomerEmail,
                c.IsRegistered,
                c.HasUnreadForStaff,
                c.LastMessageAtUtc,
                VietnamClock.FromUtc(c.LastMessageAtUtc).ToString("HH:mm dd/MM"),
                preview);
        }).ToList();
    }

    public async Task<StaffConversationDetailDto?> GetAdminConversationDetailAsync(
        int conversationId,
        bool markRead,
        CancellationToken cancellationToken = default)
    {
        var conversation = await _db.ChatConversations
            .Include(c => c.Messages.OrderBy(m => m.Id))
            .SingleOrDefaultAsync(c => c.Id == conversationId, cancellationToken);
        if (conversation is null) return null;

        if (markRead && conversation.HasUnreadForStaff)
        {
            conversation.HasUnreadForStaff = false;
            await _db.SaveChangesAsync(cancellationToken);
        }

        var recentOrders = string.IsNullOrWhiteSpace(conversation.UserId)
            ? new List<CustomerOrderBriefDto>()
            : await _db.RentalOrders.AsNoTracking()
                .Where(o => o.UserId == conversation.UserId)
                .OrderByDescending(o => o.CreatedAtUtc)
                .Take(3)
                .Select(o => new CustomerOrderBriefDto(
                    o.Id,
                    o.OrderCode,
                    o.Status.ToString(),
                    $"{o.StartDate:dd/MM/yyyy} – {o.EndDate:dd/MM/yyyy}",
                    o.TotalAmount))
                .ToListAsync(cancellationToken);

        return new StaffConversationDetailDto(
            conversation.Id,
            conversation.CustomerName,
            conversation.CustomerEmail,
            conversation.UserId != null,
            conversation.HasUnreadForStaff,
            conversation.Messages.Select(ToDto).ToList(),
            recentOrders);
    }

    public async Task<bool> CanAccessConversationAsync(
        int conversationId,
        bool isStaffOrAdmin,
        string? userId,
        string? guestToken,
        CancellationToken cancellationToken = default)
    {
        if (isStaffOrAdmin) return true;

        var conv = await _db.ChatConversations.AsNoTracking()
            .Where(c => c.Id == conversationId)
            .Select(c => new { c.UserId, c.GuestToken })
            .SingleOrDefaultAsync(cancellationToken);
        if (conv is null) return false;

        if (!string.IsNullOrWhiteSpace(userId) && string.Equals(conv.UserId, userId, StringComparison.Ordinal))
            return true;

        if (!string.IsNullOrWhiteSpace(guestToken) && string.Equals(conv.GuestToken, guestToken, StringComparison.Ordinal))
            return true;

        return false;
    }

    public static ChatMessageDto ToDto(ChatMessage m) => new(
        m.Id,
        m.ConversationId,
        m.IsFromStaff,
        m.IsFromStaff ? "Nhân viên" : m.SenderName,
        m.Content,
        m.SentAtUtc,
        VietnamClock.FromUtc(m.SentAtUtc).ToString("HH:mm dd/MM"));
}

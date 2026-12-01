using System.Text.Encodings.Web;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using TechRental.Web.Domain.Entities;

namespace TechRental.Web.Modules.Operations;

public sealed class EmailNotifyService
{
    private readonly SmtpOptions _options;
    private readonly ILogger<EmailNotifyService> _logger;

    public EmailNotifyService(IOptions<SmtpOptions> options, ILogger<EmailNotifyService> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public Task<bool> SendOrderConfirmationAsync(ApplicationUser user, RentalOrder order, CancellationToken cancellationToken = default)
    {
        var subject = $"TechRental đã nhận đơn {order.OrderCode}";
        var html = $"<h2>TechRental đã nhận đơn thuê của bạn</h2><p>Xin chào {HtmlEncoder.Default.Encode(user.FullName)},</p><p>Mã đơn <strong>{HtmlEncoder.Default.Encode(order.OrderCode)}</strong> đang chờ cửa hàng xác nhận.</p><p>Thời gian thuê: {order.StartDate:dd/MM/yyyy} – {order.EndDate:dd/MM/yyyy}.</p><p>Tiền thuê dự kiến: {order.TotalAmount:N0}đ.</p><p>Đăng nhập tài khoản TechRental để theo dõi trạng thái đơn.</p>";
        return SendAsync(user.Email, subject, html, cancellationToken);
    }

    public Task<bool> SendReturnReminderAsync(ApplicationUser user, RentalOrder order, CancellationToken cancellationToken = default)
    {
        var subject = $"Nhắc lịch trả thiết bị đơn {order.OrderCode}";
        var html = $"<h2>Nhắc lịch trả thiết bị</h2><p>Xin chào {HtmlEncoder.Default.Encode(user.FullName)},</p><p>Đơn <strong>{HtmlEncoder.Default.Encode(order.OrderCode)}</strong> cần được trả vào ngày {order.EndDate:dd/MM/yyyy}.</p><p>Vui lòng mang đầy đủ thiết bị và phụ kiện theo checklist bàn giao.</p>";
        return SendAsync(user.Email, subject, html, cancellationToken);
    }

    public Task<bool> SendPasswordResetAsync(ApplicationUser user, string resetUrl, CancellationToken cancellationToken = default)
    {
        var html = $"<h2>Đặt lại mật khẩu TechRental</h2><p>Xin chào {HtmlEncoder.Default.Encode(user.FullName)},</p><p>Nhấn liên kết bên dưới để tạo mật khẩu mới. Liên kết chỉ dùng một lần và sẽ hết hạn theo cấu hình Identity.</p><p><a href=\"{HtmlEncoder.Default.Encode(resetUrl)}\">Đặt lại mật khẩu</a></p><p>Nếu bạn không yêu cầu, hãy bỏ qua email này.</p>";
        return SendAsync(user.Email, "Đặt lại mật khẩu TechRental", html, cancellationToken);
    }

    private async Task<bool> SendAsync(string? recipient, string subject, string html, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(recipient) || string.IsNullOrWhiteSpace(_options.Host) || string.IsNullOrWhiteSpace(_options.FromEmail))
        {
            _logger.LogInformation("SMTP is not configured; skipped email notification {Subject}.", subject);
            return false;
        }

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(_options.FromName, _options.FromEmail));
        message.To.Add(MailboxAddress.Parse(recipient));
        message.Subject = subject;
        message.Body = new BodyBuilder { HtmlBody = html }.ToMessageBody();

        try
        {
            using var client = new SmtpClient();
            var secureSocket = _options.UseSsl ? SecureSocketOptions.StartTls : SecureSocketOptions.None;
            await client.ConnectAsync(_options.Host, _options.Port, secureSocket, cancellationToken);
            if (!string.IsNullOrWhiteSpace(_options.UserName))
                await client.AuthenticateAsync(_options.UserName, _options.Password, cancellationToken);
            await client.SendAsync(message, cancellationToken);
            await client.DisconnectAsync(true, cancellationToken);
            return true;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(exception, "Failed to send TechRental email {Subject} to {Recipient}.", subject, recipient);
            return false;
        }
    }
}

using System.Text;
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

    public Task<bool> SendOrderApprovedAsync(ApplicationUser user, RentalOrder order, byte[] contractPdf, CancellationToken cancellationToken = default)
    {
        var html = $"<h2>Đơn thuê đã được xác nhận</h2><p>Xin chào {HtmlEncoder.Default.Encode(user.FullName)},</p><p>Đơn <strong>{HtmlEncoder.Default.Encode(order.OrderCode)}</strong> đã được cửa hàng xác nhận thanh toán và duyệt thuê.</p><p>Thời gian thuê: {order.StartDate:dd/MM/yyyy} – {order.EndDate:dd/MM/yyyy}.</p><p>Hợp đồng thuê khổ A4 được đính kèm email này. Vui lòng lưu lại để đối chiếu khi nhận và trả thiết bị.</p>";
        return SendAsync(user.Email, $"Đơn thuê {order.OrderCode} đã được xác nhận", html, cancellationToken, contractPdf, $"Hop-dong-{order.OrderCode}.pdf");
    }

    public Task<bool> SendOrderRejectedAsync(ApplicationUser user, RentalOrder order, CancellationToken cancellationToken = default)
    {
        var html = $"<h2>Đơn thuê chưa được chấp nhận</h2><p>Xin chào {HtmlEncoder.Default.Encode(user.FullName)},</p><p>Rất tiếc, đơn <strong>{HtmlEncoder.Default.Encode(order.OrderCode)}</strong> cho thời gian {order.StartDate:dd/MM/yyyy} – {order.EndDate:dd/MM/yyyy} đã bị từ chối bởi cửa hàng.</p><p>Vui lòng đăng nhập TechRental để xem trạng thái và thông tin hoàn tiền (nếu đơn đã thanh toán), hoặc liên hệ cửa hàng để được hỗ trợ.</p>";
        return SendAsync(user.Email, $"Thông báo kết quả đơn thuê {order.OrderCode}", html, cancellationToken);
    }

    public Task<bool> SendOrderExpiredAsync(ApplicationUser user, RentalOrder order, int timeoutMinutes, CancellationToken cancellationToken = default)
    {
        var html = $"<h2>Đơn thuê đã tự động hủy do quá hạn thanh toán</h2><p>Xin chào {HtmlEncoder.Default.Encode(user.FullName)},</p><p>Đơn <strong>{HtmlEncoder.Default.Encode(order.OrderCode)}</strong> (thuê từ {order.StartDate:dd/MM/yyyy} đến {order.EndDate:dd/MM/yyyy}) chưa hoàn tất thanh toán trong vòng <strong>{timeoutMinutes} phút</strong> kể từ lúc tạo đơn nên hệ thống đã tự động hủy và giải phóng lịch thiết bị.</p><p>Nếu bạn vẫn có nhu cầu thuê, vui lòng đăng nhập TechRental để đặt lại lịch mới.</p>";
        return SendAsync(user.Email, $"Đơn thuê {order.OrderCode} đã tự động hủy do quá {timeoutMinutes} phút chưa thanh toán", html, cancellationToken);
    }

    public Task<bool> SendReturnReminderAsync(ApplicationUser user, RentalOrder order, CancellationToken cancellationToken = default) =>
        SendReturnReminderAsync(user, order, null, cancellationToken);

    public Task<bool> SendReturnReminderAsync(ApplicationUser user, RentalOrder order, RentalPolicyOptions? policy, CancellationToken cancellationToken = default)
    {
        var subject = $"Nhắc lịch trả thiết bị đơn {order.OrderCode}";
        var feeNote = policy is not null && order.Details.Count > 0
            ? BuildLateFeeTableHtml(order, policy)
            : "<p>Lưu ý: trả thiết bị quá hạn sẽ phát sinh phí trễ hạn theo từng ngày giữ máy.</p>";
        var html = $"<h2>Nhắc lịch trả thiết bị (còn 1 ngày)</h2><p>Xin chào {HtmlEncoder.Default.Encode(user.FullName)},</p><p>Đơn <strong>{HtmlEncoder.Default.Encode(order.OrderCode)}</strong> sẽ đến hạn trả vào ngày <strong>{order.EndDate:dd/MM/yyyy}</strong>.</p><p>Vui lòng mang đầy đủ thiết bị và phụ kiện theo checklist bàn giao. Nếu cần thuê thêm, hãy gửi yêu cầu gia hạn trên hệ thống trước khi hết hạn.</p>{feeNote}";
        return SendAsync(user.Email, subject, html, cancellationToken);
    }

    public Task<bool> SendDueTodayWarningAsync(ApplicationUser user, RentalOrder order, RentalPolicyOptions policy, CancellationToken cancellationToken = default)
    {
        var subject = $"Cảnh báo đến hạn trả thiết bị hôm nay · Đơn {order.OrderCode}";
        var feeTable = BuildLateFeeTableHtml(order, policy);
        var html = $"<h2 style=\"color:#b45309;\">Cảnh báo: Hôm nay là hạn trả thiết bị</h2><p>Xin chào {HtmlEncoder.Default.Encode(user.FullName)},</p><p>Đơn <strong>{HtmlEncoder.Default.Encode(order.OrderCode)}</strong> đến hạn trả vào hôm nay (<strong>{order.EndDate:dd/MM/yyyy}</strong>) nhưng hệ thống ghi nhận bạn chưa hoàn trả thiết bị.</p><p>Vui lòng sắp xếp trả thiết bị trong ngày hôm nay để tránh phát sinh phí phạt trả muộn.</p>{feeTable}";
        return SendAsync(user.Email, subject, html, cancellationToken);
    }

    public Task<bool> SendOverdueWarningAsync(ApplicationUser user, RentalOrder order, RentalPolicyOptions policy, int lateDays, CancellationToken cancellationToken = default)
    {
        var dailyFee = policy.CalculateDailyLateFee(order.Details);
        var estimatedLateFee = Math.Max(1, lateDays) * dailyFee;
        var subject = $"Cảnh báo quá hạn {lateDays} ngày · Đơn {order.OrderCode}";
        var feeTable = BuildLateFeeTableHtml(order, policy);
        var html = $"<h2 style=\"color:#b91c1c;\">Cảnh báo đơn thuê đã quá hạn {lateDays} ngày</h2><p>Xin chào {HtmlEncoder.Default.Encode(user.FullName)},</p><p>Đơn <strong>{HtmlEncoder.Default.Encode(order.OrderCode)}</strong> có hạn trả là <strong>{order.EndDate:dd/MM/yyyy}</strong> và hiện đã quá hạn <strong>{lateDays} ngày</strong>.</p><p><strong>Tổng phí phạt trễ tạm tính đến hôm nay: {estimatedLateFee:N0}đ</strong> (tăng thêm {dailyFee:N0}đ cho mỗi ngày trả muộn tiếp theo).</p><p>Vui lòng hoàn trả thiết bị và phụ kiện tại cửa hàng ngay hoặc liên hệ cửa hàng để xử lý.</p>{feeTable}";
        return SendAsync(user.Email, subject, html, cancellationToken);
    }

    private static string BuildLateFeeTableHtml(RentalOrder order, RentalPolicyOptions policy)
    {
        if (order.Details.Count == 0)
        {
            return $"<p>Mức phí phạt trễ hạn tối thiểu là <strong>{policy.LateFeePerProductPerDay:N0}đ/thiết bị/ngày</strong>.</p>";
        }
        var totalDailyFee = policy.CalculateDailyLateFee(order.Details);
        var rows = new StringBuilder();
        foreach (var detail in order.Details)
        {
            var productName = HtmlEncoder.Default.Encode(detail.Product?.Name ?? $"Thiết bị #{detail.ProductId}");
            var dailyFee = policy.CalculateDailyLateFee(detail);
            rows.Append($"<tr><td style=\"padding:6px 10px;border:1px solid #dbe4ea;\">{productName}</td><td style=\"padding:6px 10px;border:1px solid #dbe4ea;text-align:center;\">{detail.Quantity}</td><td style=\"padding:6px 10px;border:1px solid #dbe4ea;text-align:right;\">{detail.UnitPricePerDay:N0}đ</td><td style=\"padding:6px 10px;border:1px solid #dbe4ea;text-align:right;\"><strong>{dailyFee:N0}đ/ngày</strong></td></tr>");
        }
        return $"<p><strong>Bảng phí phạt trả muộn (150% giá thuê/ngày, tối thiểu {policy.LateFeePerProductPerDay:N0}đ/máy/ngày):</strong></p>"
            + "<table style=\"border-collapse:collapse;width:100%;max-width:620px;margin:8px 0;font-size:14px;\">"
            + "<thead><tr style=\"background:#f4f7fa;\"><th style=\"padding:6px 10px;border:1px solid #dbe4ea;text-align:left;\">Thiết bị</th><th style=\"padding:6px 10px;border:1px solid #dbe4ea;\">SL</th><th style=\"padding:6px 10px;border:1px solid #dbe4ea;text-align:right;\">Giá thuê/ngày</th><th style=\"padding:6px 10px;border:1px solid #dbe4ea;text-align:right;\">Phí phạt mỗi ngày</th></tr></thead>"
            + $"<tbody>{rows}</tbody>"
            + $"<tfoot><tr style=\"background:#fff7ed;\"><td colspan=\"3\" style=\"padding:6px 10px;border:1px solid #dbe4ea;\"><strong>Tổng phí phạt cho mỗi ngày trả muộn</strong></td><td style=\"padding:6px 10px;border:1px solid #dbe4ea;text-align:right;color:#b91c1c;\"><strong>{totalDailyFee:N0}đ/ngày</strong></td></tr></tfoot></table>"
            + $"<p style=\"color:#475569;font-size:13px;\">Ví dụ lũy tiến: Trễ 1 ngày: <strong>{totalDailyFee:N0}đ</strong> · Trễ 2 ngày: <strong>{totalDailyFee * 2:N0}đ</strong> · Trễ 3 ngày: <strong>{totalDailyFee * 3:N0}đ</strong>.</p>";
    }

    public Task<bool> SendPasswordResetAsync(ApplicationUser user, string resetUrl, CancellationToken cancellationToken = default)
    {
        var html = $"<h2>Đặt lại mật khẩu TechRental</h2><p>Xin chào {HtmlEncoder.Default.Encode(user.FullName)},</p><p>Nhấn liên kết bên dưới để tạo mật khẩu mới. Liên kết chỉ dùng một lần và sẽ hết hạn theo cấu hình Identity.</p><p><a href=\"{HtmlEncoder.Default.Encode(resetUrl)}\">Đặt lại mật khẩu</a></p><p>Nếu bạn không yêu cầu, hãy bỏ qua email này.</p>";
        return SendAsync(user.Email, "Đặt lại mật khẩu TechRental", html, cancellationToken);
    }

    private async Task<bool> SendAsync(string? recipient, string subject, string html, CancellationToken cancellationToken, byte[]? attachment = null, string? attachmentName = null)
    {
        if (string.IsNullOrWhiteSpace(recipient) || string.IsNullOrWhiteSpace(_options.Host) || string.IsNullOrWhiteSpace(_options.FromEmail))
        {
            _logger.LogInformation("SMTP is not configured; skipped email notification {Subject}.", subject);
            return false;
        }

        try
        {
            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(_options.FromName, _options.FromEmail));
            message.To.Add(MailboxAddress.Parse(recipient));
            message.Subject = subject;
            var body = new BodyBuilder { HtmlBody = html };
            if (attachment is { Length: > 0 } && !string.IsNullOrWhiteSpace(attachmentName))
                body.Attachments.Add(attachmentName, attachment, ContentType.Parse("application/pdf"));
            message.Body = body.ToMessageBody();

            using var client = new SmtpClient { Timeout = 15_000 };
            var secureSocket = !_options.UseSsl
                ? SecureSocketOptions.None
                : _options.Port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;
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

using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TechRental.Web.Data;
using TechRental.Web.Domain.Enums;

namespace TechRental.Web.Modules.Payment;

public sealed class VnPayService
{
    private readonly ApplicationDbContext _db;
    private readonly VnPayOptions _options;

    public VnPayService(ApplicationDbContext db, IOptions<VnPayOptions> options)
    {
        _db = db;
        _options = options.Value;
    }

    public async Task<string> CreatePaymentUrlAsync(int orderId, string userId, HttpRequest request, CancellationToken cancellationToken = default)
        => await CreatePaymentUrlAsync(await _db.PaymentTransactions.Where(item => item.RentalOrderId == orderId && item.Type == PaymentType.RentalAndDeposit && item.Method == PaymentMethod.VNPay && item.Status == PaymentStatus.Pending).Select(item => item.Id).FirstOrDefaultAsync(cancellationToken), userId, request, null, cancellationToken);

    public async Task<string> CreatePaymentUrlAsync(int paymentId, string userId, HttpRequest request, string? bankCode, CancellationToken cancellationToken = default)
    {
        EnsureConfigured();
        var payment = await _db.PaymentTransactions.Include(item => item.RentalOrder)
            .SingleOrDefaultAsync(item => item.Id == paymentId && item.RentalOrder.UserId == userId
                && (item.Method == PaymentMethod.VNPay || item.Method == PaymentMethod.Visa) && item.Status == PaymentStatus.Pending, cancellationToken)
            ?? throw new InvalidOperationException("Không tìm thấy khoản thanh toán đang chờ cho đơn này.");
        if (payment.Amount <= 0) throw new InvalidOperationException("Số tiền thanh toán không hợp lệ.");

        payment.MerchantReference = $"TR{payment.Id:D10}{Guid.NewGuid():N}"[..28];
        await _db.SaveChangesAsync(cancellationToken);

        var now = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7));
        var expire = now.AddMinutes(Math.Clamp(_options.ExpireMinutes, 5, 30));
        var remoteIp = request.HttpContext.Connection.RemoteIpAddress;
        var ipAddress = remoteIp?.IsIPv4MappedToIPv6 == true ? remoteIp.MapToIPv4().ToString() : remoteIp?.ToString() ?? "127.0.0.1";
        if (ipAddress == "::1") ipAddress = "127.0.0.1";
        var values = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["vnp_Version"] = "2.1.0",
            ["vnp_Command"] = "pay",
            ["vnp_TmnCode"] = _options.TmnCode.Trim(),
            ["vnp_Amount"] = checked((long)decimal.Round(payment.Amount * 100m, 0, MidpointRounding.AwayFromZero)).ToString(CultureInfo.InvariantCulture),
            ["vnp_CurrCode"] = "VND",
            ["vnp_TxnRef"] = payment.MerchantReference,
            ["vnp_OrderInfo"] = $"Thanh toan don {payment.RentalOrder.OrderCode}",
            ["vnp_OrderType"] = "other",
            ["vnp_Locale"] = "vn",
            ["vnp_ReturnUrl"] = BuildReturnUrl(request),
            ["vnp_IpAddr"] = ipAddress,
            ["vnp_CreateDate"] = now.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture),
            ["vnp_ExpireDate"] = expire.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture)
        };
        if (!string.IsNullOrWhiteSpace(bankCode)) values["vnp_BankCode"] = bankCode;

        var hashData = string.Join("&", values.Select(pair => $"{WebUtility.UrlEncode(pair.Key)}={WebUtility.UrlEncode(pair.Value)}"));
        var signature = HmacSha512(_options.HashSecret, hashData);
        var query = hashData;
        return $"{_options.BaseUrl}?{query}&vnp_SecureHash={signature}";
    }

    private string BuildReturnUrl(HttpRequest request)
    {
        var isLoopback = string.Equals(request.Host.Host, "localhost", StringComparison.OrdinalIgnoreCase)
            || request.Host.Host is "127.0.0.1" or "::1";
        var baseUrl = isLoopback || string.IsNullOrWhiteSpace(_options.PublicBaseUrl)
            ? $"{request.Scheme}://{request.Host}"
            : _options.PublicBaseUrl.TrimEnd('/');
        return $"{baseUrl}{_options.ReturnPath}";
    }

    public async Task<VnPayCallbackResult> ProcessCallbackAsync(IQueryCollection query, CancellationToken cancellationToken = default)
    {
        EnsureConfigured();
        var providedHash = query["vnp_SecureHash"].ToString();
        var values = query.Where(pair => pair.Key.StartsWith("vnp_", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(pair.Key, "vnp_SecureHash", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(pair.Key, "vnp_SecureHashType", StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrEmpty(pair.Value.ToString()))
            .ToDictionary(pair => pair.Key, pair => pair.Value.ToString(), StringComparer.Ordinal);
        var hashData = string.Join("&", values.OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => $"{WebUtility.UrlEncode(pair.Key)}={WebUtility.UrlEncode(pair.Value)}"));
        var expectedHash = HmacSha512(_options.HashSecret, hashData);
        if (!FixedTimeEquals(providedHash, expectedHash)
            || !string.Equals(query["vnp_TmnCode"].ToString(), _options.TmnCode.Trim(), StringComparison.Ordinal))
        {
            return new VnPayCallbackResult { IsValid = false, ResponseCode = "97", Message = "Invalid signature" };
        }

        var txnRef = query["vnp_TxnRef"].ToString();
        var payment = await _db.PaymentTransactions.Include(item => item.RentalOrder)
            .SingleOrDefaultAsync(item => item.MerchantReference == txnRef, cancellationToken);
        if (payment is null || payment.Method is not (PaymentMethod.VNPay or PaymentMethod.Visa))
            return new VnPayCallbackResult { IsValid = true, ResponseCode = "01", Message = "Order not found" };

        var isExtension = payment.Type == PaymentType.Extension;
        var amountValid = long.TryParse(query["vnp_Amount"], NumberStyles.None, CultureInfo.InvariantCulture, out var amount)
            && amount == checked((long)decimal.Round(payment.Amount * 100m, 0, MidpointRounding.AwayFromZero));
        if (!amountValid)
            return new VnPayCallbackResult { IsValid = true, IsExtensionPayment = isExtension, OrderId = payment.RentalOrderId, PaymentId = payment.Id, ResponseCode = "04", Message = "Invalid amount" };

        if (payment.Status == PaymentStatus.Succeeded)
            return new VnPayCallbackResult { IsValid = true, IsPaid = true, AlreadyProcessed = true, IsExtensionPayment = isExtension, OrderId = payment.RentalOrderId, PaymentId = payment.Id, ResponseCode = "00", Message = "Confirm Success" };

        if (payment.Status != PaymentStatus.Pending || payment.RentalOrder.Status == OrderStatus.Cancelled)
            return new VnPayCallbackResult { IsValid = true, IsExtensionPayment = isExtension, OrderId = payment.RentalOrderId, PaymentId = payment.Id, ResponseCode = "02", Message = "Order already processed" };

        var paid = query["vnp_ResponseCode"] == "00" && query["vnp_TransactionStatus"] == "00";
        payment.Status = paid ? PaymentStatus.Succeeded : PaymentStatus.Failed;
        payment.ProviderTransactionCode = query["vnp_TransactionNo"].ToString();
        payment.CompletedAtUtc = DateTime.UtcNow;
        if (paid && payment.Type == PaymentType.RentalAndDeposit && payment.RentalOrder.Status == OrderStatus.Pending)
        {
            payment.RentalOrder.Status = OrderStatus.Confirmed;
        }
        await _db.SaveChangesAsync(cancellationToken);
        return new VnPayCallbackResult
        {
            IsValid = true,
            IsPaid = paid,
            IsExtensionPayment = isExtension,
            OrderId = payment.RentalOrderId,
            PaymentId = payment.Id,
            ResponseCode = "00",
            Message = paid ? "Confirm Success" : "Payment not successful"
        };
    }

    private void EnsureConfigured()
    {
        if (string.IsNullOrWhiteSpace(_options.TmnCode) || string.IsNullOrWhiteSpace(_options.HashSecret))
            throw new InvalidOperationException("Hãy cấu hình VnPay:TmnCode và VnPay:HashSecret trong User Secrets hoặc biến môi trường trước khi thanh toán.");
    }

    private static string HmacSha512(string key, string data)
    {
        var hash = HMACSHA512.HashData(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(data));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static bool FixedTimeEquals(string left, string right)
    {
        if (left.Length != right.Length) return false;
        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(left), Encoding.UTF8.GetBytes(right));
    }
}

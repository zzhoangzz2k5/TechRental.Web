using System.Globalization;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TechRental.Web.Data;
using TechRental.Web.Domain.Enums;

namespace TechRental.Web.Modules.Payment;

public sealed class MomoService
{
    private readonly ApplicationDbContext _db;
    private readonly HttpClient _http;
    private readonly MomoOptions _options;

    public MomoService(ApplicationDbContext db, HttpClient http, IOptions<MomoOptions> options)
    {
        _db = db;
        _http = http;
        _options = options.Value;
    }

    public string BuildCallbackUrl(HttpRequest request, bool ipn = false)
    {
        var isLoopback = string.Equals(request.Host.Host, "localhost", StringComparison.OrdinalIgnoreCase)
            || request.Host.Host is "127.0.0.1" or "::1";
        var baseUrl = (!ipn && isLoopback) || string.IsNullOrWhiteSpace(_options.PublicBaseUrl)
            ? $"{request.Scheme}://{request.Host}"
            : _options.PublicBaseUrl.TrimEnd('/');
        return $"{baseUrl}{(ipn ? _options.IpnPath : _options.ReturnPath)}";
    }

    public async Task<string> CreatePaymentUrlAsync(int paymentId, string userId, string returnUrl, string ipnUrl, CancellationToken cancellationToken)
    {
        EnsureConfigured();
        var payment = await _db.PaymentTransactions.Include(p => p.RentalOrder)
            .SingleOrDefaultAsync(p => p.Id == paymentId && p.RentalOrder.UserId == userId && p.Method == PaymentMethod.MoMo && p.Status == PaymentStatus.Pending, cancellationToken)
            ?? throw new InvalidOperationException("Không tìm thấy khoản thanh toán MoMo đang chờ.");
        if (payment.Amount < 1000 || payment.Amount > 50_000_000) throw new InvalidOperationException("MoMo chỉ hỗ trợ giao dịch từ 1.000 đến 50.000.000đ.");

        var orderReference = $"TR{payment.Id:D10}{Guid.NewGuid():N}"[..40];
        var requestId = $"R{payment.Id:D8}{Guid.NewGuid():N}"[..40];
        var amount = decimal.ToInt64(decimal.Round(payment.Amount, 0, MidpointRounding.AwayFromZero));
        const string requestType = "captureWallet";
        const string extraData = "";
        var orderInfo = payment.Type == PaymentType.Extension
            ? $"TechRental gia han {payment.RentalOrder.OrderCode}"
            : $"TechRental thanh toan {payment.RentalOrder.OrderCode}";
        var raw = $"accessKey={_options.AccessKey}&amount={amount.ToString(CultureInfo.InvariantCulture)}&extraData={extraData}&ipnUrl={ipnUrl}&orderId={orderReference}&orderInfo={orderInfo}&partnerCode={_options.PartnerCode}&redirectUrl={returnUrl}&requestId={requestId}&requestType={requestType}";
        var payload = new MomoCreateRequest
        {
            PartnerCode = _options.PartnerCode, RequestId = requestId, OrderId = orderReference,
            Amount = amount, OrderInfo = orderInfo, RedirectUrl = returnUrl, IpnUrl = ipnUrl,
            RequestType = requestType, ExtraData = extraData, Lang = "vi", Signature = Sign(raw)
        };
        MomoCreateResponse? result;
        string? reasonPhrase;
        bool isSuccessStatusCode;
        try
        {
            using var response = await _http.PostAsJsonAsync(_options.ApiUrl, payload, cancellationToken);
            isSuccessStatusCode = response.IsSuccessStatusCode;
            reasonPhrase = response.ReasonPhrase;
            result = await response.Content.ReadFromJsonAsync<MomoCreateResponse>(cancellationToken: cancellationToken);
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            throw new InvalidOperationException($"Không kết nối được cổng MoMo: {exception.Message}");
        }
        if (!isSuccessStatusCode || result is null || result.ResultCode != 0 || string.IsNullOrWhiteSpace(result.PayUrl))
            throw new InvalidOperationException($"Không tạo được liên kết MoMo: {result?.Message ?? reasonPhrase ?? "lỗi kết nối"}.");

        payment.MerchantReference = orderReference;
        await _db.SaveChangesAsync(cancellationToken);
        return result.PayUrl;
    }

    public async Task<bool> ProcessIpnAsync(MomoNotification notification, CancellationToken cancellationToken)
    {
        EnsureConfigured();
        var raw = $"accessKey={_options.AccessKey}&amount={notification.Amount.ToString(CultureInfo.InvariantCulture)}&extraData={notification.ExtraData}&message={notification.Message}&orderId={notification.OrderId}&orderInfo={notification.OrderInfo}&orderType={notification.OrderType}&partnerCode={notification.PartnerCode}&payType={notification.PayType}&requestId={notification.RequestId}&responseTime={notification.ResponseTime.ToString(CultureInfo.InvariantCulture)}&resultCode={notification.ResultCode.ToString(CultureInfo.InvariantCulture)}&transId={notification.TransId.ToString(CultureInfo.InvariantCulture)}";
        if (!FixedTimeEquals(notification.Signature, Sign(raw)) || notification.PartnerCode != _options.PartnerCode) return false;

        var payment = await _db.PaymentTransactions.Include(p => p.RentalOrder)
            .SingleOrDefaultAsync(p => p.MerchantReference == notification.OrderId, cancellationToken);
        if (payment is null || payment.Method != PaymentMethod.MoMo || notification.Amount != decimal.ToInt64(decimal.Round(payment.Amount, 0, MidpointRounding.AwayFromZero))) return false;
        if (payment.Status == PaymentStatus.Succeeded) return true;
        if (payment.Status != PaymentStatus.Pending || payment.RentalOrder.Status == OrderStatus.Cancelled) return false;
        payment.Status = notification.ResultCode == 0 ? PaymentStatus.Succeeded : PaymentStatus.Failed;
        payment.ProviderTransactionCode = notification.TransId.ToString(CultureInfo.InvariantCulture);
        payment.CompletedAtUtc = DateTime.UtcNow;
        if (payment.Status == PaymentStatus.Succeeded && payment.Type == PaymentType.RentalAndDeposit && payment.RentalOrder.Status == OrderStatus.Pending)
            payment.RentalOrder.Status = OrderStatus.Confirmed;
        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private void EnsureConfigured()
    {
        if (string.IsNullOrWhiteSpace(_options.PartnerCode) || string.IsNullOrWhiteSpace(_options.AccessKey) || string.IsNullOrWhiteSpace(_options.SecretKey))
            throw new InvalidOperationException("Hãy cấu hình Momo:PartnerCode, Momo:AccessKey và Momo:SecretKey trong User Secrets hoặc biến môi trường.");
    }

    private string Sign(string data) => Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(_options.SecretKey), Encoding.UTF8.GetBytes(data))).ToLowerInvariant();
    private static bool FixedTimeEquals(string? left, string? right) => left is not null && right is not null && left.Length == right.Length && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(left), Encoding.UTF8.GetBytes(right));

    private sealed class MomoCreateRequest
    {
        [JsonPropertyName("partnerCode")] public string PartnerCode { get; init; } = "";
        [JsonPropertyName("requestId")] public string RequestId { get; init; } = "";
        [JsonPropertyName("orderId")] public string OrderId { get; init; } = "";
        [JsonPropertyName("amount")] public long Amount { get; init; }
        [JsonPropertyName("orderInfo")] public string OrderInfo { get; init; } = "";
        [JsonPropertyName("redirectUrl")] public string RedirectUrl { get; init; } = "";
        [JsonPropertyName("ipnUrl")] public string IpnUrl { get; init; } = "";
        [JsonPropertyName("requestType")] public string RequestType { get; init; } = "";
        [JsonPropertyName("extraData")] public string ExtraData { get; init; } = "";
        [JsonPropertyName("lang")] public string Lang { get; init; } = "vi";
        [JsonPropertyName("signature")] public string Signature { get; init; } = "";
    }
    private sealed class MomoCreateResponse
    {
        [JsonPropertyName("resultCode")] public int ResultCode { get; init; }
        [JsonPropertyName("message")] public string? Message { get; init; }
        [JsonPropertyName("payUrl")] public string? PayUrl { get; init; }
    }
}

public sealed class MomoNotification
{
    [JsonPropertyName("partnerCode")] public string PartnerCode { get; init; } = "";
    [JsonPropertyName("orderId")] public string OrderId { get; init; } = "";
    [JsonPropertyName("requestId")] public string RequestId { get; init; } = "";
    [JsonPropertyName("amount")] public long Amount { get; init; }
    [JsonPropertyName("orderInfo")] public string OrderInfo { get; init; } = "";
    [JsonPropertyName("orderType")] public string OrderType { get; init; } = "";
    [JsonPropertyName("transId")] public long TransId { get; init; }
    [JsonPropertyName("resultCode")] public int ResultCode { get; init; }
    [JsonPropertyName("message")] public string Message { get; init; } = "";
    [JsonPropertyName("payType")] public string PayType { get; init; } = "";
    [JsonPropertyName("responseTime")] public long ResponseTime { get; init; }
    [JsonPropertyName("extraData")] public string ExtraData { get; init; } = "";
    [JsonPropertyName("signature")] public string Signature { get; init; } = "";
}

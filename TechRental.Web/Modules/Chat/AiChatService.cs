using System.Globalization;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TechRental.Web.Data;
using TechRental.Web.Domain;
using TechRental.Web.Domain.Entities;
using TechRental.Web.Domain.Enums;
using TechRental.Web.Modules.Operations;

namespace TechRental.Web.Modules.Chat;

public sealed class AiChatService
{
    private static readonly string[] DefaultSuggestions =
    [
        "Quy trình thuê thiết bị như thế nào?",
        "Chính sách đặt cọc 30% + CCCD là gì?",
        "Xem bảng giá thiết bị nổi bật",
        "Ưu đãi thuê dài ngày & mã giảm giá"
    ];

    private readonly ApplicationDbContext _db;
    private readonly HttpClient _httpClient;
    private readonly AiChatOptions _aiOptions;
    private readonly RentalPolicyOptions _policy;

    public AiChatService(
        ApplicationDbContext db,
        HttpClient httpClient,
        IOptions<AiChatOptions> aiOptions,
        IOptions<RentalPolicyOptions> policyOptions)
    {
        _db = db;
        _httpClient = httpClient;
        _aiOptions = aiOptions.Value;
        _policy = policyOptions.Value;
    }

    public async Task<AiChatReply> AskAsync(
        string message,
        string? userId,
        IReadOnlyList<AiChatTurn>? history,
        CancellationToken cancellationToken = default)
    {
        var cleanMessage = (message ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(cleanMessage))
        {
            return new AiChatReply(
                "Xin chào! Mình là **trợ lý AI TechRental**. Bạn muốn hỏi về thiết bị cho thuê, giá thuê, cách đặt cọc hay quy trình nhận/trả máy?",
                DefaultSuggestions,
                "builtin");
        }

        var products = await _db.Products.AsNoTracking()
            .Where(p => p.IsActive)
            .Include(p => p.Category)
            .Include(p => p.Accessories)
            .OrderBy(p => p.Category.Name)
            .ThenBy(p => p.RentalPricePerDay)
            .ToListAsync(cancellationToken);

        var nowUtc = DateTime.UtcNow;
        var activeCoupons = await _db.Coupons.AsNoTracking()
            .Where(c => c.IsActive && c.StartsAtUtc <= nowUtc && c.EndsAtUtc >= nowUtc)
            .OrderByDescending(c => c.DiscountPercent)
            .ToListAsync(cancellationToken);

        var userOrders = string.IsNullOrWhiteSpace(userId)
            ? new List<RentalOrder>()
            : await _db.RentalOrders.AsNoTracking()
                .Where(o => o.UserId == userId)
                .Include(o => o.Details).ThenInclude(d => d.Product)
                .OrderByDescending(o => o.CreatedAtUtc)
                .Take(5)
                .ToListAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(_aiOptions.GeminiApiKey))
        {
            var geminiReply = await TryAskGeminiAsync(cleanMessage, history, products, activeCoupons, userOrders, cancellationToken);
            if (!string.IsNullOrWhiteSpace(geminiReply))
            {
                return new AiChatReply(geminiReply, PickContextualSuggestions(cleanMessage), "gemini");
            }
        }

        return BuildRuleBasedReply(cleanMessage, products, activeCoupons, userOrders, !string.IsNullOrWhiteSpace(userId));
    }

    private async Task<string?> TryAskGeminiAsync(
        string message,
        IReadOnlyList<AiChatTurn>? history,
        IReadOnlyList<Product> products,
        IReadOnlyList<Coupon> coupons,
        IReadOnlyList<RentalOrder> userOrders,
        CancellationToken cancellationToken)
    {
        try
        {
            var sb = new StringBuilder();
            sb.AppendLine("Bạn là trợ lý AI chính thức của TechRental (cho thuê thiết bị công nghệ tại Việt Nam).");
            sb.AppendLine("Hãy trả lời bằng tiếng Việt tự nhiên, ngắn gọn, chính xác dựa 100% trên dữ liệu thực tế dưới đây. Không bịa sản phẩm hoặc giá không có trong danh sách.");
            sb.AppendLine("Không chèn đường dẫn URL hay ký tự /... vào câu trả lời; chỉ gọi tên mục bằng tiếng Việt tự nhiên (như Hồ sơ cá nhân, danh mục Thiết bị, Giỏ hàng, trang Thanh toán, Đơn của tôi). Khi nhắc sản phẩm, hãy ghi rõ tên kèm model, giá thuê/ngày và tiền cọc tham khảo.");
            sb.AppendLine();
            sb.AppendLine("=== QUY TRÌNH & CHÍNH SÁCH TECHRENTAL ===");
            sb.AppendLine("1. Quy trình thuê 5 bước: (1) Đăng ký/đăng nhập và cập nhật đủ SĐT + CCCD/CMND tại Hồ sơ cá nhân; (2) Chọn thiết bị, chọn ngày nhận/trả và số lượng tại danh mục Thiết bị để kiểm tra lịch trống rồi thêm vào Giỏ hàng; (3) Vào trang Thanh toán chọn hình thức đặt cọc và phương thức thanh toán; (4) Hoàn tất thanh toán khoản ban đầu trong vòng " + _policy.EffectiveUnpaidOrderTimeoutMinutes + " phút kể từ lúc đặt (quá hạn đơn tự động hủy để mở lại lịch); (5) Cửa hàng xác nhận đơn, gửi hợp đồng PDF A4 qua Gmail và bàn giao máy theo checklist phụ kiện.");
            sb.AppendLine("2. Hình thức đặt cọc: Gói 1 'Đặt cọc tiền' (trả toàn bộ tiền thuê + tiền cọc thiết bị ngay, hoàn cọc khi trả máy đủ/nguyên vẹn); Gói 2 'Giữ lịch 30% + CCCD gốc' (đóng trước 30% tiền thuê để giữ lịch, 70% tiền thuê còn lại thanh toán tại quầy khi nhận máy kèm CCCD gốc).");
            sb.AppendLine("3. Phương thức thanh toán (4 phương thức): VNPay, Visa / thẻ quốc tế (qua VNPay), Chuyển khoản VietQR, Tiền mặt tại quầy.");
            sb.AppendLine("4. Ưu đãi tự động theo số ngày: Thuê 3-6 ngày giảm 10%; thuê từ 7 ngày trở lên giảm 20% tiền thuê.");
            sb.AppendLine($"5. Gia hạn & trả trễ: Khách gửi yêu cầu gia hạn tại mục Đơn của tôi. Hệ thống tự gửi email nhắc trước hạn 1 ngày và cảnh báo vào ngày đến hạn. Phí trả muộn: {_policy.LateFeeMultiplier * 100:N0}% giá thuê/ngày (tối thiểu {_policy.LateFeePerProductPerDay:N0}đ/máy/ngày). Nếu khách cần tư vấn sâu về combo thiết bị theo kịch bản quay chụp, gợi ý chọn tab 'Chat với nhân viên'.");
            sb.AppendLine();
            sb.AppendLine("=== DANH MỤC THIẾT BỊ HIỆN CÓ ===");
            foreach (var p in products)
            {
                var avail = Math.Max(0, p.TotalQuantity - p.MaintenanceQuantity);
                var acc = p.Accessories.Count > 0 ? string.Join(", ", p.Accessories.Select(a => $"{a.Name} ×{a.Quantity}")) : "Theo tiêu chuẩn máy";
                sb.AppendLine($"- {FormatProductTitle(p)} (Nhóm: {p.Category?.Name}): Giá thuê {p.RentalPricePerDay:N0}đ/ngày, Cọc {p.DepositAmount:N0}đ, Sẵn có {avail}/{p.TotalQuantity} chiếc. Phụ kiện: {acc}. Thông số: {p.Specifications}");
            }
            sb.AppendLine();
            sb.AppendLine("=== MÃ GIẢM GIÁ ĐANG HOẠT ĐỘNG ===");
            if (coupons.Count == 0) sb.AppendLine("- Hiện chưa có mã coupon riêng, vẫn áp dụng giảm tự động 10% (3-6 ngày) và 20% (7+ ngày).");
            else foreach (var c in coupons) sb.AppendLine($"- Mã `{c.Code}`: giảm {c.DiscountPercent:0.##}% (tối đa {(c.MaximumDiscountAmount.HasValue ? $"{c.MaximumDiscountAmount.Value:N0}đ" : "không giới hạn")}), đơn tối thiểu {c.MinimumOrderAmount:N0}đ, HSD đến {VietnamClock.FromUtc(c.EndsAtUtc):dd/MM/yyyy}.");

            if (userOrders.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("=== ĐƠN GẦN ĐÂY CỦA KHÁCH ĐANG ĐĂNG NHẬP ===");
                foreach (var o in userOrders)
                {
                    var itemsText = string.Join(", ", o.Details.Select(d => $"{d.Product?.Name} ×{d.Quantity}"));
                    sb.AppendLine($"- Mã {o.OrderCode}: Trạng thái {FormatOrderStatus(o.Status)}, {o.StartDate:dd/MM/yyyy}–{o.EndDate:dd/MM/yyyy}, Tổng thuê {o.TotalAmount:N0}đ ({itemsText})");
                }
            }

            var contents = new List<object>();
            if (history is not null)
            {
                foreach (var turn in history.TakeLast(6))
                {
                    if (string.IsNullOrWhiteSpace(turn.Content)) continue;
                    var role = string.Equals(turn.Role, "model", StringComparison.OrdinalIgnoreCase) ? "model" : "user";
                    contents.Add(new { role, parts = new[] { new { text = turn.Content } } });
                }
            }
            contents.Add(new { role = "user", parts = new[] { new { text = message } } });

            var modelName = string.IsNullOrWhiteSpace(_aiOptions.GeminiModel) ? "gemini-2.5-flash" : _aiOptions.GeminiModel.Trim();
            var url = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(modelName)}:generateContent?key={Uri.EscapeDataString(_aiOptions.GeminiApiKey.Trim())}";
            var payload = new
            {
                system_instruction = new { parts = new[] { new { text = sb.ToString() } } },
                contents,
                generationConfig = new { temperature = 0.4, maxOutputTokens = 700 }
            };

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(8));
            using var response = await _httpClient.PostAsJsonAsync(url, payload, cts.Token);
            if (!response.IsSuccessStatusCode) return null;

            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cts.Token));
            if (doc.RootElement.TryGetProperty("candidates", out var candidates) && candidates.GetArrayLength() > 0)
            {
                var parts = candidates[0].GetProperty("content").GetProperty("parts");
                if (parts.GetArrayLength() > 0 && parts[0].TryGetProperty("text", out var textEl))
                {
                    return textEl.GetString()?.Trim();
                }
            }
        }
        catch
        {
            return null;
        }
        return null;
    }

    private AiChatReply BuildRuleBasedReply(
        string rawMessage,
        IReadOnlyList<Product> products,
        IReadOnlyList<Coupon> coupons,
        IReadOnlyList<RentalOrder> userOrders,
        bool isAuthenticatedCustomer)
    {
        var norm = NormalizeText(rawMessage);

        // 1. Order status lookup
        var orderCodeMatch = Regex.Match(rawMessage, @"TR\d{8,}", RegexOptions.IgnoreCase);
        if (orderCodeMatch.Success || ContainsAny(norm, "don cua toi", "kiem tra don", "tra cuu don", "trang thai don", "don hang cua toi"))
        {
            if (!isAuthenticatedCustomer)
            {
                return new AiChatReply(
                    $"Để xem trạng thái đơn thuê cụ thể của bạn, vui lòng **đăng nhập** tài khoản rồi mở mục **Đơn của tôi**.\n\nNếu bạn đã tạo đơn nhưng chưa thanh toán, nhớ hoàn tất trong **{_policy.EffectiveUnpaidOrderTimeoutMinutes} phút** để tránh đơn bị tự hủy nhé!",
                    DefaultSuggestions,
                    "builtin");
            }

            if (orderCodeMatch.Success)
            {
                var code = orderCodeMatch.Value.ToUpperInvariant();
                var matched = userOrders.FirstOrDefault(o => string.Equals(o.OrderCode, code, StringComparison.OrdinalIgnoreCase));
                if (matched is not null)
                {
                    return new AiChatReply(
                        $"Đơn **{matched.OrderCode}** của bạn hiện đang ở trạng thái: **{FormatOrderStatus(matched.Status)}**.\n• Thời gian thuê: **{matched.StartDate:dd/MM/yyyy} – {matched.EndDate:dd/MM/yyyy}**\n• Tổng tiền thuê: **{matched.TotalAmount:N0}đ**\n\nXem chi tiết và thao tác đơn trong mục **Đơn của tôi**.",
                        PickContextualSuggestions(rawMessage),
                        "builtin");
                }
            }

            if (userOrders.Count == 0)
            {
                return new AiChatReply(
                    "Tài khoản của bạn chưa có đơn thuê nào gần đây. Bạn có thể chọn thiết bị trong danh mục **Thiết bị** để đặt lịch ngay!",
                    DefaultSuggestions,
                    "builtin");
            }

            var orderLines = userOrders.Take(3).Select(o =>
                $"• **{o.OrderCode}** ({o.StartDate:dd/MM/yyyy}–{o.EndDate:dd/MM/yyyy}): **{FormatOrderStatus(o.Status)}** · {o.TotalAmount:N0}đ");
            return new AiChatReply(
                $"Đây là các đơn thuê gần đây của bạn:\n{string.Join("\n", orderLines)}\n\nXem đầy đủ và gia hạn/thanh toán tại mục **Đơn của tôi**.",
                PickContextualSuggestions(rawMessage),
                "builtin");
        }

        // 2. Specific product / category / budget match (before policy intents, unless only generic word "thiet bi" is present)
        var matchedProducts = FindMatchingProducts(norm, products, out var budgetLimit, out var catalogQuery);
        if (matchedProducts.Count > 0)
        {
            return BuildCatalogReply(matchedProducts, products, budgetLimit);
        }

        // 3. Deposit, Payment methods, 60-min timeout
        if (ContainsAny(norm, "dat coc", "tien coc", "coc ", "giu lich", "30%", "thanh toan", "vnpay", "vietqr", "visa", "tien mat", "60 phut", "1 gio", "1h", "hoan coc"))
        {
            return new AiChatReply(
                "**Chính sách đặt cọc & thanh toán tại TechRental:**\n" +
                "• **Gói 1 — Đặt cọc tiền**: Thanh toán trước 100% tiền thuê + tiền cọc thiết bị. Tiền cọc được hoàn lại đầy đủ sau khi nhân viên kiểm tra trả máy nguyên vẹn.\n" +
                "• **Gói 2 — Giữ lịch 30% + CCCD gốc**: Chỉ cần thanh toán trước **30% tiền thuê** để giữ lịch. **70% tiền thuê còn lại** thanh toán tại quầy khi nhận máy kèm **CCCD gốc**.\n" +
                "• **4 phương thức thanh toán**: VNPay, Visa / thẻ quốc tế, Chuyển khoản VietQR, Tiền mặt tại quầy.\n" +
                $"• **Thời hạn giữ đơn**: Đơn mới đặt cần thanh toán trong **{_policy.EffectiveUnpaidOrderTimeoutMinutes} phút**; quá hạn hệ thống tự động hủy đơn để mở lại lịch.",
                new[]
                {
                    "Quy trình thuê thiết bị như thế nào?",
                    "Xem bảng giá thiết bị nổi bật",
                    "Ưu đãi thuê dài ngày & mã giảm giá"
                },
                "builtin");
        }

        // 4. How to rent / Process / KYC
        if (ContainsAny(norm, "cach thue", "quy trinh", "thu tuc", "lam sao", "huong dan", "kyc", "cccd", "cmnd", "ho so", "bat dau thue"))
        {
            return new AiChatReply(
                $"**Quy trình thuê thiết bị tại TechRental (5 bước):**\n" +
                $"1. **Đăng ký & xác thực hồ sơ**: Đăng nhập rồi cập nhật **Số điện thoại** và **CCCD/CMND** tại mục **Hồ sơ cá nhân**.\n" +
                $"2. **Chọn thiết bị & kiểm tra lịch**: Vào danh mục **Thiết bị**, chọn ngày nhận – ngày trả và số lượng để kiểm tra máy trống theo thời gian thực rồi thêm vào **Giỏ hàng**.\n" +
                $"3. **Chọn gói cọc & thanh toán**: Vào trang **Thanh toán**, chọn **Đặt cọc tiền** hoặc **Giữ lịch 30% + CCCD gốc**, cùng 1 trong 4 phương thức: **VNPay, Visa, VietQR, Tiền mặt tại quầy**.\n" +
                $"4. **Thanh toán trong {_policy.EffectiveUnpaidOrderTimeoutMinutes} phút**: Hoàn tất thanh toán khoản ban đầu trước hạn (quá {_policy.EffectiveUnpaidOrderTimeoutMinutes} phút đơn tự hủy để trả lại lịch).\n" +
                $"5. **Xác nhận & bàn giao**: Cửa hàng gửi hợp đồng PDF A4 qua Gmail và đối chiếu checklist phụ kiện khi giao/nhận máy.",
                new[]
                {
                    "Chính sách đặt cọc 30% + CCCD là gì?",
                    "Ưu đãi thuê dài ngày & mã giảm giá",
                    "Nếu trả trễ hạn hoặc muốn gia hạn thì sao?"
                },
                "builtin");
        }

        // 5. Discounts & Coupons
        if (ContainsAny(norm, "giam gia", "uu dai", "khuyen mai", "coupon", "ma giam", "dai ngay", "tech10", "chiet khau"))
        {
            var sb = new StringBuilder();
            sb.AppendLine("**Ưu đãi & Mã giảm giá hiện có:**");
            sb.AppendLine("• **Ưu đãi thuê dài ngày (tự động)**: Thuê **3–6 ngày giảm 10%**, thuê **từ 7 ngày trở lên giảm 20%** tiền thuê.");
            if (coupons.Count > 0)
            {
                sb.AppendLine("• **Mã giảm giá đang mở**:");
                foreach (var c in coupons)
                {
                    var maxText = c.MaximumDiscountAmount.HasValue ? $"tối đa {c.MaximumDiscountAmount.Value:N0}đ" : "không giới hạn";
                    sb.AppendLine($"  – Mã **{c.Code}**: giảm **{c.DiscountPercent:0.##}%** ({maxText}), áp dụng đơn từ **{c.MinimumOrderAmount:N0}đ** (HSD đến {VietnamClock.FromUtc(c.EndsAtUtc):dd/MM/yyyy}).");
                }
            }
            sb.AppendLine("\nBạn nhập mã tại trang **Thanh toán** để thấy báo giá sau giảm ngay lập tức.");
            return new AiChatReply(sb.ToString().Trim(), DefaultSuggestions, "builtin");
        }

        // 6. Extension, Return, Overdue / Late fee
        if (ContainsAny(norm, "gia han", "thue them", "tra may", "tra muon", "tra tre", "qua han", "phi phat", "tre han", "hu hong", "den bu"))
        {
            return new AiChatReply(
                "**Gia hạn, Trả máy & Phí quá hạn:**\n" +
                "• **Gia hạn thêm ngày**: Vào mục **Đơn của tôi** khi đơn đang ở trạng thái **Đang thuê**, chọn ngày muốn thuê thêm để hệ thống kiểm tra lịch trống và gửi yêu cầu cửa hàng duyệt.\n" +
                "• **Nhắc trả tự động**: TechRental tự động gửi email nhắc trước hạn **1 ngày** và email cảnh báo đúng **ngày đến hạn**.\n" +
                $"• **Phí trả trễ hạn**: Bằng **{_policy.LateFeeMultiplier * 100:N0}% giá thuê/ngày** của thiết bị (tối thiểu **{_policy.LateFeePerProductPerDay:N0}đ/máy/ngày**) nhân số ngày trễ. Khách đang có đơn quá hạn hoặc còn nợ phí phạt chưa tất toán sẽ tạm chưa đặt được đơn mới.",
                DefaultSuggestions,
                "builtin");
        }

        // 7. Generic catalog / budget empty / featured list
        if (catalogQuery)
        {
            return BuildCatalogReply(matchedProducts, products, budgetLimit);
        }

        // 7. Greeting / General fallback
        return new AiChatReply(
            "Xin chào! Mình là **trợ lý AI TechRental**, sẵn sàng trả lời ngay về:\n" +
            "• **Sản phẩm & bảng giá**: Máy ảnh, ống kính, flycam, gimbal, laptop, phụ kiện đi kèm & tồn kho.\n" +
            "• **Quy trình thuê & hồ sơ CCCD**: Hướng dẫn đặt lịch từ A–Z.\n" +
            "• **Đặt cọc 30% + CCCD, thanh toán (VNPay/Visa/VietQR/Tiền mặt) & giữ đơn 60 phút**.\n" +
            "• **Ưu đãi 10%–20%, mã giảm giá, gia hạn & phí trả muộn**.\n\n" +
            "Nếu bạn cần tư vấn chọn combo chi tiết theo kịch bản quay chụp thực tế, hãy chuyển sang tab **“Chat với nhân viên”** ngay phía trên nhé!",
            DefaultSuggestions,
            "builtin");
    }

    private static AiChatReply BuildCatalogReply(
        IReadOnlyList<Product> matchedProducts,
        IReadOnlyList<Product> allProducts,
        decimal? budgetLimit)
    {
        if (matchedProducts.Count == 0 && budgetLimit.HasValue)
        {
            return new AiChatReply(
                $"Hiện chưa có thiết bị nào giá từ **{budgetLimit.Value:N0}đ/ngày** trở xuống. Bạn có thể xem toàn bộ danh mục trong trang **Thiết bị** hoặc nhấn **Chat với nhân viên** để được tư vấn gói phù hợp ngân sách!",
                DefaultSuggestions,
                "builtin");
        }

        var top = (matchedProducts.Count > 0 ? matchedProducts : allProducts.Take(4).ToList()).Take(4).ToList();
        var sb = new StringBuilder();
        sb.AppendLine(budgetLimit.HasValue
            ? $"Dưới đây là các thiết bị có giá thuê từ **{budgetLimit.Value:N0}đ/ngày** trở xuống:"
            : "Dưới đây là thông tin các thiết bị phù hợp tại TechRental:");

        foreach (var p in top)
        {
            var avail = Math.Max(0, p.TotalQuantity - p.MaintenanceQuantity);
            var acc = p.Accessories.Count > 0
                ? string.Join(", ", p.Accessories.Select(a => $"{a.Name} ×{a.Quantity}"))
                : "Bộ tiêu chuẩn";
            sb.AppendLine($"\n• **{FormatProductTitle(p)}** ({p.Category?.Name})");
            sb.AppendLine($"  Giá thuê: **{p.RentalPricePerDay:N0}đ/ngày** · Tiền cọc (gói 100%): **{p.DepositAmount:N0}đ** · Kho: **{avail}/{p.TotalQuantity} sẵn sàng**");
            sb.AppendLine($"  Phụ kiện kèm: {acc}");
        }

        sb.AppendLine("\nThuê từ **3–6 ngày giảm 10%**, từ **7 ngày giảm 20%**. Chọn ngày nhận/trả ngay ở trang chi tiết thiết bị để kiểm tra lịch trống nhé!");
        return new AiChatReply(sb.ToString().Trim(), new[]
        {
            "Quy trình thuê thiết bị như thế nào?",
            "Chính sách đặt cọc 30% + CCCD là gì?",
            "Ưu đãi thuê dài ngày & mã giảm giá"
        }, "builtin");
    }

    private static string FormatProductTitle(Product p)
    {
        if (string.IsNullOrWhiteSpace(p.Model) || p.Name.Contains(p.Model, StringComparison.OrdinalIgnoreCase))
        {
            return p.Name;
        }
        return $"{p.Name} {p.Model}";
    }

    private static List<Product> FindMatchingProducts(string norm, IReadOnlyList<Product> products, out decimal? budgetLimit, out bool isCatalogQuery)
    {
        var parsedBudget = ParseBudgetVnd(norm);
        budgetLimit = parsedBudget;
        var categorySynonyms = new (string Keyword, string[] Matches)[]
        {
            ("may anh", ["may anh", "camera", "sony", "canon"]),
            ("camera", ["may anh", "camera", "sony", "canon"]),
            ("ong kinh", ["ong kinh", "lens", "24-70"]),
            ("lens", ["ong kinh", "lens", "24-70"]),
            ("flycam", ["flycam", "drone", "dji air"]),
            ("drone", ["flycam", "drone", "dji air"]),
            ("gimbal", ["gimbal", "rs 3", "chong rung"]),
            ("laptop", ["laptop", "macbook"]),
            ("macbook", ["macbook", "laptop"]),
            ("dien thoai", ["dien thoai", "iphone"]),
            ("iphone", ["iphone", "dien thoai"]),
            ("tai nghe", ["tai nghe", "audio", "airpods"]),
            ("may chieu", ["may chieu", "epson", "projector"])
        };

        var directHits = new List<Product>();
        foreach (var p in products)
        {
            var pName = NormalizeText(p.Name);
            var pModel = NormalizeText(p.Model);
            var pCat = NormalizeText(p.Category?.Name ?? string.Empty);

            var hit = norm.Contains(pName, StringComparison.Ordinal)
                || norm.Contains(pModel, StringComparison.Ordinal)
                || (!string.IsNullOrEmpty(pCat) && norm.Contains(pCat, StringComparison.Ordinal));

            if (!hit)
            {
                var tokens = pName.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    .Where(t => t.Length >= 3)
                    .ToList();
                var tokenMatches = tokens.Count(t => norm.Contains(t, StringComparison.Ordinal));
                if (tokenMatches >= 2 || (tokens.Count == 1 && tokenMatches == 1))
                {
                    hit = true;
                }
            }

            if (!hit)
            {
                foreach (var syn in categorySynonyms)
                {
                    if (norm.Contains(syn.Keyword, StringComparison.Ordinal)
                        && syn.Matches.Any(m => pName.Contains(m, StringComparison.Ordinal) || pCat.Contains(m, StringComparison.Ordinal)))
                    {
                        hit = true;
                        break;
                    }
                }
            }

            if (hit) directHits.Add(p);
        }

        if (parsedBudget.HasValue)
        {
            var pool = directHits.Count > 0 ? directHits : products.ToList();
            directHits = pool.Where(p => p.RentalPricePerDay <= parsedBudget.Value)
                .OrderBy(p => p.RentalPricePerDay)
                .ToList();
        }
        else if (ContainsAny(norm, "re nhat", "gia re", "tiet kiem"))
        {
            directHits = products.OrderBy(p => p.RentalPricePerDay).Take(4).ToList();
        }

        isCatalogQuery = budgetLimit.HasValue || ContainsAny(
            norm,
            "san pham", "thiet bi", "bang gia", "gia thue", "bao nhieu", "phu kien", "con hang", "con may", "co gi", "danh muc", "goi y");

        return directHits;
    }

    private static decimal? ParseBudgetVnd(string norm)
    {
        var trMatch = Regex.Match(norm, @"(?:duoi|tam|khoang|toi da|<=?)\s*(\d+(?:[.,]\d+)?)\s*(?:trieu|tr|cu)\b");
        if (trMatch.Success && decimal.TryParse(trMatch.Groups[1].Value.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out var trVal))
        {
            return trVal * 1_000_000m;
        }

        var kMatch = Regex.Match(norm, @"(?:duoi|tam|khoang|toi da|<=?)\s*(\d+(?:[.,]\d+)?)\s*(?:k|nghin|ngan)\b");
        if (kMatch.Success && decimal.TryParse(kMatch.Groups[1].Value.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out var kVal))
        {
            return kVal * 1_000m;
        }

        var dMatch = Regex.Match(norm, @"(?:duoi|tam|khoang|toi da|<=?)\s*(\d{5,9})\s*(?:d|vnd|dong)?\b");
        if (dMatch.Success && decimal.TryParse(dMatch.Groups[1].Value, NumberStyles.Number, CultureInfo.InvariantCulture, out var dVal))
        {
            return dVal;
        }

        return null;
    }

    private static IReadOnlyList<string> PickContextualSuggestions(string message)
    {
        var norm = NormalizeText(message);
        if (ContainsAny(norm, "gia", "thiet bi", "may anh", "flycam", "laptop", "ong kinh"))
        {
            return new[]
            {
                "Quy trình thuê thiết bị như thế nào?",
                "Chính sách đặt cọc 30% + CCCD là gì?",
                "Ưu đãi thuê dài ngày & mã giảm giá"
            };
        }
        return DefaultSuggestions;
    }

    private static string FormatOrderStatus(OrderStatus status) => status switch
    {
        OrderStatus.Pending => "Chờ thanh toán & xác nhận",
        OrderStatus.Confirmed => "Đã xác nhận · chờ nhận máy",
        OrderStatus.Renting => "Đang thuê",
        OrderStatus.Returned => "Đã trả máy · chờ quyết toán",
        OrderStatus.Completed => "Đã hoàn tất",
        OrderStatus.Cancelled => "Đã hủy",
        _ => status.ToString()
    };

    private static bool ContainsAny(string norm, params string[] terms) =>
        terms.Any(term => norm.Contains(term, StringComparison.Ordinal));

    private static string NormalizeText(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        var replaced = text.Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(replaced.Length);
        foreach (var ch in replaced)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(char.ToLowerInvariant(ch));
            }
        }
        return Regex.Replace(sb.ToString(), @"\s+", " ").Trim();
    }
}

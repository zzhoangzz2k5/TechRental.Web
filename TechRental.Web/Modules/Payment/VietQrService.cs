using System.Globalization;
using System.Text;
using Microsoft.Extensions.Options;
using QRCoder;

namespace TechRental.Web.Modules.Payment;

public sealed class VietQrService
{
    private readonly VietQrOptions _options;

    public VietQrService(IOptions<VietQrOptions> options)
    {
        _options = options.Value;
    }

    public VietQrPaymentViewModel CreatePaymentCode(int orderId, string orderCode, decimal amount, int? paymentId = null)
    {
        var bankBin = _options.BankBin.Trim();
        var accountNumber = _options.AccountNumber.Trim();
        if (bankBin.Length != 6 || !bankBin.All(char.IsAsciiDigit) || accountNumber.Length is < 5 or > 19 || !accountNumber.All(char.IsAsciiLetterOrDigit))
            throw new InvalidOperationException("Hãy cấu hình VietQr:BankBin và VietQr:AccountNumber trước khi tạo mã chuyển khoản.");
        if (amount <= 0) throw new InvalidOperationException("Số tiền VietQR phải lớn hơn 0.");

        var accountInfo = Tlv("00", "A000000727")
            + Tlv("01", Tlv("00", bankBin) + Tlv("01", accountNumber))
            + Tlv("02", "QRIBFTTA");
        var memo = paymentId.HasValue ? $"{orderCode} GD {paymentId.Value}" : orderCode;
        var reference = NormalizeMessage(memo, 25);
        var additionalData = Tlv("08", reference);
        var name = NormalizeMessage(_options.AccountName, 25);
        var fields = Tlv("00", "01")
            + Tlv("01", "12")
            + Tlv("38", accountInfo)
            + Tlv("52", "0000")
            + Tlv("53", "704")
            + Tlv("54", decimal.Round(amount, 0, MidpointRounding.AwayFromZero).ToString(CultureInfo.InvariantCulture))
            + Tlv("58", "VN")
            + (string.IsNullOrWhiteSpace(name) ? string.Empty : Tlv("59", name))
            + Tlv("62", additionalData);
        var payloadBeforeCrc = fields + "6304";
        var payload = payloadBeforeCrc + Crc16Ccitt(payloadBeforeCrc);

        using var generator = new QRCodeGenerator();
        using var qrData = generator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.Q);
        var png = new PngByteQRCode(qrData).GetGraphic(8);
        return new VietQrPaymentViewModel
        {
            OrderId = orderId,
            OrderCode = orderCode,
            TransferMemo = reference,
            PaymentId = paymentId,
            Amount = decimal.Round(amount, 0, MidpointRounding.AwayFromZero),
            AccountName = _options.AccountName,
            BankBin = _options.BankBin,
            AccountNumber = _options.AccountNumber,
            QrPngBase64 = Convert.ToBase64String(png)
        };
    }

    private static string Tlv(string id, string value)
    {
        if (value.Length > 99) throw new ArgumentOutOfRangeException(nameof(value), "VietQR field is too long.");
        return id + value.Length.ToString("D2", CultureInfo.InvariantCulture) + value;
    }

    private static string NormalizeMessage(string value, int maxLength)
    {
        var decomposed = value.Replace('Đ', 'D').Replace('đ', 'd').Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var character in decomposed)
        {
            var category = System.Globalization.CharUnicodeInfo.GetUnicodeCategory(character);
            if (category != System.Globalization.UnicodeCategory.NonSpacingMark && (char.IsAsciiLetterOrDigit(character) || character == ' '))
                builder.Append(character);
        }
        return new string(builder.ToString().Normalize(NormalizationForm.FormC).Trim().Take(maxLength).ToArray());
    }

    private static string Crc16Ccitt(string value)
    {
        ushort crc = 0xFFFF;
        foreach (var character in Encoding.ASCII.GetBytes(value))
        {
            crc ^= (ushort)(character << 8);
            for (var bit = 0; bit < 8; bit++)
                crc = (ushort)((crc & 0x8000) != 0 ? (crc << 1) ^ 0x1021 : crc << 1);
        }
        return crc.ToString("X4", CultureInfo.InvariantCulture);
    }
}

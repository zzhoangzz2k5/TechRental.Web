from pathlib import Path
from reportlab.pdfgen import canvas
from reportlab.lib.pagesizes import A4, landscape
from reportlab.lib.utils import ImageReader
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont

ROOT = Path(__file__).resolve().parent
ASSETS = ROOT / "_book_assets"
OUTPUT = ROOT / "TechRental_SoDoHoatDong_VI.pdf"
PAGE_W, PAGE_H = landscape(A4)
NAVY = "#12243E"
TEAL = "#087E8B"
MUTED = "#607087"

pdfmetrics.registerFont(TTFont("Arial", r"C:\Windows\Fonts\arial.ttf"))
pdfmetrics.registerFont(TTFont("Arial-Bold", r"C:\Windows\Fonts\arialbd.ttf"))

diagrams = [
    ("01_context.png", "Bối cảnh hệ thống", "Nguồn: Program.cs, DbInitializer.cs, PaymentController.cs, ReturnReminderBackgroundService.cs."),
    ("02_components.png", "Các lớp trong ứng dụng", "Nguồn: Program.cs, Modules/*, Domain/Entities/*, Data/ApplicationDbContext.cs."),
    ("03_usecases.png", "Use Case và quyền", "Nguồn: các controller Auth, Booking, OrderProcess và Admin."),
    ("04_erd.png", "ERD dữ liệu", "Nguồn: Domain/Entities/* và cấu hình quan hệ trong Data/ApplicationDbContext.cs."),
    ("05_activity_booking.png", "Activity đặt thuê", "Nguồn: BookingController, OrderService, AvailabilityService, PricingService, PaymentController."),
    ("06_activity_return.png", "Activity nhận trả và hoàn cọc", "Nguồn: OrderProcessController, RefundService, OrderProcessService, MyOrders.cshtml."),
    ("07_activity_extension.png", "Activity gia hạn", "Nguồn: BookingController.RequestExtension, ExtendRentalService, OrderProcessController.DecideExtension."),
    ("08_sequence_payment.png", "Sequence đặt đơn và thanh toán", "Nguồn: BookingController, OrderService, PaymentController, VnPayService, MomoService, CashPaymentService."),
    ("09_sequence_return.png", "Sequence nhận trả", "Nguồn: OrderProcessController, RefundService, PaymentTransaction, RentalOrder."),
    ("10_state_machines.png", "State Machine", "Nguồn: các enum OrderStatus, PaymentStatus, PaymentType, ExtensionRequestStatus."),
    ("11_code_map.png", "Bản đồ code", "Ví dụ: Return.cshtml → OrderProcessController → RefundService → ApplicationDbContext."),
]

def footer(c, page):
    c.setStrokeColorRGB(.86, .89, .92)
    c.line(24, 35, PAGE_W - 24, 35)
    c.setFont("Arial", 8)
    c.setFillColor(MUTED)
    c.drawString(24, 20, "TechRental | Sơ đồ kỹ thuật và hướng dẫn hoạt động | 01/12/2026")
    c.drawRightString(PAGE_W - 24, 20, f"Trang {page}")

def main():
    c = canvas.Canvas(str(OUTPUT), pagesize=(PAGE_W, PAGE_H), pageCompression=1)
    c.setTitle("TechRental - Sơ đồ hệ thống và hướng dẫn hoạt động")
    c.setAuthor("TechRental project documentation")
    # Cover
    c.setFillColor(NAVY)
    c.roundRect(35, 55, PAGE_W - 70, PAGE_H - 110, 20, fill=1, stroke=0)
    c.setFillColor("#08AFC0")
    c.setFont("Arial-Bold", 17)
    c.drawCentredString(PAGE_W / 2, PAGE_H - 155, "TECHRENTAL")
    c.setFillColor("#FFFFFF")
    c.setFont("Arial-Bold", 30)
    c.drawCentredString(PAGE_W / 2, PAGE_H - 220, "Sơ đồ hệ thống và")
    c.drawCentredString(PAGE_W / 2, PAGE_H - 260, "hướng dẫn hoạt động")
    c.setFont("Arial", 14)
    c.drawCentredString(PAGE_W / 2, PAGE_H - 310, "Tài liệu kỹ thuật cho Customer, Staff, Admin và người phát triển")
    c.setFont("Arial-Bold", 12)
    c.drawCentredString(PAGE_W / 2, PAGE_H - 360, "ASP.NET Core MVC  |  .NET 8  |  EF Core  |  SQL Server")
    c.setFont("Arial", 10)
    c.setFillColor("#C6D2E0")
    c.drawCentredString(PAGE_W / 2, 105, "Theo mã nguồn TechRental hiện tại • 01/12/2026")
    footer(c, 1)
    c.showPage()

    # Reading guide
    c.setFillColor(NAVY)
    c.setFont("Arial-Bold", 25)
    c.drawString(38, PAGE_H - 55, "Cách đọc tài liệu")
    c.setFillColor(MUTED)
    c.setFont("Arial", 12)
    c.drawString(38, PAGE_H - 83, "Mỗi trang sau là một sơ đồ lớn, kèm file nguồn liên quan để bạn lần từ giao diện xuống database.")
    guide = [
        ("1. Kiến trúc", "Ứng dụng là một project MVC. Modules phân chia chức năng về mặt logic; chúng không chạy như các dịch vụ độc lập."),
        ("2. Dữ liệu", "Entity và quan hệ được ánh xạ bởi ApplicationDbContext. Quy tắc trạng thái và kiểm tra lịch nằm chủ yếu trong Service."),
        ("3. Thanh toán", "Callback chỉ cập nhật giao dịch khi hợp lệ. Cash/VietQR và hoàn cọc cần nhân viên đối soát hoặc ghi nhận."),
        ("4. Trạng thái", "Returned nghĩa là thiết bị đã được nhận lại. Completed nghĩa là quy trình quyết toán Refund/Penalty đã xong."),
        ("5. Lần theo code", "Tìm asp-action trong .cshtml → tìm action trong Controller → xem Service → Entity/DbSet trong DbContext → View kết quả."),
        ("6. Danh sách sơ đồ", "Bối cảnh • Components • Use Case • ERD • 3 Activity • 2 Sequence • State Machine • Bản đồ code."),
    ]
    y = PAGE_H - 135
    for title, body in guide:
        c.setFillColor(TEAL)
        c.setFont("Arial-Bold", 14)
        c.drawString(48, y, title)
        y -= 21
        c.setFillColor(NAVY)
        c.setFont("Arial", 11)
        words = body.split()
        lines, line = [], ""
        for word in words:
            candidate = f"{line} {word}".strip()
            if pdfmetrics.stringWidth(candidate, "Arial", 11) > PAGE_W - 110:
                lines.append(line)
                line = word
            else:
                line = candidate
        if line:
            lines.append(line)
        for text in lines:
            c.drawString(58, y, text)
            y -= 16
        y -= 17
    footer(c, 2)
    c.showPage()

    for page, (filename, title, source) in enumerate(diagrams, start=3):
        image_path = ASSETS / filename
        img = ImageReader(str(image_path))
        iw, ih = img.getSize()
        max_w, max_h = PAGE_W - 44, PAGE_H - 100
        scale = min(max_w / iw, max_h / ih)
        dw, dh = iw * scale, ih * scale
        x, y = (PAGE_W - dw) / 2, 48 + (max_h - dh) / 2
        c.drawImage(img, x, y, width=dw, height=dh, preserveAspectRatio=True, mask="auto")
        c.setFillColor(MUTED)
        c.setFont("Arial", 7.5)
        c.drawString(24, 40, source)
        c.setFillColor(TEAL)
        c.setFont("Arial-Bold", 7.5)
        c.drawRightString(PAGE_W - 24, 40, title)
        footer(c, page)
        c.showPage()
    c.save()
    print(OUTPUT)

if __name__ == "__main__":
    main()

# 1. Kiến trúc hệ thống

## Sơ đồ ngữ cảnh

```mermaid
flowchart LR
    customer[Khách thuê]
    staff[Nhân viên]
    admin[Quản trị viên]
    app[TechRental.Web<br/>ASP.NET Core MVC .NET 10]
    sql[(SQL Server / LocalDB<br/>TechRentalDb)]
    vnpay[VNPay<br/>Visa qua VNPay]
    momo[MoMo]
    bank[Ngân hàng<br/>chuyển khoản VietQR]
    smtp[Máy chủ SMTP]

    customer -->|Duyệt catalog, đặt thuê,<br/>thanh toán, gia hạn, đánh giá| app
    staff -->|Xác nhận thanh toán,<br/>bàn giao, nhận trả| app
    admin -->|Kho, danh mục, nhân sự,<br/>đơn thuê, mã giảm giá| app
    app <--> |EF Core / migrations| sql
    app -->|Tạo URL thanh toán| vnpay
    vnpay -->|Return/IPN có kiểm tra chữ ký| app
    app -->|Tạo yêu cầu và xác thực IPN| momo
    momo -->|Return/IPN| app
    app -->|Sinh QR chuyển khoản| bank
    bank -->|Tiền chuyển; nhân viên đối soát thủ công| staff
    app -->|Thông báo đơn và nhắc hạn trả| smtp
```

## Sơ đồ thành phần và phụ thuộc

```mermaid
flowchart TB
    subgraph Web[TechRental.Web - một ứng dụng MVC]
        Views[Razor Views]
        Controllers[Controllers<br/>Auth, Catalog, Booking, Payment, Operations]
        Services[Services nghiệp vụ<br/>Pricing, Availability, Order, Payment,<br/>Refund, Dashboard, KYC]
        Entities[Domain Entities và Enums]
        DbContext[ApplicationDbContext<br/>EF Core + Identity]
        Session[(Session<br/>giỏ hàng)]
        Background[Hosted Service<br/>ReturnReminderBackgroundService]
    end
    SQL[(SQL Server / LocalDB)]
    Gateways[VNPay / MoMo / SMTP]
    BankQR[VietQR payload + ảnh QR<br/>tạo cục bộ]

    Views --> Controllers
    Controllers --> Services
    Controllers --> Views
    Services --> Entities
    Services --> DbContext
    Services --> Session
    DbContext --> SQL
    Background --> DbContext
    Background --> Gateways
    Services --> Gateways
    Services --> BankQR
```

## Cách đọc

1. Người dùng gửi form hoặc mở URL; route và role được khai báo trên Controller/action.
2. Controller gọi Service. Service kiểm tra quy tắc như quyền sở hữu đơn, lịch trống, tiền đã thu, trạng thái hiện tại.
3. Service đọc/ghi Entity qua `ApplicationDbContext`; EF Core lưu thay đổi vào SQL Server.
4. Controller trả View, JSON hoặc redirect. Razor View hiển thị dữ liệu của ViewModel/Entity.
5. Cổng VNPay/MoMo không được tin vào URL quay về đơn thuần: code đối chiếu chữ ký, số tiền, reference và trạng thái trước khi ghi thành công.

`Program.cs` đăng ký các Service, Identity, session, SQL Server và middleware. Khi ứng dụng khởi động, `DbInitializer.InitializeAsync()` chạy migrations và dữ liệu khởi tạo.

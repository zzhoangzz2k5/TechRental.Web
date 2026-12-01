# 7. Bản đồ code - tìm chức năng và lần quan hệ

## Các điểm vào và trách nhiệm

| Chức năng | View / UI | Controller | Service / dữ liệu chính |
|---|---|---|---|
| Đăng ký, đăng nhập, hồ sơ/KYC | `Views/Auth/*` | `Modules/Auth/AuthController.cs` | `RegisterService`, `ProfileKycService`, ASP.NET Identity, `ApplicationUser` |
| Trang chủ, tìm thiết bị, chi tiết, đánh giá | `Views/Home/*`, `Views/Catalog/*` | `Controllers/HomeController.cs`, `Modules/Catalog/CatalogController.cs` | `ProductQueryService`, `ReviewService`, `Product`, `Category`, `Review` |
| Kiểm tra lịch/giỏ | `Views/Catalog/Details.cshtml`, `Views/Booking/Cart.cshtml` | `CatalogController`, `BookingController` | `AvailabilityService`, `CartService`; giỏ được lưu Session |
| Báo giá/đặt đơn | `Views/Booking/Checkout.cshtml`, `OrderCreated.cshtml` | `BookingController` | `OrderService`, `PricingService`, `AvailabilityService`; tạo Order/Details/Checklist/Payments |
| Đơn của khách/gia hạn | `Views/Booking/MyOrders.cshtml` | `BookingController.MyOrders`, `RequestExtension` | `ExtendRentalService`, `RentalExtensionRequest`, `PaymentTransaction` |
| Chọn và trả tiền | `Views/Payment/*` | `Modules/Payment/PaymentController.cs` | `VnPayService`, `MomoService`, `VietQrService`, `CashPaymentService` |
| Đơn và giao nhận | `Views/OrderProcess/*` | `Modules/Operations/OrderProcessController.cs` | `OrderProcessService`, `RefundService`, `HandoverPrintService` |
| Dashboard/quá hạn | `Views/AdminDashboard/Index.cshtml` | `AdminDashboardController` | `DashboardService`, `OverdueCheckService`, `ReturnReminderBackgroundService` |
| Quản lý sản phẩm/kho | `Views/ProductAdmin/*` | `ProductAdminController` | `Product`, `Category`, `ProductAccessory`; Admin only |
| Mã giảm giá | `Views/CouponAdmin/*` | `CouponAdminController` | `CouponAdminViewModel`, `Coupon` |
| Quản lý staff/role | `Views/StaffAdmin/*` | `StaffAdminController` | ASP.NET Identity `UserManager`/`RoleManager` |

## Sơ đồ phụ thuộc theo feature

```mermaid
flowchart LR
    Browser[Browser]
    Razor[Razor View]
    Controller[Controller]
    VM[ViewModel / input]
    Service[Domain Service]
    Entity[Domain Entity / Enum]
    Context[ApplicationDbContext]
    DB[(SQL Server)]

    Browser --> Razor
    Razor -->|form fields / route| Controller
    Controller --> VM
    Controller --> Service
    Service --> Entity
    Service --> Context
    Context --> DB
    Service --> Controller
    Controller -->|View / JSON / redirect| Razor
```

## Sơ đồ lớp chính của luồng đặt thuê và vận hành

```mermaid
classDiagram
    class BookingController {
        +Cart()
        +Checkout()
        +MyOrders()
        +RequestExtension()
    }
    class OrderProcessController {
        +Confirm()
        +Handover()
        +Return()
        +RecordDepositRefund()
        +DecideExtension()
    }
    class OrderService {
        +GetQuoteAsync()
        +CreateAsync()
    }
    class AvailabilityService {
        +CheckAsync()
    }
    class PricingService {
        +Calculate()
    }
    class ExtendRentalService {
        +RequestAsync()
        +DecideAsync()
    }
    class RefundService {
        +CompleteHandoverAsync()
        +RecordReturnAsync()
        +SettleAsync()
    }
    class ApplicationDbContext {
        +RentalOrders
        +RentalOrderDetails
        +PaymentTransactions
        +RentalExtensionRequests
    }
    class RentalOrder
    class RentalOrderDetail
    class PaymentTransaction
    class RentalExtensionRequest
    class OrderAccessoryChecklist

    BookingController --> OrderService : creates order
    BookingController --> ExtendRentalService : asks extension
    OrderService --> AvailabilityService : verifies stock calendar
    OrderService --> PricingService : computes quote
    OrderService --> ApplicationDbContext : reads/writes
    ExtendRentalService --> AvailabilityService : checks extension dates
    ExtendRentalService --> ApplicationDbContext : reads/writes
    OrderProcessController --> RefundService : processes handover/return
    OrderProcessController --> ExtendRentalService : approves/rejects
    RefundService --> ApplicationDbContext : reads/writes
    ApplicationDbContext --> RentalOrder : maps
    RentalOrder "1" --> "1..*" RentalOrderDetail : Details
    RentalOrder "1" --> "0..*" PaymentTransaction : PaymentTransactions
    RentalOrder "1" --> "0..*" RentalExtensionRequest : ExtensionRequests
    RentalOrderDetail "1" --> "0..*" OrderAccessoryChecklist : AccessoryChecklists
```

## Cách lần một nút từ giao diện đến SQL

Ví dụ nút **Nhận trả thiết bị**:

1. Mở `Views/OrderProcess/Details.cshtml`, tìm `asp-action="Return"`.
2. `OrderProcessController` có route gốc `/quan-tri/don-hang`; action GET `Return` tải checklist và trả `Views/OrderProcess/Return.cshtml`.
3. Form POST trong `Return.cshtml` gọi `OrderProcessController.Return(id, model, ...)`.
4. Controller lấy StaffId từ claims, gọi `RefundService.RecordReturnAsync`.
5. `RefundService` xác thực Order đang `Renting`, kiểm tra checklist, tính phí và cập nhật `RentalOrder`, `OrderAccessoryChecklist`, `PaymentTransaction`.
6. `_db.SaveChangesAsync()` ghi thay đổi qua `ApplicationDbContext` xuống SQL.
7. Redirect về `Details`; `OrderProcessService.GetOrderAsync` nạp lại order, user, details, checklist, payments để View render.

## Route hay dùng khi chạy local

| Đường dẫn | Màn hình/ý nghĩa |
|---|---|
| `/thiet-bi` | Catalog |
| `/thiet-bi/{id}` | Chi tiết sản phẩm |
| `/gio-hang` | Giỏ thuê |
| `/gio-hang/thanh-toan` | Checkout |
| `/gio-hang/don-cua-toi` | Đơn của khách |
| `/quan-tri` | Dashboard vận hành |
| `/quan-tri/don-hang` | Danh sách đơn; dùng chung Admin/Staff |
| `/quan-tri/san-pham` | Sản phẩm/danh mục; Admin |
| `/quan-tri/nhan-vien` | Tài khoản và phân quyền; Admin |

## Database và migrations

- Mở `Data/ApplicationDbContext.cs` để xem DbSet, FK, unique index, precision và check constraint.
- Mở `Data/Migrations/*` để xem lịch sử schema. Không xóa/sửa migration đã chạy trên máy hoặc database chia sẻ; hãy thêm migration mới.
- App gọi `Database.MigrateAsync()` trong `DbInitializer.InitializeAsync()` khi khởi động.
- Có cặp migration lịch sử tạo rồi xóa `ProductRegistrationRequests`; đây là lịch sử thay đổi đã có trong source. Không chạy SQL thủ công để xóa bảng nếu migration đang quản lý bảng đó.
- Bảng Identity gồm `AspNetUsers`, `AspNetRoles`, `AspNetUserRoles` và các bảng claims/login/token.

### Xem dữ liệu nghiệp vụ bằng SSMS

Chọn database `TechRentalDb`, mở **New Query**, rồi dùng các câu SELECT chỉ đọc sau để lần từ đơn sang thiết bị và thanh toán:

```sql
SELECT o.Id, o.OrderCode, o.Status, o.StartDate, o.EndDate,
       d.ProductId, p.Name, d.Quantity, d.UnitPricePerDay, d.LineTotal
FROM dbo.RentalOrders AS o
JOIN dbo.RentalOrderDetails AS d ON d.RentalOrderId = o.Id
JOIN dbo.Products AS p ON p.Id = d.ProductId
ORDER BY o.CreatedAtUtc DESC;
```

```sql
SELECT o.OrderCode, t.Id AS PaymentId, t.Type, t.Method, t.Amount,
       t.Status, t.MerchantReference, t.ProviderTransactionCode
FROM dbo.RentalOrders AS o
JOIN dbo.PaymentTransactions AS t ON t.RentalOrderId = o.Id
ORDER BY o.CreatedAtUtc DESC, t.CreatedAtUtc;
```

```sql
SELECT r.OrderCode, x.RequestedEndDate, x.QuotedAmount, x.Status,
       x.RequestedAtUtc, x.DecidedAtUtc, x.StaffNote
FROM dbo.RentalExtensionRequests AS x
JOIN dbo.RentalOrders AS r ON r.Id = x.RentalOrderId
ORDER BY x.RequestedAtUtc DESC;
```

Để xem cột/kiểu dữ liệu, dùng Object Explorer → Tables → chuột phải bảng → **Design**. Dùng **Select Top 1000 Rows** để xem dữ liệu. Không sửa trực tiếp password trong `AspNetUsers`: Identity lưu password hash và cần `UserManager` để đổi an toàn.

## Cấu hình ngoài source

`appsettings.json` giữ cấu hình không bí mật hoặc giá trị mặc định. API keys/merchant secrets và password Admin phải ở User Secrets hoặc environment variables. Cấu hình nhóm `VnPay`, `Momo`, `VietQr`, `Smtp` được bind trong `Program.cs`.

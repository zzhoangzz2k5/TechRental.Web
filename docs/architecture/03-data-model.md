# 3. Mô hình dữ liệu

Sơ đồ dưới đây thể hiện các entity do dự án quản lý. Các bảng ASP.NET Identity khác như RoleClaims, UserLogins và UserTokens không vẽ đầy đủ để tránh che khuất nghiệp vụ.

```mermaid
erDiagram
    ApplicationUser ||--o{ RentalOrder : "đặt"
    ApplicationUser ||--o{ Review : "viết"
    Category ||--o{ Product : "phân loại"
    Product ||--o{ ProductAccessory : "có phụ kiện"
    Product ||--o{ RentalOrderDetail : "được thuê"
    Product ||--o{ Review : "nhận đánh giá"
    Coupon o|--o{ RentalOrder : "áp dụng tùy chọn"
    RentalOrder ||--|{ RentalOrderDetail : "gồm"
    RentalOrder ||--o{ PaymentTransaction : "có giao dịch"
    RentalOrder ||--o{ RentalExtensionRequest : "có yêu cầu gia hạn"
    RentalOrderDetail ||--o{ OrderAccessoryChecklist : "có checklist"

    ApplicationUser {
        string Id PK
        string Email
        string FullName
        string PhoneNumber
        string IdentityCardNumber
    }
    Category {
        int Id PK
        string Name
        string Description
    }
    Product {
        int Id PK
        int CategoryId FK
        string Name
        string Model
        decimal RentalPricePerDay
        decimal DepositAmount
        int TotalQuantity
        int MaintenanceQuantity
        bool IsActive
    }
    ProductAccessory {
        int Id PK
        int ProductId FK
        string Name
        int Quantity
    }
    Coupon {
        int Id PK
        string Code
        decimal DiscountPercent
        decimal MinimumOrderAmount
        datetime StartsAtUtc
        datetime EndsAtUtc
        bool IsActive
    }
    RentalOrder {
        int Id PK
        string OrderCode
        string UserId FK
        int CouponId FK
        date StartDate
        date EndDate
        string Status
        decimal RentalSubtotal
        decimal DiscountAmount
        decimal TotalAmount
        decimal DepositAmount
        decimal RefundAmount
        decimal PenaltyAmount
    }
    RentalOrderDetail {
        int Id PK
        int RentalOrderId FK
        int ProductId FK
        int Quantity
        decimal UnitPricePerDay
        int RentalDays
        decimal LineTotal
    }
    OrderAccessoryChecklist {
        int Id PK
        int RentalOrderDetailId FK
        string AccessoryName
        int ExpectedQuantity
        int HandedOverQuantity
        int ReturnedQuantity
        decimal DamageFee
    }
    PaymentTransaction {
        int Id PK
        int RentalOrderId FK
        decimal Amount
        string Method
        string Type
        string Status
        string MerchantReference
        string ProviderTransactionCode
    }
    RentalExtensionRequest {
        int Id PK
        int RentalOrderId FK
        date RequestedEndDate
        decimal QuotedAmount
        string Status
        datetime RequestedAtUtc
    }
    Review {
        int Id PK
        int ProductId FK
        string UserId FK
        int Rating
        string Comment
    }
```

## Quy tắc quan hệ quan trọng

- Mỗi dòng `RentalOrderDetail` giữ snapshot giá/ngày, số ngày và thành tiền tại lúc đặt; không nên tính lại từ giá hiện tại của Product.
- `OrderAccessoryChecklist` lưu số lượng dự kiến, đã bàn giao, đã nhận lại và phí hư hỏng/thất lạc theo từng dòng thuê.
- `PaymentTransaction` dùng `Type` để phân biệt tiền thuê+cọc, phần còn lại, gia hạn, hoàn cọc và phí phạt; `Method` phân biệt VNPay, VietQR, Cash, MoMo, Visa.
- `RentalOrder.CouponId` có thể null. Khi xóa Coupon, quan hệ được cấu hình giữ đơn và bỏ mã giảm giá (`SetNull`).
- Review không có FK trực tiếp tới đơn hàng. `ReviewService` kiểm tra bằng cách tìm đơn của người dùng có sản phẩm đó và trạng thái `Returned` hoặc `Completed`; unique index giới hạn một review trên cặp User/Product.
- Khi xóa Product, phụ kiện/review cascade; RentalOrderDetail chặn xóa thiết bị đang được tham chiếu. Hãy ẩn sản phẩm bằng `IsActive` thay vì xóa lịch sử thuê.

## Tồn kho và lịch

Số có thể cho thuê = `TotalQuantity - MaintenanceQuantity - tổng Quantity của các đơn trùng khoảng ngày ở trạng thái Pending/Confirmed/Renting`. Hai khoảng ngày trùng khi `order.StartDate <= requestedEnd` và `order.EndDate >= requestedStart`.

Quy tắc tính lịch nằm trong `AvailabilityService`, không phải cột tồn kho riêng trong database. Gia hạn gọi kiểm tra này trên đoạn từ ngày sau hạn cũ tới hạn mới, bỏ qua chính đơn đang gia hạn.

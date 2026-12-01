# 5. Sequence Diagram - các thành phần gọi nhau

## 5.1 Đặt đơn và thanh toán qua cổng

```mermaid
sequenceDiagram
    actor Customer as Khách thuê
    participant View as Checkout.cshtml
    participant Booking as BookingController
    participant Order as OrderService
    participant Avail as AvailabilityService
    participant Pricing as PricingService
    participant DB as ApplicationDbContext / SQL
    participant Pay as PaymentController
    participant Gateway as VNPay hoặc MoMo

    Customer->>View: Nhập ngày, cọc, coupon, phương thức
    View->>Booking: POST /gio-hang/thanh-toan
    Booking->>Order: CreateAsync(userId, model)
    Order->>DB: Đọc User, Product, Coupon
    Order->>Avail: CheckAsync cho từng sản phẩm
    Avail->>DB: Tồn kho + đơn trùng lịch
    Avail-->>Order: Số lượng còn
    Order->>Pricing: Calculate(items, dates, deposit, coupon)
    Pricing-->>Order: PricingQuote
    Order->>DB: Insert RentalOrder + Details + Checklist + Payments Pending
    DB-->>Order: Order Id
    Order-->>Booking: Order
    Booking-->>Customer: Redirect tới trang đơn tạo
    Customer->>Pay: GET /thanh-toan/bat-dau/{orderId}
    Pay->>Gateway: Tạo yêu cầu thanh toán có reference
    Gateway-->>Customer: Trang/ứng dụng thanh toán
    Gateway->>Pay: Return/IPN callback
    Pay->>DB: Kiểm tra chữ ký, số tiền, reference, trạng thái
    Pay->>DB: Cập nhật Payment; đơn ban đầu được Confirmed nếu callback thành công
    Pay-->>Customer: Kết quả thanh toán
```

Cash và VietQR khác ở bước callback: Cash hiển thị hướng dẫn tại quầy; VietQR sinh payload/ảnh QR. Nhân viên dùng `MarkPaymentReceived` để ghi nhận Cash/VietQR, sau đó xác nhận đơn nếu điều kiện đủ.

## 5.2 Nhận trả và hoàn cọc

```mermaid
sequenceDiagram
    actor Staff as Admin/Staff
    participant ReturnView as Return.cshtml
    participant Controller as OrderProcessController
    participant Refund as RefundService
    participant DB as ApplicationDbContext / SQL
    participant Detail as Details.cshtml

    Staff->>ReturnView: Nhập số lượng trả, hỏng/mất, ghi chú
    ReturnView->>Controller: POST /quan-tri/don-hang/{id}/nhan-tra
    Controller->>Refund: RecordReturnAsync(orderId, staffId, checklist)
    Refund->>DB: Load đơn, dòng thuê, checklist, payments
    Refund->>Refund: Kiểm tra Renting; tính phí trễ/hư hỏng và tiền hoàn
    Refund->>DB: Lưu ReturnedAt, checklist, Refund/Penalty Pending
    Controller-->>Staff: Redirect chi tiết đơn
    Staff->>Detail: Xem khoản hoàn/phí cần quyết toán
    Staff->>Controller: POST ghi nhận đã hoàn cọc/đã xử lý giao dịch
    Controller->>Refund: RecordDepositRefundAsync hoặc SettleAsync
    Refund->>DB: Đánh dấu giao dịch Succeeded; Completed khi không còn khoản pending
    Controller-->>Staff: Chi tiết đơn đã cập nhật
```

Nút hoàn cọc ghi nhận hoàn tất sau khi nhân viên đã chuyển/trao tiền cho khách; nó không tự gọi ngân hàng để chuyển tiền.

## 5.3 Gia hạn

```mermaid
sequenceDiagram
    actor Customer as Khách thuê
    participant Orders as MyOrders.cshtml
    participant Booking as BookingController
    participant Extend as ExtendRentalService
    participant Availability as AvailabilityService
    participant DB as ApplicationDbContext / SQL
    participant Ops as OrderProcessController
    participant Payment as PaymentController

    Customer->>Orders: Chọn ngày trả mới
    Orders->>Booking: POST /gio-hang/gia-han/{orderId}
    Booking->>Extend: RequestAsync(userId, orderId, newDate)
    Extend->>Availability: Kiểm tra khoảng ngày gia hạn cho từng Product
    Availability->>DB: Tính lịch đã bị chặn
    Extend->>DB: Lưu RentalExtensionRequest Pending + QuotedAmount
    Booking-->>Customer: Xác nhận đã gửi
    Ops->>Extend: DecideAsync(requestId, approve, note)
    Extend->>DB: Serializable transaction; kiểm tra trạng thái và lịch lại
    Extend->>DB: Duyệt: cập nhật EndDate/TotalAmount, tạo Payment Extension Pending
    Customer->>Payment: Chọn phương thức / mở khoản Extension
    Payment->>DB: Cập nhật method, gọi adapter hoặc hiện QR/Cash
    Payment-->>Customer: Kết quả hoặc hướng dẫn thanh toán
```

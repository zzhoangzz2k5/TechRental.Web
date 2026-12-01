# 4. Activity Diagram - quy trình nghiệp vụ

## 4.1 Đặt thuê và thanh toán ban đầu

```mermaid
flowchart TD
    A([Bắt đầu]) --> B[Khách chọn thiết bị và khoảng ngày]
    B --> C[AvailabilityService tính số lượng còn]
    C --> D{Còn đủ thiết bị?}
    D -- Không --> E[Chọn ngày khác hoặc giảm số lượng]
    E --> B
    D -- Có --> F[Thêm vào giỏ Session]
    F --> G[Đăng nhập và hoàn tất hồ sơ điện thoại + CCCD]
    G --> H{KYC đủ?}
    H -- Không --> I[Cập nhật hồ sơ]
    I --> G
    H -- Có --> J[Nhập ngày, tiền cọc và coupon]
    J --> K[PricingService tính tiền thuê, giảm giá, cọc]
    K --> L[OrderService kiểm tra lại lịch và tạo đơn Pending]
    L --> M[Tạo PaymentTransaction Pending]
    M --> N{Phương thức}
    N -- VNPay/Visa/MoMo --> O[Cổng thanh toán trả callback]
    O --> P{Callback hợp lệ và trả tiền?}
    P -- Có --> Q[Payment Succeeded; đơn ban đầu thành Confirmed]
    P -- Không --> R[Payment Failed; khách có thể chọn lại]
    N -- Cash/VietQR --> S[Khách thanh toán/chuyển khoản]
    S --> T[Staff đối soát và ghi nhận giao dịch]
    T --> U[Admin/Staff xác nhận đơn]
    Q --> V([Kết thúc: đơn Confirmed])
    U --> V
    R --> N
```

**Điểm kiểm tra:** `OrderService.CreateAsync` kiểm tra lịch và hồ sơ lại ở server; kết quả kiểm tra JavaScript trên trang chi tiết chỉ để người dùng xem trước, không thay server validation.

## 4.2 Xác nhận, bàn giao, nhận trả và quyết toán

```mermaid
flowchart TD
    A([Đơn Confirmed]) --> B{Đã thu đủ khoản phải thu trước bàn giao?}
    B -- Chưa --> C[Staff ghi nhận phần còn lại tại quầy]
    C --> B
    B -- Đủ --> D[Staff kiểm tra checklist bàn giao]
    D --> E{Đủ checklist?}
    E -- Không --> D
    E -- Có --> F[CompleteHandoverAsync]
    F --> G[Đơn Renting; lưu thời điểm và Staff]
    G --> H[Khách sử dụng thiết bị]
    H --> I[Staff mở nhận trả và ghi số lượng/tình trạng]
    I --> J{Checklist trả hợp lệ?}
    J -- Không --> I
    J -- Có --> K[Tính phí trễ + hư hỏng/thất lạc]
    K --> L[Tính refund = max(0, cọc - phí); penalty ngoài cọc = max(0, phí - cọc)]
    L --> M[Đơn Returned; tạo giao dịch Refund/Penalty Pending nếu có]
    M --> N{Còn khoản hoàn/thu cần quyết toán?}
    N -- Không --> O[Đơn Completed]
    N -- Có --> P[Staff/Admin thực hiện chuyển/trao tiền hoặc thu phí]
    P --> Q[Ghi nhận từng giao dịch đã quyết toán]
    Q --> R{Còn giao dịch Refund/Penalty Pending?}
    R -- Có --> P
    R -- Không --> O
    O --> S[Khách có thể đánh giá thiết bị]
    S --> T([Kết thúc])
```

Lưu ý: hoàn tiền thật diễn ra ngoài hệ thống; thao tác trong Admin/Staff ghi nhận việc đã thực hiện và đổi trạng thái giao dịch.

## 4.3 Yêu cầu gia hạn

```mermaid
flowchart TD
    A([Khách mở đơn đang Renting]) --> B[Chọn ngày trả mới]
    B --> C{Ngày mới sau hạn cũ và tối đa 30 ngày?}
    C -- Không --> X[Hiện lỗi kiểm tra]
    C -- Có --> D{Đã có request Pending?}
    D -- Có --> X
    D -- Không --> E[Kiểm tra lịch từ ngày sau hạn cũ đến ngày mới]
    E --> F{Mọi thiết bị còn đủ?}
    F -- Không --> X
    F -- Có --> G[Tạo RentalExtensionRequest Pending và báo giá]
    G --> H[Staff/Admin xem request]
    H --> I{Duyệt?}
    I -- Không --> J[Request Rejected, lưu ghi chú]
    I -- Có --> K[Serializable transaction: kiểm tra lịch lần nữa]
    K --> L{Lịch còn trống?}
    L -- Không --> X
    L -- Có --> M[Cập nhật EndDate/TotalAmount; request Approved]
    M --> N[Tạo PaymentTransaction Extension Pending]
    N --> O[Khách chọn phương thức và thanh toán]
    O --> P[Callback/đối soát đổi trạng thái giao dịch]
    P --> Q([Đơn tiếp tục Renting, hạn mới được giữ])
```

## 4.4 Đánh giá sản phẩm

```mermaid
flowchart LR
    A[Customer gửi review] --> B[CatalogController.Review]
    B --> C[ReviewService kiểm tra đã thuê sản phẩm ở đơn Returned/Completed]
    C --> D{Đủ điều kiện?}
    D -- Không --> E[Trả thông báo lỗi]
    D -- Có --> F{Đã review sản phẩm này?}
    F -- Có --> E
    F -- Chưa --> G[Lưu Review; unique UserId + ProductId]
    G --> H([Hiện đánh giá trên chi tiết sản phẩm])
```

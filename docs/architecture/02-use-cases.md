# 2. Use Case và quyền theo vai trò

Sơ đồ Use Case dạng tổng quan. Mỗi hình chữ nhật bo tròn biểu diễn một nhóm hành động; ranh giới lớn là ứng dụng TechRental.

```mermaid
flowchart LR
    Customer[Khách thuê]
    Staff[Nhân viên]
    Admin[Quản trị viên]
    VnPay[VNPay / Visa]
    Momo[MoMo]

    subgraph System[TechRental]
        UC1([Đăng ký, đăng nhập,<br/>cập nhật hồ sơ KYC])
        UC2([Tìm thiết bị,<br/>xem giá và lịch])
        UC3([Tạo đơn thuê,<br/>chọn cọc và mã giảm giá])
        UC4([Thanh toán khoản thuê])
        UC5([Theo dõi đơn,<br/>gửi yêu cầu gia hạn])
        UC6([Đánh giá thiết bị<br/>sau khi trả])
        UC7([Xử lý khoản thanh toán<br/>tại quầy / VietQR])
        UC8([Xác nhận đơn,<br/>bàn giao và nhận trả])
        UC9([Duyệt gia hạn,<br/>xem đối soát])
        UC10([Ghi nhận hoàn cọc,<br/>phí phạt và quyết toán])
        UC11([Quản lý thiết bị,<br/>danh mục và bảo trì])
        UC12([Quản lý nhân viên,<br/>vai trò và mã giảm giá])
        UC13([Xem dashboard,<br/>đơn quá hạn và báo cáo])
    end

    Customer --> UC1
    Customer --> UC2
    Customer --> UC3
    Customer --> UC4
    Customer --> UC5
    Customer --> UC6
    Staff --> UC7
    Staff --> UC8
    Staff --> UC9
    Staff --> UC10
    Staff --> UC13
    Admin --> UC7
    Admin --> UC8
    Admin --> UC9
    Admin --> UC10
    Admin --> UC11
    Admin --> UC12
    Admin --> UC13
    VnPay <--> UC4
    Momo <--> UC4
```

## Ma trận quyền theo code

| Vai trò | Phạm vi chính | Khai báo tiêu biểu |
|---|---|---|
| Khách (`Customer`) | Hồ sơ; catalog; giỏ; checkout; đơn của mình; gia hạn; đánh giá | `[Authorize(Roles = "Customer")]` trên action trong `BookingController`, `PaymentController`, `CatalogController` |
| Nhân viên (`Staff`) | Đơn thuê, ghi nhận thanh toán tại quầy, giao/nhận thiết bị, gia hạn, hoàn cọc | `[Authorize(Roles = "Admin,Staff")]` trên `OrderProcessController` |
| Quản trị viên (`Admin`) | Tất cả thao tác vận hành và quản lý kho, nhân viên, mã giảm giá | `[Authorize(Roles = "Admin")]` trên `ProductAdminController`, `StaffAdminController`, `CouponAdminController` |
| Khách chưa đăng nhập | Xem trang chủ/catalog/chi tiết; đăng ký; đăng nhập | `AllowAnonymous` hoặc không gắn `Authorize` |

Tên Role là dữ liệu Identity. Khi đổi Role của tài khoản, người đó cần đăng xuất/đăng nhập để cookie claims được làm mới.

## Hành động thường bị nhầm

- Chọn phương thức thanh toán tạo/chọn `PaymentTransaction`; riêng chuyển khoản VietQR được nhân viên đối soát thủ công.
- Xác nhận đơn không đồng nghĩa đã giao máy. Đơn phải qua `Confirmed`, sau đó nhân viên hoàn tất checklist bàn giao mới sang `Renting`.
- Ghi nhận nhận trả máy chưa chắc đã hoàn tất quyết toán. Hoàn cọc/phí phạt có thể còn pending.

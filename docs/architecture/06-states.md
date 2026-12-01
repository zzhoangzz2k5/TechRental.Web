# 6. State Machine - trạng thái

## Đơn thuê (`OrderStatus`)

```mermaid
stateDiagram-v2
    [*] --> Pending: tạo đơn
    Pending --> Confirmed: cổng thành công hoặc Staff ghi nhận + Admin/Staff xác nhận
    Confirmed --> Renting: hoàn thành checklist bàn giao
    Renting --> Returned: nhân viên ghi nhận nhận trả
    Returned --> Completed: không còn hoàn cọc/phí pending
    Returned --> Completed: mọi Refund/Penalty đã quyết toán
    Completed --> [*]
    Cancelled --> [*]
```

`Returned` nghĩa là đã nhận lại thiết bị; `Completed` nghĩa là bước quyết toán cũng xong. Hai khái niệm được tách riêng trong code.

## Giao dịch (`PaymentStatus`)

```mermaid
stateDiagram-v2
    [*] --> Pending: tạo PaymentTransaction
    Pending --> Succeeded: callback hợp lệ hoặc ghi nhận tại quầy
    Pending --> Failed: cổng báo thanh toán thất bại
    Failed --> Pending: khách chọn thử lại/phương thức khác
    Succeeded --> [*]
```

`Cancelled` và `Refunded` có trong enum/schema để biểu diễn trạng thái, nhưng luồng Controller hiện tại không có thao tác nghiệp vụ chủ động chuyển đơn sang `Cancelled` hoặc chuyển giao dịch sang `Refunded`. Hoàn cọc sau khi nhận trả tạo một giao dịch loại `Refund` có trạng thái `Pending`, sau đó chuyển giao dịch đó sang `Succeeded` khi nhân viên ghi nhận.

Các `PaymentType`: `RentalAndDeposit`, `RemainingBalance`, `Extension`, `Penalty`, `Refund`. Các `PaymentMethod`: `VNPay`, `Visa`, `MoMo`, `VietQR`, `Cash`.

## Yêu cầu gia hạn (`ExtensionRequestStatus`)

```mermaid
stateDiagram-v2
    [*] --> Pending: khách gửi yêu cầu
    Pending --> Approved: Admin/Staff duyệt, tạo khoản Extension
    Pending --> Rejected: Admin/Staff từ chối
    Approved --> [*]
    Rejected --> [*]
```

Trạng thái request gia hạn và trạng thái khoản thanh toán là hai trường riêng: một request được Approved nhưng Payment Extension vẫn có thể Pending.

## Vai trò trạng thái và các thao tác

| Chuyển trạng thái | Code thực hiện |
|---|---|
| Pending → Confirmed | `VnPayService`/`MomoService` callback thành công; hoặc `OrderProcessService.ConfirmAsync` sau khi đã ghi nhận tiền |
| Confirmed → Renting | `RefundService.CompleteHandoverAsync` |
| Renting → Returned | `RefundService.RecordReturnAsync` |
| Returned → Completed | `RefundService.SettleAsync` hoặc `RecordDepositRefundAsync`, khi không còn giao dịch refund/penalty pending |
| Extension Pending → Approved/Rejected | `ExtendRentalService.DecideAsync` |

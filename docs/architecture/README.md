# Bộ sơ đồ và hướng dẫn kỹ thuật TechRental

Tài liệu này mô tả **mã nguồn hiện tại** của TechRental.Web. Các sơ đồ dùng Mermaid trong Markdown: mở bằng VS Code có Mermaid preview, GitHub hoặc trình xem Mermaid để thấy hình. Mã Mermaid vẫn có thể sửa như source code.

## Đọc theo thứ tự

1. [Kiến trúc hệ thống và ranh giới thành phần](01-architecture.md)
2. [Use Case và quyền theo vai trò](02-use-cases.md)
3. [Mô hình dữ liệu và quan hệ bảng](03-data-model.md)
4. [Activity: đặt thuê, giao nhận, gia hạn, thanh toán](04-activities.md)
5. [Sequence: các thành phần gọi nhau](05-sequences.md)
6. [State machine: trạng thái đơn, khoản thanh toán, gia hạn](06-states.md)
7. [Bản đồ code và cách lần một chức năng](07-code-map.md)

## Ký hiệu và giới hạn

- Các Controller nhận HTTP request, kiểm tra quyền/model, gọi Service và trả Razor View/JSON/redirect.
- Các thư mục `Modules/*` là **ranh giới logic trong cùng project**, không phải các project độc lập hay microservice.
- `ApplicationDbContext` ánh xạ entity sang SQL Server/LocalDB. Một số quy tắc nằm trong Service chứ không phải constraint SQL.
- “Thanh toán đã ghi nhận” nghĩa là hệ thống lưu trạng thái giao dịch; hoàn tiền thật vẫn cần nhân viên thực hiện chuyển/trao tiền rồi xác nhận trên màn hình.
- Các cổng thanh toán phụ thuộc thông tin merchant và callback hợp lệ. VietQR được tạo trong ứng dụng, việc đối soát do nhân viên thực hiện.

## Luồng tổng quan trong một dòng

`Razor View → Controller → Service nghiệp vụ → ApplicationDbContext/EF Core → SQL Server`

Kết quả quay lại Controller để render View hoặc điều hướng; callback thanh toán đi từ cổng thanh toán vào endpoint riêng.

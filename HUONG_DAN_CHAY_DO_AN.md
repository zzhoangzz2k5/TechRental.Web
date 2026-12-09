# Hướng Dẫn Chạy Đồ Án TechRental (.NET 10 + SQL Server)

Tài liệu này hướng dẫn Quý Thầy/Cô hoặc thành viên mới mở và chạy dự án **TechRental** nhanh nhất trên máy tính cá nhân.

---

## Cách 1: Chạy trực tiếp bằng Visual Studio (Khuyên dùng — Không cần cài thêm phần mềm)

Dự án đã được cấu hình sẵn cơ chế **tự động chuyển về SQL Server LocalDB** trên máy chạy nếu không kết nối tới máy chủ nhóm, đồng thời tự động tạo bảng và nạp dữ liệu mẫu ngay lần chạy đầu tiên:

1. Mở file solution `TechRental.sln` bằng **Visual Studio 2022 / 2026** (hoặc chạy `dotnet run --project TechRental.Web`).
2. Nhấn **`F5`** (hoặc nút **Start**) để chạy ứng dụng.
   - Sau khoảng **1.5 giây**, hệ thống tự động kết nối vào `(localdb)\MSSQLLocalDB` có sẵn của Visual Studio.
   - `DbInitializer` tự động tạo cơ sở dữ liệu `TechRentalDb` cùng đầy đủ **9 danh mục**, **26 thiết bị cho thuê**, **4 mã giảm giá** (`TECH10`, `WELCOME15`, `RENTAL20`, `WINDY`) và **3 tài khoản đăng nhập mẫu**.

---

## Tài Khoản Đăng Nhập Mẫu (Mật khẩu chung: `TechRental123`)

| Vai trò | Email đăng nhập | Mật khẩu | Ghi chú sử dụng |
| :--- | :--- | :--- | :--- |
| **Admin** | `admin@techrental.vn` | `TechRental123` | Quản trị toàn bộ hệ thống tại `/quan-tri` |
| **Staff** | `staff@techrental.vn` | `TechRental123` | Xác nhận đơn, giao/nhận thiết bị, trực chat hỗ trợ |
| **Customer** | `customer.demo@gmail.com` | `TechRental123` | Đã điền sẵn thông tin KYC & CCCD mẫu để đặt thuê 30% + CCCD |

### Mã giảm giá thử nghiệm sẵn có
- `TECH10` (Giảm 10%, tối đa 1.000.000đ, đơn tối thiểu 500.000đ)
- `WELCOME15` (Giảm 15%, tối đa 1.500.000đ, đơn tối thiểu 1.000.000đ)
- `RENTAL20` (Giảm 20%, tối đa 500.000đ, đơn tối thiểu 250.000đ)
- `WINDY` (Giảm 50%, tối đa 1.000.000đ, đơn tối thiểu 5.000.000đ)

---

## Cách 2 (Tùy chọn): Restore file Backup SQL đầy đủ lịch sử 51 đơn hàng mẫu

Nếu Quý Thầy/Cô muốn xem sẵn dữ liệu thống kê và 51 đơn hàng lịch sử trong SQL Server Management Studio (SSMS):

1. Mở **SSMS**, kết nối vào SQL Server local trên máy (ví dụ `(localdb)\MSSQLLocalDB` hoặc `localhost\SQLEXPRESS`).
2. Chuột phải mục **Databases** -> chọn **Restore Database...**
3. Chọn **Device** -> bấm **`...`** -> **Add** -> trỏ tới file:
   `Database\TechRentalDb.bak`
4. Nhấn **OK** để khôi phục xong là đăng nhập bằng đúng 3 tài khoản mẫu ở bảng trên.

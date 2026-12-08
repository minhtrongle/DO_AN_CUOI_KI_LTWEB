# Hệ thống Quản lý Bán hàng và Kho cho Cửa hàng Văn phòng phẩm

Ứng dụng web xây dựng bằng **ASP.NET Core MVC (.NET 10, C#)**, **Entity Framework Core** và **SQL Server**, hiện thực đầy đủ đặc tả 6 tác nhân, 22 Use Case, 27 bảng CSDL chuẩn 3NF và 18 màn hình chức năng (`SCR-01` – `SCR-18`).

## 1. Cấu trúc dự án

- `Database/schema_sqlserver.sql` — Script T-SQL khởi tạo CSDL `StationeryStoreDb` gồm 27 bảng, khóa ngoại, ràng buộc `UNIQUE` và `CHECK` (tồn kho không âm, số lượng dương).
- `StationeryStore.Web/` — Ứng dụng ASP.NET Core MVC:
  - `Models/Entities/` — 27 entity ánh xạ chính xác các bảng trong SQL Server.
  - `Data/StationeryDbContext.cs` & `Data/DbInitializer.cs` — Cấu hình Fluent API và dữ liệu mẫu ban đầu.
  - `Services/` — `SecurityService` (PBKDF2 + RBAC động), `InventoryService` (khóa dòng nguyên tử `UPDLOCK, ROWLOCK`), `OrderService` (chống gửi trùng 60 giây bằng SHA-256 `FR-024`), `PaymentService` (đối chiếu cổng thanh toán giả lập `NFR-012`/`NFR-013`), `DeliveryService` (luồng vận đơn & COD).
  - `Controllers/` & `Views/` — Phân hệ Khách hàng, Cổng thanh toán giả lập, Nhân viên bán hàng, Nhân viên kho, Nhân viên giao hàng và Quản lý cửa hàng.

## 2. Cấu hình SQL Server

Mặc định `StationeryStore.Web/appsettings.json` kết nối tới `.\SQLEXPRESS`:
```json
"DefaultConnection": "Server=.\\SQLEXPRESS;Database=StationeryStoreDb;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true"
```
Có thể chạy `Database/schema_sqlserver.sql` trong SSMS/sqlcmd trước, hoặc chạy trực tiếp ứng dụng (`DbInitializer` sẽ tự động kiểm tra tạo CSDL và nạp dữ liệu mẫu).

## 3. Chạy ứng dụng

```powershell
dotnet run --project StationeryStore.Web/StationeryStore.Web.csproj
```

## 4. Tài khoản Demo (Mật khẩu chung: `123456`)

| Vai trò | Email | Chức năng chính |
| :--- | :--- | :--- |
| `QUAN_LY` | `admin@vpp.vn` | Dashboard báo cáo, Sản phẩm/Danh mục, Tài khoản, Ma trận RBAC, Khách hàng, Nhật ký |
| `NV_BAN_HANG` | `sales@vpp.vn` | Duyệt/từ chối hàng loạt đơn hàng, In phiếu xác nhận/đóng gói, Phân công giao hàng |
| `NV_KHO` | `warehouse@vpp.vn` | Xem tồn kho, Lập & xác nhận nhập kho, Xuất kho theo đơn, Ghi nhận hàng lỗi/hỏng |
| `NV_GIAO_HANG` | `shipper1@vpp.vn` | Danh sách đơn được gán, Mã QR vận đơn, Cập nhật giao nhận & Thu/Nộp COD |
| `KHACH_HANG` | `khachhang@vpp.vn` | Tìm kiếm sản phẩm, Xem xuất xứ, Giỏ hàng, Đặt hàng, Thanh toán giả lập / COD, Hủy đơn |

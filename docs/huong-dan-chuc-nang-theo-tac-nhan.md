# Hướng dẫn chức năng theo tác nhân

Tài liệu này giúp thành viên nhóm tra nhanh chức năng của từng tác nhân, nơi xử lý trong source code và luồng chạy khi trình bày. Tên file bên dưới tính từ thư mục gốc repository.

## 1. Bản đồ kiến trúc nhanh

Ứng dụng dùng ASP.NET Core MVC, Entity Framework Core và SQL Server. Luồng phổ biến:

```text
Razor View (Views/)
  → Controller (Controllers/)
  → Service xử lý nghiệp vụ (Services/) nếu có
  → StationeryDbContext / Entity
  → SQL Server
```

Không phải chức năng nào cũng có Service riêng: một số thao tác quản trị và truy vấn danh sách được thực hiện trực tiếp trong Controller.

### Các file dùng chung

| Thành phần | File | Vai trò |
|---|---|---|
| Đăng ký dịch vụ, kết nối DB, authentication và route | `StationeryStore.Web/Program.cs` | Cấu hình ứng dụng; đăng ký các service và route MVC mặc định. |
| Ánh xạ bảng và quan hệ EF Core | `StationeryStore.Web/Data/StationeryDbContext.cs` | Khai báo `DbSet`, khóa, quan hệ, index và check constraint. |
| Tạo database và dữ liệu demo | `StationeryStore.Web/Data/DbInitializer.cs` | Khởi tạo dữ liệu mẫu khi ứng dụng chạy. |
| Tên vai trò, trạng thái và mã quyền | `StationeryStore.Web/Models/DomainConstants.cs` | Các hằng số như `QUAN_LY`, `NV_KHO`, trạng thái đơn và permission code. |
| Entity dữ liệu | `StationeryStore.Web/Models/Entities/` | Các lớp ánh xạ dữ liệu người dùng, sản phẩm, kho, đơn hàng, thanh toán, vận đơn... |
| CSDL SQL Server | `Database/schema_sqlserver.sql` | Script tạo schema và các ràng buộc CSDL. |
| Băm mật khẩu, đăng nhập, RBAC động | `StationeryStore.Web/Services/SecurityService.cs` | Xác minh mật khẩu, tạo cookie claims, kiểm tra quyền hiện hành trong DB. |
| Kết quả nghiệp vụ dùng chung | `StationeryStore.Web/Services/InventoryService.cs` | Có `ServiceResult`, DTO kho và nghiệp vụ tồn kho. |

### Đăng nhập và phân quyền chung

- Giao diện đăng nhập/đăng ký: `StationeryStore.Web/Views/Account/Login.cshtml`, `Register.cshtml`.
- Xử lý: `StationeryStore.Web/Controllers/AccountController.cs` (`Login`, `DemoLogin`, `OAuthLogin`, `Register`, `Logout`).
- Đăng nhập thành công gọi `SecurityService.SignInUserAsync`, tạo cookie có user ID, tên, vai trò và permission claims; sau đó điều hướng theo vai trò.
- Các action quản trị dùng `[RequirePermission(...)]`. Bộ lọc ở `SecurityService.cs` đọc vai trò/trạng thái và quyền hiện hành từ database trước khi cho phép thực hiện action.
- Trang hồ sơ, liên kết phương thức đăng nhập và thông báo cũng nằm trong `AccountController`; view tương ứng ở `Views/Account/`.

## 2. Tác nhân Khách hàng (`KHACH_HANG`)

**Controller chính:** `StationeryStore.Web/Controllers/HomeController.cs`, `CartController.cs`, `AccountController.cs`  
**Service nghiệp vụ:** `OrderService.cs`, `InventoryService.cs`, `PaymentService.cs` khi đặt hàng/thanh toán  
**Views:** `Views/Home/`, `Views/Cart/`, `Views/Account/`

| Chức năng | Nơi chứa code | Luồng hoạt động |
|---|---|---|
| Xem, tìm kiếm, lọc và sắp xếp sản phẩm | `HomeController.Index`; `Views/Home/Index.cshtml` | Trình duyệt gửi từ khóa/danh mục/giá/thứ tự → Controller lọc sản phẩm đang kinh doanh và danh mục còn hoạt động, tính tồn khả dụng → tạo `StorefrontViewModel` → View hiển thị danh sách. |
| Xem chi tiết, nhà sản xuất, nhà cung cấp và lượng hàng theo kho | `HomeController.ProductDetail`; `Views/Home/ProductDetail.cshtml` | Controller lấy sản phẩm cùng danh mục/nhà sản xuất/nhà cung cấp và tồn kho ở kho hoạt động → View hiển thị chi tiết. |
| Đăng ký tài khoản khách hàng | `AccountController.Register`; `SecurityService.HashPassword`; `Views/Account/Register.cshtml` | Gửi thông tin đăng ký → kiểm tra tên, email hoặc số điện thoại, mật khẩu và trùng lặp → băm mật khẩu → tạo người dùng, hồ sơ khách hàng, giỏ hàng và liên kết đăng nhập → đăng nhập bằng cookie. |
| Đăng nhập, đăng nhập demo/OAuth mô phỏng, đăng xuất | `AccountController.Login`, `DemoLogin`, `OAuthLogin`, `Logout`; `SecurityService` | Tìm tài khoản và kiểm tra trạng thái/mật khẩu (hoặc xử lý liên kết OAuth giả lập) → tạo cookie claims → chuyển đến màn hình theo vai trò; đăng xuất xóa cookie. |
| Xem hồ sơ, liên kết phương thức đăng nhập, xem thông báo | `AccountController.Profile`, `LinkProvider`, `Notifications`; `Views/Account/Profile.cshtml`, `Notifications.cshtml` | Dựa vào user ID trong cookie để lấy dữ liệu thuộc tài khoản → cập nhật liên kết hoặc đánh dấu thông báo đã đọc → hiển thị View. |
| Xem giỏ, thêm/cập nhật/xóa sản phẩm | `CartController.Index`, `Add`, `UpdateQuantity`, `Remove`; `InventoryService.GetTotalAvailableAsync`; `Views/Cart/Index.cshtml` | Controller chỉ lấy giỏ của khách đang đăng nhập → xác nhận sản phẩm còn kinh doanh và số lượng không vượt tồn khả dụng → lưu chi tiết giỏ vào DB → hiển thị giỏ. |
| Checkout và đặt hàng COD/online | `CartController.Checkout`; `OrderService.PlaceOrderAsync`; `InventoryService`; `Views/Cart/Checkout.cshtml` | Khách nhập người nhận/địa chỉ/phương thức → kiểm tra giỏ và sản phẩm → chống đặt trùng trong 60 giây bằng hash SHA-256 → chọn kho đủ hàng, tạm giữ tồn kho trong transaction → tính tiền hàng, phí ship, VAT → tạo đơn/chi tiết đơn, xóa giỏ, ghi lịch sử → COD xem đơn; online được chuyển sang cổng giả lập. |
| Theo dõi đơn, xem chi tiết và hủy đơn | `CartController.MyOrders`, `OrderDetail`, `CancelOrder`; `OrderService.CancelOrderByCustomerAsync`; `Views/Cart/MyOrders.cshtml`, `OrderDetail.cshtml` | Chỉ truy vấn đơn thuộc khách hiện tại → hiển thị trạng thái, vận đơn, hóa đơn và lịch sử → nếu khách hủy khi đơn còn `CHO_XU_LY` và chưa xuất kho thì giải phóng lượng tồn tạm giữ, chuyển trạng thái và ghi lịch sử. |
| Xem hóa đơn | `CartController.Invoice`; `Views/Cart/Invoice.cshtml` | Lấy hóa đơn theo cả mã hóa đơn và customer ID → nếu thuộc khách thì trả View hóa đơn cùng các dòng hàng. |

**Bảng dữ liệu thường liên quan:** `nguoi_dung`, `khach_hang`, `gio_hang`, `chi_tiet_gio_hang`, `san_pham`, `ton_kho`, `don_hang`, `chi_tiet_don_hang`, `hoa_don`, `thong_bao`, `lich_su_thay_doi`.

## 3. Tác nhân Cổng thanh toán giả lập

Đây là tác nhân ngoài được mô phỏng trong ứng dụng, không phải tích hợp với cổng thanh toán thật.

**Controller:** `StationeryStore.Web/Controllers/MockPaymentController.cs`  
**Service:** `StationeryStore.Web/Services/PaymentService.cs` và `OrderService.EnsureInvoiceCreatedAsync`  
**View:** `StationeryStore.Web/Views/MockPayment/Pay.cshtml`

| Chức năng | Nơi chứa code | Luồng hoạt động |
|---|---|---|
| Khởi tạo màn hình/giao dịch thanh toán | `MockPaymentController.Pay`; `PaymentService.InitiateGatewayPaymentAsync` | Khách truy cập thanh toán đơn của chính mình → kiểm tra đơn chưa hủy/từ chối/chưa thanh toán → tạo giao dịch trạng thái khởi tạo và số tiền từ đơn hàng → hiển thị giao diện cổng giả lập. |
| Trả kết quả thành công/thất bại/timeout | `MockPaymentController.Callback`; `PaymentService.ProcessGatewayCallbackAsync` | Callback kiểm tra quyền sở hữu đơn → Service khóa và đọc giao dịch/đơn trong transaction → kiểm tra mã đơn và số tiền → thành công thì cập nhật giao dịch, đánh dấu đơn đã thanh toán, tạo hóa đơn/thông báo/lịch sử; thất bại thì lưu giao dịch thất bại và không đánh dấu đã thanh toán → quay về chi tiết đơn. |

**Lưu ý khi trình bày:** Kết quả thanh toán là do form giao diện giả lập gửi về; không có request thực tới ngân hàng hoặc nhà cung cấp thanh toán. Xử lý callback có kiểm tra giao dịch đã xử lý và đối chiếu số tiền.

## 4. Tác nhân Nhân viên bán hàng (`NV_BAN_HANG`)

**Controller:** `StationeryStore.Web/Controllers/SalesController.cs`  
**Service:** `StationeryStore.Web/Services/OrderService.cs`  
**Views:** `StationeryStore.Web/Views/Sales/Index.cshtml`, `Detail.cshtml`, `PrintSlip.cshtml`

| Chức năng | Nơi chứa code | Luồng hoạt động |
|---|---|---|
| Tìm/lọc danh sách đơn hàng | `SalesController.Index`; `Views/Sales/Index.cshtml` | Controller lọc theo mã đơn/người nhận/khách hàng, trạng thái và ngày → lấy thêm thông tin khách, vận đơn, phiếu xuất và nhân viên giao hàng → View hiển thị để xử lý. |
| Duyệt hoặc từ chối nhiều đơn | `SalesController.BulkAction`; `OrderService.BulkProcessOrdersAsync` | Nhận các đơn đã chọn và hành động → chỉ xử lý đơn đang chờ → duyệt: chuyển sang đã xác nhận và sinh phiếu xuất theo từng kho; từ chối: yêu cầu lý do, hoàn tồn tạm giữ và tạo thông báo cho khách → ghi lịch sử trong transaction. |
| Xem chi tiết và lịch sử đơn | `SalesController.Detail`; `Views/Sales/Detail.cshtml` | Lấy đơn cùng các dòng hàng, giao dịch, phiếu xuất, hóa đơn, vận đơn và lịch sử thay đổi → trả về View. |
| Chuyển đơn sang đóng gói | `SalesController.MoveToPacking`; `OrderService.MoveToPackingAsync` | Controller gửi mã đơn → Service chỉ cho phép đơn `DA_XAC_NHAN` chuyển sang `DANG_DONG_GOI` → ghi người thao tác và lịch sử. |
| Phân công nhân viên giao hàng | `SalesController.AssignDelivery`; `OrderService.AssignDeliveryAsync` | Chọn đơn và nhân viên giao hàng → kiểm tra trạng thái đơn, vai trò nhân viên và chưa có vận đơn → tạo vận đơn, mã vận đơn, trạng thái chờ lấy hàng và thông tin COD → ghi lịch sử. |
| In phiếu xác nhận/đóng gói | `SalesController.PrintSlip`; `Views/Sales/PrintSlip.cshtml` | Controller lấy đơn và dòng hàng → chọn loại phiếu qua tham số `type` → View trình bày phiếu để in. |

**Quyền truy cập:** các action bị giới hạn bằng `RequirePermission` như `ORDER_VIEW`, `ORDER_APPROVE`, `ORDER_ASSIGN_DELIVERY`, `ORDER_PRINT` (mã hằng ở `Models/DomainConstants.cs`).

## 5. Tác nhân Nhân viên kho (`NV_KHO`)

**Controller:** `StationeryStore.Web/Controllers/WarehouseController.cs`  
**Service:** `StationeryStore.Web/Services/InventoryService.cs`  
**Views:** `StationeryStore.Web/Views/Warehouse/Index.cshtml`, `Imports.cshtml`, `Exports.cshtml`, `Adjustments.cshtml`

| Chức năng | Nơi chứa code | Luồng hoạt động |
|---|---|---|
| Xem tồn kho và nhật ký biến động | `WarehouseController.Index`; `Views/Warehouse/Index.cshtml` | Lọc tồn theo kho/tên hoặc mã sản phẩm → lấy các bản ghi tồn, 25 lịch sử gần nhất và số phiếu xuất đang chờ → tạo dashboard model → View hiển thị. |
| Lập và xác nhận phiếu nhập | `WarehouseController.Imports`, `CreateImport`, `ConfirmImport`; `InventoryService.CreateAndConfirmImportAsync`, `ConfirmExistingImportAsync`; `Views/Warehouse/Imports.cshtml` | Nhân viên tạo phiếu với kho, nhà cung cấp và các dòng hàng → Service kiểm tra số lượng/đơn giá → lưu nháp hoặc xác nhận ngay → khi xác nhận, cập nhật/tạo tồn kho và ghi nhật ký trong transaction. Phiếu nháp được xác nhận sau bằng số lượng thực nhận. |
| Xem phiếu xuất và xác nhận xuất theo đơn | `WarehouseController.Exports`, `ConfirmExport`; `InventoryService.ConfirmExportAsync`; `Views/Warehouse/Exports.cshtml` | Controller liệt kê phiếu chờ/xuất → khi xác nhận, Service khóa phiếu và từng dòng tồn → kiểm tra số lượng tồn và lượng đang giữ → trừ cả tồn kho lẫn lượng tạm giữ, cập nhật phiếu và trạng thái đơn sang `DA_XUAT_KHO` → ghi lịch sử, commit transaction. |
| Ghi nhận hàng lỗi/hỏng/hết hạn/kiểm kê | `WarehouseController.Adjustments`, `RecordAdjustment`; `InventoryService.RecordAdjustmentAsync`; `Views/Warehouse/Adjustments.cshtml` | Nhân viên chọn kho, sản phẩm, loại và số lượng điều chỉnh, nhập lý do → Service xác thực dữ liệu, khóa tồn và kiểm tra lượng khả dụng → giảm tồn, tạo phiếu điều chỉnh và lịch sử → commit transaction. |

**Điểm kỹ thuật đáng nhớ:** Các thao tác tồn quan trọng dùng transaction và câu SQL có `UPDLOCK, ROWLOCK` trong `InventoryService` để khóa dòng tồn khi xử lý đồng thời.

## 6. Tác nhân Nhân viên giao hàng (`NV_GIAO_HANG`)

**Controller:** `StationeryStore.Web/Controllers/DeliveryController.cs`  
**Service:** `StationeryStore.Web/Services/DeliveryService.cs`  
**View:** `StationeryStore.Web/Views/Delivery/Index.cshtml`

| Chức năng | Nơi chứa code | Luồng hoạt động |
|---|---|---|
| Xem các vận đơn được giao cho mình | `DeliveryController.Index`; `Views/Delivery/Index.cshtml` | Controller lấy user ID trong cookie → chỉ truy vấn vận đơn có `MaNvGiao` trùng ID đó → có thể lọc trạng thái → sắp xếp đơn chờ lấy hàng/đang giao trước → hiển thị. |
| Cập nhật trạng thái giao hàng | `DeliveryController.UpdateStatus`; `DeliveryService.UpdateDeliveryStatusAsync` | Controller gửi vận đơn và trạng thái mới → Service xác minh vận đơn thuộc shipper, chỉ cho phép chuyển trạng thái hợp lệ và bắt buộc lý do nếu giao thất bại → cập nhật vận đơn/đơn hàng, COD nếu giao thành công, hóa đơn/thông báo nếu cần và lịch sử → commit transaction. |
| Xác nhận nộp tiền COD | `DeliveryController.RemitCod`; `DeliveryService.MarkCodRemittedAsync` | Controller kiểm tra vận đơn thuộc shipper (trừ quản lý) → Service chỉ nhận vận đơn giao thành công đang chờ nộp COD → chuyển sang đã nộp và ghi lịch sử. |

**Trạng thái giao chính:** `CHO_LAY_HANG → DANG_GIAO → GIAO_THANH_CONG` hoặc `GIAO_THAT_BAI`. Khi giao COD thành công, Service ghi nhận khoản thu và giao dịch COD; hóa đơn được tạo và khách nhận thông báo.

## 7. Tác nhân Quản lý cửa hàng (`QUAN_LY`)

**Controller:** `StationeryStore.Web/Controllers/AdminController.cs`  
**Views:** `StationeryStore.Web/Views/Admin/`  
**Service dùng chung:** `SecurityService` cho mật khẩu/RBAC; `DeliveryService` cho đối soát COD.

| Chức năng | Nơi chứa code | Luồng hoạt động |
|---|---|---|
| Dashboard doanh thu, đơn, sản phẩm bán chạy, tồn thấp và COD chờ nộp | `AdminController.Dashboard`, `ConfirmCodRemit`; `Views/Admin/Dashboard.cshtml` | Quản lý chọn khoảng ngày → Controller tổng hợp dữ liệu đơn/giao dịch, top sản phẩm, tồn dưới ngưỡng và COD chờ nộp → View hiển thị báo cáo; xác nhận nộp COD gọi `DeliveryService`. |
| Quản lý sản phẩm | `AdminController.Products`, `SaveProduct`, `ToggleProductStatus`; `Views/Admin/Products.cshtml` | Tìm danh sách và dữ liệu danh mục/NSX/NCC/kho → thêm hoặc cập nhật sản phẩm sau kiểm tra mã/giá → sản phẩm mới nhận bản ghi tồn 0 ở các kho hoạt động; trạng thái kinh doanh có thể bật/tắt. |
| Quản lý danh mục | `AdminController.Categories`, `SaveCategory`, `ToggleCategoryStatus`; `Views/Admin/Categories.cshtml` | Lấy danh mục và số sản phẩm → thêm/cập nhật sau kiểm tra mã/tên → bật/tắt trạng thái sử dụng. |
| Quản lý tài khoản và tạo nhân viên | `AdminController.Users`, `CreateStaff`, `ToggleUserStatus`; `Views/Admin/Users.cshtml`; `SecurityService.HashPassword` | Tìm/lọc người dùng theo từ khóa/vai trò → khi tạo, băm mật khẩu và tạo hồ sơ khách hàng hoặc nhân viên tùy vai trò → cho phép cập nhật trạng thái, không cho tự khóa/xóa tài khoản đang đăng nhập. |
| Cấu hình ma trận RBAC | `AdminController.Rbac`, `SaveRbac`; `Views/Admin/Rbac.cshtml`; `SecurityService.RequirePermissionAttribute` | Controller tải vai trò, quyền và cặp đang gán → nhận các cặp role-permission được chọn → lưu lại ma trận, luôn giữ quyền `RBAC_MANAGE` cho quản lý → bộ lọc kiểm tra quyền hiện hành ở các request sau. |
| Tra cứu khách hàng và lịch sử mua hàng | `AdminController.Customers`, `CustomerDetail`; `Views/Admin/Customers.cshtml`, `CustomerDetail.cshtml` | Tìm theo tên/email/số điện thoại → xem hồ sơ khách cùng danh sách đơn/hóa đơn → hiển thị chi tiết. |
| Xem nhật ký thay đổi hệ thống | `AdminController.AuditLogs`; `Views/Admin/AuditLogs.cshtml` | Lọc tùy chọn theo loại đối tượng → lấy tối đa 100 bản ghi mới nhất kèm người thực hiện/vai trò → hiển thị. |

## 8. Gợi ý phân chia cho nhóm 4 người

Đây chỉ là cách chia theo độ liên quan của luồng, nhóm có thể đổi theo phân công thực tế:

| Thành viên | Tác nhân gợi ý | Trọng tâm cần nắm |
|---|---|---|
| Thành viên 1 | Khách hàng + Cổng thanh toán giả lập | `HomeController`, `CartController`, `AccountController`, `MockPaymentController`; `OrderService`, `PaymentService`. |
| Thành viên 2 | Nhân viên bán hàng + Nhân viên giao hàng | `SalesController`, `DeliveryController`; luồng duyệt đơn → phân công → giao hàng trong `OrderService`/`DeliveryService`. |
| Thành viên 3 | Nhân viên kho | `WarehouseController`, `InventoryService`; nhập, xuất, điều chỉnh và khóa tồn kho. |
| Thành viên 4 | Quản lý cửa hàng | `AdminController`; báo cáo, danh mục/sản phẩm, tài khoản, RBAC, khách hàng, audit log. |

Mỗi thành viên nên lần theo một chức năng hoàn chỉnh từ View đến Service/DB và thử trình bày: **người dùng thao tác gì → action nào nhận request → điều kiện nghiệp vụ nào được kiểm tra → dữ liệu nào thay đổi → kết quả hiển thị ở đâu**.

## 9. Cách tra cứu nhanh khi giảng viên hỏi

1. Tìm tác nhân ở mục 2–7 và xác định tên chức năng.
2. Mở View tương ứng trong `StationeryStore.Web/Views/`.
3. Mở action cùng tên/nhóm trong Controller đã ghi; với thao tác nghiệp vụ, tiếp tục sang Service.
4. Nếu hỏi dữ liệu, mở `StationeryDbContext.cs` để tìm `DbSet`/quan hệ, rồi tìm entity tương ứng trong `Models/Entities/` hoặc bảng trong `Database/schema_sqlserver.sql`.
5. Nếu hỏi quyền, kiểm tra `[RequirePermission(...)]` tại Controller/action và logic kiểm quyền trong `Services/SecurityService.cs`.

## 10. Phạm vi và lưu ý

- Tên tác nhân và tài khoản demo được mô tả trong `README.md`; đường dẫn chức năng trong tài liệu này được đối chiếu với Controller, Service và Views hiện có.
- Các action không gọi service riêng được ghi đúng theo hiện trạng: một số truy vấn và thao tác quản trị nằm trực tiếp trong `AdminController`.
- Màn hình/callback thanh toán là giả lập trong ứng dụng, không đại diện cho tích hợp thanh toán thật.
- Các sơ đồ `UC`/`SCR` trong XML comment và README là mã tham chiếu tài liệu; luồng ở trên ưu tiên mô tả hành vi đang thấy trong source code.

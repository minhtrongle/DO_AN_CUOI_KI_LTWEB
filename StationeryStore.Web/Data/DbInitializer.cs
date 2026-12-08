using Microsoft.EntityFrameworkCore;
using StationeryStore.Web.Models;
using StationeryStore.Web.Models.Entities;
using StationeryStore.Web.Services;

namespace StationeryStore.Web.Data;

public static class DbInitializer
{
    public static async Task InitializeAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<StationeryDbContext>();
        var security = scope.ServiceProvider.GetRequiredService<ISecurityService>();

        await db.Database.EnsureCreatedAsync();

        if (await db.VaiTros.AnyAsync())
            return;

        // 1. Seed Roles
        var roleKhach = new VaiTro { TenVaiTro = RoleNames.KhachHang, MoTa = "Khách hàng mua sắm trực tuyến" };
        var roleBh = new VaiTro { TenVaiTro = RoleNames.NvBanHang, MoTa = "Nhân viên bán hàng: tiếp nhận, duyệt, đóng gói và điều phối đơn" };
        var roleKho = new VaiTro { TenVaiTro = RoleNames.NvKho, MoTa = "Nhân viên kho: nhập kho, xuất kho và điều chỉnh tồn kho" };
        var roleGiao = new VaiTro { TenVaiTro = RoleNames.NvGiaoHang, MoTa = "Nhân viên giao hàng: nhận vận đơn, giao hàng và đối soát COD" };
        var roleQl = new VaiTro { TenVaiTro = RoleNames.QuanLy, MoTa = "Quản lý cửa hàng: quản trị toàn hệ thống, RBAC và báo cáo" };

        db.VaiTros.AddRange(roleKhach, roleBh, roleKho, roleGiao, roleQl);
        await db.SaveChangesAsync();

        // 2. Seed Permissions
        var permDefs = new (string Code, string Name)[]
        {
            (PermissionCodes.OrderView, "Xem danh sách & chi tiết đơn hàng"),
            (PermissionCodes.OrderApprove, "Duyệt / từ chối đơn hàng (lẻ & hàng loạt)"),
            (PermissionCodes.OrderPrint, "In phiếu xác nhận & phiếu đóng gói"),
            (PermissionCodes.OrderAssignDelivery, "Điều phối xuất kho & phân công giao hàng"),

            (PermissionCodes.StockView, "Xem danh sách sản phẩm & tồn kho"),
            (PermissionCodes.StockImport, "Lập & xác nhận phiếu nhập kho"),
            (PermissionCodes.StockExport, "Xác nhận xuất kho theo đơn hàng"),
            (PermissionCodes.StockAdjust, "Ghi nhận hàng lỗi / hư hỏng / hết hạn"),

            (PermissionCodes.DeliveryViewAssigned, "Xem đơn hàng được phân công giao"),
            (PermissionCodes.DeliveryUpdateStatus, "Cập nhật trạng thái vận đơn"),
            (PermissionCodes.DeliveryCodReconcile, "Ghi nhận & đối soát tiền thu hộ COD"),

            (PermissionCodes.CatalogManage, "Quản lý sản phẩm, danh mục, NSX, NCC"),
            (PermissionCodes.UserManage, "Quản lý tài khoản người dùng & nhân viên"),
            (PermissionCodes.RbacManage, "Thiết lập phân quyền theo vai trò (RBAC)"),
            (PermissionCodes.CustomerManage, "Tra cứu & quản lý thông tin khách hàng"),
            (PermissionCodes.ReportView, "Xem báo cáo doanh thu, đơn hàng & tồn kho"),
            (PermissionCodes.AuditView, "Giám sát nhật ký thay đổi toàn hệ thống")
        };

        var perms = permDefs.Select(p => new Quyen { MaCodeQuyen = p.Code, TenQuyen = p.Name }).ToList();
        db.Quyens.AddRange(perms);
        await db.SaveChangesAsync();

        var permByCode = perms.ToDictionary(p => p.MaCodeQuyen, p => p.MaQuyen);

        void Grant(VaiTro role, params string[] codes)
        {
            foreach (var c in codes)
            {
                db.VaiTroQuyens.Add(new VaiTroQuyen { MaVaiTro = role.MaVaiTro, MaQuyen = permByCode[c] });
            }
        }

        Grant(roleBh,
            PermissionCodes.OrderView, PermissionCodes.OrderApprove,
            PermissionCodes.OrderPrint, PermissionCodes.OrderAssignDelivery);

        Grant(roleKho,
            PermissionCodes.StockView, PermissionCodes.StockImport,
            PermissionCodes.StockExport, PermissionCodes.StockAdjust);

        Grant(roleGiao,
            PermissionCodes.DeliveryViewAssigned, PermissionCodes.DeliveryUpdateStatus,
            PermissionCodes.DeliveryCodReconcile);

        // Manager gets all operational + admin permissions
        Grant(roleQl, perms.Select(p => p.MaCodeQuyen).ToArray());
        await db.SaveChangesAsync();

        // 3. Seed Demo Users (all use password "123456" for convenient evaluation)
        var now = DateTime.Now;
        NguoiDung MakeUser(VaiTro role, string name, string email, string phone)
        {
            var u = new NguoiDung
            {
                MaVaiTro = role.MaVaiTro,
                HoTen = name,
                Email = email,
                SoDienThoai = phone,
                TrangThai = UserStatuses.HoatDong,
                NgayTao = now,
                NgayCapNhat = now
            };
            u.MatKhauBam = security.HashPassword(u, "123456");
            return u;
        }

        var uAdmin = MakeUser(roleQl, "Lê Minh Trọng (Quản lý)", "admin@vpp.vn", "0901000001");
        var uSales = MakeUser(roleBh, "Huỳnh Hoàng Thu Anh (Bán hàng)", "sales@vpp.vn", "0901000002");
        var uWare = MakeUser(roleKho, "Nguyễn Thị Ngọc Minh (Kho)", "warehouse@vpp.vn", "0901000003");
        var uShip1 = MakeUser(roleGiao, "Phạm Ngọc Thanh Hằng (Giao hàng)", "shipper1@vpp.vn", "0901000004");
        var uShip2 = MakeUser(roleGiao, "Trần Văn Nam (Giao hàng)", "shipper2@vpp.vn", "0901000005");
        var uCust1 = MakeUser(roleKhach, "Nguyễn An Bình", "khachhang@vpp.vn", "0909123456");
        var uCust2 = MakeUser(roleKhach, "Trần Thảo Vy", "thaovy@gmail.com", "0912345678");

        db.NguoiDungs.AddRange(uAdmin, uSales, uWare, uShip1, uShip2, uCust1, uCust2);
        await db.SaveChangesAsync();

        db.NhanViens.AddRange(
            new NhanVien { MaNhanVien = uAdmin.MaNguoiDung, MaCodeNv = "NV-QL01", ChucVu = "Quản lý cửa hàng", NgayVaoLam = now.Date.AddYears(-2) },
            new NhanVien { MaNhanVien = uSales.MaNguoiDung, MaCodeNv = "NV-BH01", ChucVu = "Nhân viên bán hàng", NgayVaoLam = now.Date.AddYears(-1) },
            new NhanVien { MaNhanVien = uWare.MaNguoiDung, MaCodeNv = "NV-KH01", ChucVu = "Nhân viên kho", NgayVaoLam = now.Date.AddMonths(-10) },
            new NhanVien { MaNhanVien = uShip1.MaNguoiDung, MaCodeNv = "NV-GH01", ChucVu = "Nhân viên giao hàng", NgayVaoLam = now.Date.AddMonths(-8) },
            new NhanVien { MaNhanVien = uShip2.MaNguoiDung, MaCodeNv = "NV-GH02", ChucVu = "Nhân viên giao hàng", NgayVaoLam = now.Date.AddMonths(-5) }
        );

        db.KhachHangs.AddRange(
            new KhachHang { MaKhachHang = uCust1.MaNguoiDung, DiaChiMacDinh = "123 Lê Lợi, Phường Bến Thành, Quận 1, TP.HCM", TongChiTieu = 350000m },
            new KhachHang { MaKhachHang = uCust2.MaNguoiDung, DiaChiMacDinh = "45 Nguyễn Huệ, Quận 1, TP.HCM", TongChiTieu = 0m }
        );

        foreach (var u in new[] { uAdmin, uSales, uWare, uShip1, uShip2, uCust1, uCust2 })
        {
            db.LienKetDangNhaps.Add(new LienKetDangNhap
            {
                MaNguoiDung = u.MaNguoiDung,
                NhaCungCapAuth = AuthProviders.Email,
                ProviderUserId = u.Email!,
                DaXacThuc = true,
                NgayLienKet = now
            });
        }
        await db.SaveChangesAsync();

        db.GioHangs.AddRange(
            new GioHang { MaKhachHang = uCust1.MaNguoiDung, NgayCapNhat = now },
            new GioHang { MaKhachHang = uCust2.MaNguoiDung, NgayCapNhat = now }
        );

        // 4. Seed Catalog (Categories, Manufacturers, Suppliers, Warehouses)
        var catBut = new DanhMuc { MaCodeDm = "DM-BUT", TenDanhMuc = "Bút viết & Mực", MoTa = "Bút bi, bút gel, bút lông bảng, bút dạ quang" };
        var catGiay = new DanhMuc { MaCodeDm = "DM-GIAY", TenDanhMuc = "Giấy in & Sổ vở", MoTa = "Giấy A4/A3, sổ tay, vở học sinh, giấy note" };
        var catFile = new DanhMuc { MaCodeDm = "DM-FILE", TenDanhMuc = "Bìa hồ sơ & Lưu trữ", MoTa = "Bìa còng, bìa lá, kẹp tài liệu" };
        var catDungCu = new DanhMuc { MaCodeDm = "DM-DUNGCU", TenDanhMuc = "Dụng cụ văn phòng", MoTa = "Bấm kim, kéo, băng keo, thước kẻ, máy tính" };
        var catHocTap = new DanhMuc { MaCodeDm = "DM-HOCTAP", TenDanhMuc = "Dụng cụ học tập & Mỹ thuật", MoTa = "Bút chì màu, tẩy, compa, bảng vẽ" };
        db.DanhMucs.AddRange(catBut, catGiay, catFile, catDungCu, catHocTap);

        var nsxThienLong = new NhaSanXuat { TenNsx = "Tập đoàn Thiên Long", QuocGia = "Việt Nam" };
        var nsxDoubleA = new NhaSanXuat { TenNsx = "Double A (1991)", QuocGia = "Thái Lan" };
        var nsxCasio = new NhaSanXuat { TenNsx = "Casio / Deli Group", QuocGia = "Nhật Bản / Trung Quốc" };
        var nsxHongHa = new NhaSanXuat { TenNsx = "Văn phòng phẩm Hồng Hà", QuocGia = "Việt Nam" };
        db.NhaSanXuats.AddRange(nsxThienLong, nsxDoubleA, nsxCasio, nsxHongHa);

        var nccAbc = new NhaCungCap { TenNcc = "Công ty Phân phối VPP Sài Gòn ABC", SoDienThoai = "02838221100", Email = "sales@vppsaigon.vn", DiaChi = "210 CMT8, Q.3, TP.HCM" };
        var nccNamLong = new NhaCungCap { TenNcc = "Nhà cung cấp Giấy & Mực Nam Long", SoDienThoai = "02839112233", Email = "contact@namlongpaper.vn", DiaChi = "88 Kinh Dương Vương, Q.6, TP.HCM" };
        var nccDeliVn = new NhaCungCap { TenNcc = "Công ty Thiết bị Văn phòng Thành Đạt", SoDienThoai = "02837445566", Email = "order@thanhdat.vn", DiaChi = "15 Điện Biên Phủ, Bình Thạnh, TP.HCM" };
        db.NhaCungCaps.AddRange(nccAbc, nccNamLong, nccDeliVn);

        var khoHcm = new KhoHang { TenKho = "Kho Trung Tâm - Quận 1 TP.HCM", DiaChi = "08C Tống Hữu Định / Nguyễn Hữu Cảnh, TP.HCM", TrangThai = "HOAT_DONG" };
        var khoThuDuc = new KhoHang { TenKho = "Kho Chi Nhánh - TP. Thủ Đức", DiaChi = "120 Xa Lộ Hà Nội, TP. Thủ Đức, TP.HCM", TrangThai = "HOAT_DONG" };
        db.KhoHangs.AddRange(khoHcm, khoThuDuc);
        await db.SaveChangesAsync();

        // 5. Seed 12 Stationery Products
        var products = new List<SanPham>
        {
            new() { MaCodeSp = "SP-001", TenSanPham = "Bút bi Thiên Long TL-027 (Xanh)", MaDanhMuc = catBut.MaDanhMuc, MaNsx = nsxThienLong.MaNsx, MaNcc = nccAbc.MaNcc, DonViTinh = "Cây", GiaBan = 5000m, HinhAnhUrl = "/images/products/pen-blue.svg", MoTa = "Bút bi ngòi 0.5mm viết êm, mực ra đều, phù hợp văn phòng và học sinh." },
            new() { MaCodeSp = "SP-002", TenSanPham = "Hộp 20 Bút bi Thiên Long TL-079", MaDanhMuc = catBut.MaDanhMuc, MaNsx = nsxThienLong.MaNsx, MaNcc = nccAbc.MaNcc, DonViTinh = "Hộp", GiaBan = 85000m, HinhAnhUrl = "/images/products/pen-box.svg", MoTa = "Combo hộp 20 cây bút bi văn phòng tiết kiệm, mực xanh đậm bền màu." },
            new() { MaCodeSp = "SP-003", TenSanPham = "Bút dạ quang Pastel bộ 6 màu", MaDanhMuc = catBut.MaDanhMuc, MaNsx = nsxCasio.MaNsx, MaNcc = nccDeliVn.MaNcc, DonViTinh = "Bộ", GiaBan = 45000m, HinhAnhUrl = "/images/products/highlighter.svg", MoTa = "Bộ 6 bút highlight màu pastel dịu mắt, không thấm qua trang giấy." },
            new() { MaCodeSp = "SP-004", TenSanPham = "Giấy in Double A A4 80gsm (500 tờ)", MaDanhMuc = catGiay.MaDanhMuc, MaNsx = nsxDoubleA.MaNsx, MaNcc = nccNamLong.MaNcc, DonViTinh = "Ram", GiaBan = 92000m, HinhAnhUrl = "/images/products/paper-a4.svg", MoTa = "Giấy in cao cấp độ trắng 165 CIE, bề mặt mịn chống kẹt giấy 2 mặt." },
            new() { MaCodeSp = "SP-005", TenSanPham = "Vở ô ly Hồng Hà 200 trang", MaDanhMuc = catGiay.MaDanhMuc, MaNsx = nsxHongHa.MaNsx, MaNcc = nccNamLong.MaNcc, DonViTinh = "Cuốn", GiaBan = 18000m, HinhAnhUrl = "/images/products/notebook.svg", MoTa = "Giấy 70gsm chống lóa mắt, bìa cứng cán mờ chống thấm nước." },
            new() { MaCodeSp = "SP-006", TenSanPham = "Giấy ghi chú Sticky Note 3x3 inch (100 tờ)", MaDanhMuc = catGiay.MaDanhMuc, MaNsx = nsxCasio.MaNsx, MaNcc = nccDeliVn.MaNcc, DonViTinh = "Xấp", GiaBan = 15000m, HinhAnhUrl = "/images/products/sticky-note.svg", MoTa = "Keo dán chắc chắn, dễ bóc không để lại vết trên màn hình hoặc tài liệu." },
            new() { MaCodeSp = "SP-007", TenSanPham = "Bìa còng bật A4 7cm KingJim", MaDanhMuc = catFile.MaDanhMuc, MaNsx = nsxCasio.MaNsx, MaNcc = nccDeliVn.MaNcc, DonViTinh = "Cái", GiaBan = 55000m, HinhAnhUrl = "/images/products/folder-ring.svg", MoTa = "Bìa còng lưu trữ được tới 500 tờ A4, khóa thép mạ kẽm bền bỉ." },
            new() { MaCodeSp = "SP-008", TenSanPham = "Xấp 20 Bìa lá lỗ A4 trong suốt", MaDanhMuc = catFile.MaDanhMuc, MaNsx = nsxThienLong.MaNsx, MaNcc = nccAbc.MaNcc, DonViTinh = "Xấp", GiaBan = 28000m, HinhAnhUrl = "/images/products/plastic-sleeve.svg", MoTa = "Nhựa PP dẻo dai dày 0.05mm, bảo vệ chứng từ khỏi ẩm mốc và bụi bẩn." },
            new() { MaCodeSp = "SP-009", TenSanPham = "Máy bấm kim số 10 kèm 1000 kim", MaDanhMuc = catDungCu.MaDanhMuc, MaNsx = nsxCasio.MaNsx, MaNcc = nccDeliVn.MaNcc, DonViTinh = "Bộ", GiaBan = 38000m, HinhAnhUrl = "/images/products/stapler.svg", MoTa = "Thân thép bọc nhựa ABS chắc tay, bấm tối đa 20 tờ giấy A4." },
            new() { MaCodeSp = "SP-010", TenSanPham = "Kéo văn phòng thép không gỉ 18cm", MaDanhMuc = catDungCu.MaDanhMuc, MaNsx = nsxCasio.MaNsx, MaNcc = nccDeliVn.MaNcc, DonViTinh = "Cây", GiaBan = 32000m, HinhAnhUrl = "/images/products/scissors.svg", MoTa = "Lưỡi kéo sắc bén chống gỉ sét, tay cầm bọc cao su êm ái." },
            new() { MaCodeSp = "SP-011", TenSanPham = "Máy tính bỏ túi Casio FX-580VN X", MaDanhMuc = catHocTap.MaDanhMuc, MaNsx = nsxCasio.MaNsx, MaNcc = nccDeliVn.MaNcc, DonViTinh = "Cái", GiaBan = 680000m, HinhAnhUrl = "/images/products/calculator.svg", MoTa = "521 tính năng khoa học, màn hình LCD độ phân giải cao, được phép mang vào phòng thi." },
            new() { MaCodeSp = "SP-012", TenSanPham = "Hộp 24 Bút chì màu Thiên Long Colokit", MaDanhMuc = catHocTap.MaDanhMuc, MaNsx = nsxThienLong.MaNsx, MaNcc = nccAbc.MaNcc, DonViTinh = "Hộp", GiaBan = 65000m, HinhAnhUrl = "/images/products/color-pencils.svg", MoTa = "Màu sắc tươi sáng chuẩn mỹ thuật, ruột chì mềm khó gãy khi chuốt." }
        };

        db.SanPhams.AddRange(products);
        await db.SaveChangesAsync();

        // 6. Seed Inventory across 2 warehouses (including 1 low-stock alert item SP-011)
        foreach (var sp in products)
        {
            int qty1 = sp.MaCodeSp == "SP-011" ? 6 : 120;
            int qty2 = sp.MaCodeSp == "SP-011" ? 3 : 45;

            db.TonKhos.AddRange(
                new TonKho { MaSanPham = sp.MaSanPham, MaKho = khoHcm.MaKho, SoLuongTon = qty1, SoLuongTamGiu = 0, NgayCapNhat = now },
                new TonKho { MaSanPham = sp.MaSanPham, MaKho = khoThuDuc.MaKho, SoLuongTon = qty2, SoLuongTamGiu = 0, NgayCapNhat = now }
            );
        }
        await db.SaveChangesAsync();

        // 7. Seed 1 completed sample order + invoice + 1 pending sample order for immediate demo
        var sampleCompleted = new DonHang
        {
            MaCodeDon = "DH-20261201-1001",
            MaKhachHang = uCust1.MaNguoiDung,
            MaNvBanHang = uSales.MaNguoiDung,
            TenNguoiNhan = "Nguyễn An Bình",
            SdtNguoiNhan = "0909123456",
            DiaChiGiao = "123 Lê Lợi, Q.1, TP.HCM",
            PhuongThucTt = PaymentMethods.TrucTuyen,
            TongTienHang = 324000m,
            PhiVanChuyen = 0m,
            Thue = 26000m,
            PhuPhi = 0m,
            TongThanhToan = 350000m,
            TrangThaiDon = OrderStatuses.DaGiao,
            TrangThaiTt = PaymentStatuses.DaThanhToan,
            HashGioHang = "SEED-HASH-1001",
            NgayDat = now.AddDays(-3),
            NgayCapNhat = now.AddDays(-1)
        };
        sampleCompleted.ChiTiets.Add(new ChiTietDonHang
        {
            MaSanPham = products[3].MaSanPham, // Double A
            MaKho = khoHcm.MaKho,
            SoLuong = 3,
            DonGia = 92000m,
            ThanhTien = 276000m
        });
        sampleCompleted.ChiTiets.Add(new ChiTietDonHang
        {
            MaSanPham = products[0].MaSanPham, // Pen
            MaKho = khoHcm.MaKho,
            SoLuong = 9,
            DonGia = 5000m,
            ThanhTien = 45000m
        });
        db.DonHangs.Add(sampleCompleted);
        await db.SaveChangesAsync();

        db.GiaoDichThanhToans.Add(new GiaoDichThanhToan
        {
            MaDonHang = sampleCompleted.MaDonHang,
            PhuongThuc = PaymentMethods.CongGiaLap,
            MaGdCongTt = "MOCKGW-SEED-1001",
            SoTien = 350000m,
            TrangThai = PaymentStatuses.ThanhCong,
            ThongDiepPhanHoi = "Thanh toán trực tuyến thành công",
            ThoiGianGd = now.AddDays(-3)
        });
        db.HoaDons.Add(new HoaDon
        {
            SoHoaDon = "HD-20261201-0001",
            MaDonHang = sampleCompleted.MaDonHang,
            MaKhachHang = uCust1.MaNguoiDung,
            TongCong = 350000m,
            NgayXuatHd = now.AddDays(-3)
        });
        db.VanDons.Add(new VanDon
        {
            MaCodeVanDon = "VD-20261201-1001",
            MaDonHang = sampleCompleted.MaDonHang,
            MaNvGiao = uShip1.MaNguoiDung,
            MaNvPhanCong = uSales.MaNguoiDung,
            TrangThaiGiao = DeliveryStatuses.GiaoThanhCong,
            TienThuHoCod = 0m,
            TrangThaiNopCod = CodRemitStatuses.KhongApDung,
            NgayPhanCong = now.AddDays(-2),
            NgayHoanTat = now.AddDays(-1)
        });

        // 1 Pending COD order awaiting Sales review
        var pendingOrder = new DonHang
        {
            MaCodeDon = "DH-20261208-2002",
            MaKhachHang = uCust1.MaNguoiDung,
            TenNguoiNhan = "Nguyễn An Bình",
            SdtNguoiNhan = "0909123456",
            DiaChiGiao = "123 Lê Lợi, Q.1, TP.HCM",
            PhuongThucTt = PaymentMethods.Cod,
            TongTienHang = 140000m,
            PhiVanChuyen = 20000m,
            Thue = 11200m,
            PhuPhi = 0m,
            TongThanhToan = 171200m,
            TrangThaiDon = OrderStatuses.ChoXuLy,
            TrangThaiTt = PaymentStatuses.ChuaThanhToan,
            HashGioHang = "SEED-HASH-2002",
            NgayDat = now.AddHours(-2),
            NgayCapNhat = now.AddHours(-2)
        };
        pendingOrder.ChiTiets.Add(new ChiTietDonHang
        {
            MaSanPham = products[1].MaSanPham, // Box 20 pens (85,000)
            MaKho = khoHcm.MaKho,
            SoLuong = 1,
            DonGia = 85000m,
            ThanhTien = 85000m
        });
        pendingOrder.ChiTiets.Add(new ChiTietDonHang
        {
            MaSanPham = products[6].MaSanPham, // Folder (55,000)
            MaKho = khoHcm.MaKho,
            SoLuong = 1,
            DonGia = 55000m,
            ThanhTien = 55000m
        });
        db.DonHangs.Add(pendingOrder);

        // Reserve stock for pendingOrder so ton_kho stays consistent
        var tonPenBox = await db.TonKhos.FirstAsync(t => t.MaSanPham == products[1].MaSanPham && t.MaKho == khoHcm.MaKho);
        tonPenBox.SoLuongTamGiu += 1;
        var tonFolder = await db.TonKhos.FirstAsync(t => t.MaSanPham == products[6].MaSanPham && t.MaKho == khoHcm.MaKho);
        tonFolder.SoLuongTamGiu += 1;

        await db.SaveChangesAsync();

        db.LichSuThayDois.AddRange(
            new LichSuThayDoi
            {
                DoiTuong = AuditTargets.DonHang,
                MaDoiTuong = sampleCompleted.MaDonHang,
                TrangThaiCu = OrderStatuses.ChoXuLy,
                TrangThaiMoi = OrderStatuses.DaGiao,
                NoiDungThayDoi = "Đơn hàng mẫu đã hoàn tất quy trình bán hàng & giao vận",
                MaNguoiThucHien = uSales.MaNguoiDung,
                ThoiGian = now.AddDays(-1)
            },
            new LichSuThayDoi
            {
                DoiTuong = AuditTargets.DonHang,
                MaDoiTuong = pendingOrder.MaDonHang,
                TrangThaiCu = null,
                TrangThaiMoi = OrderStatuses.ChoXuLy,
                NoiDungThayDoi = "Khách hàng đặt đơn COD mẫu đang chờ duyệt",
                MaNguoiThucHien = uCust1.MaNguoiDung,
                ThoiGian = now.AddHours(-2)
            }
        );

        db.ThongBaos.Add(new ThongBao
        {
            MaNguoiDung = uCust1.MaNguoiDung,
            MaDonHang = pendingOrder.MaDonHang,
            TieuDe = $"Đặt hàng thành công #{pendingOrder.MaCodeDon}",
            NoiDung = "Đơn hàng COD 171.200 đ đang chờ nhân viên bán hàng xác nhận.",
            DaDoc = false,
            NgayTao = now.AddHours(-2)
        });

        await db.SaveChangesAsync();
    }
}

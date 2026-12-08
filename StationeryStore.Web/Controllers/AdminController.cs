using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StationeryStore.Web.Data;
using StationeryStore.Web.Models;
using StationeryStore.Web.Models.Entities;
using StationeryStore.Web.Models.ViewModels;
using StationeryStore.Web.Services;

namespace StationeryStore.Web.Controllers;

public class AdminController : Controller
{
    private readonly StationeryDbContext _db;
    private readonly ISecurityService _security;
    private readonly IDeliveryService _deliveryService;

    public AdminController(StationeryDbContext db, ISecurityService security, IDeliveryService deliveryService)
    {
        _db = db;
        _security = security;
        _deliveryService = deliveryService;
    }

    /// <summary>
    /// SCR-18 / UC-21, UC-22 / FR-017, FR-037, FR-043: Dashboard thống kê & báo cáo doanh thu, đơn hàng, tồn kho.
    /// </summary>
    [HttpGet]
    [RequirePermission(PermissionCodes.ReportView)]
    public async Task<IActionResult> Dashboard(DateTime? fromDate, DateTime? toDate)
    {
        var start = (fromDate ?? DateTime.Today.AddDays(-30)).Date;
        var end = (toDate ?? DateTime.Today).Date;
        var endExclusive = end.AddDays(1);

        var orders = await _db.DonHangs
            .AsNoTracking()
            .Where(d => d.NgayDat >= start && d.NgayDat < endExclusive)
            .ToListAsync();

        // FR-037: Tổng hợp từ dữ liệu giao dịch thanh toán & đơn hàng thực tế đã ghi nhận
        var paidOrderIds = await _db.GiaoDichThanhToans
            .AsNoTracking()
            .Where(g => g.TrangThai == PaymentStatuses.ThanhCong && g.ThoiGianGd >= start && g.ThoiGianGd < endExclusive)
            .Select(g => g.MaDonHang)
            .Distinct()
            .ToListAsync();

        var paidOrders = await _db.DonHangs
            .AsNoTracking()
            .Where(d => paidOrderIds.Contains(d.MaDonHang) || (d.TrangThaiTt == PaymentStatuses.DaThanhToan && d.NgayDat >= start && d.NgayDat < endExclusive))
            .ToListAsync();

        var totalRevenue = paidOrders.Sum(o => o.TongThanhToan);

        var series = paidOrders
            .GroupBy(o => o.NgayDat.Date)
            .OrderBy(g => g.Key)
            .Select(g => new DailyRevenuePoint
            {
                Label = g.Key.ToString("dd/MM"),
                Revenue = g.Sum(x => x.TongThanhToan),
                OrderCount = g.Count()
            }).ToList();

        var statusBreakdown = orders
            .GroupBy(o => o.TrangThaiDon)
            .Select(g => new StatusCountPoint
            {
                Status = OrderStatuses.ToDisplayName(g.Key),
                Count = g.Count()
            }).ToList();

        var topProducts = await _db.ChiTietDonHangs
            .AsNoTracking()
            .Include(c => c.SanPham)
            .Include(c => c.DonHang)
            .Where(c => c.DonHang.NgayDat >= start && c.DonHang.NgayDat < endExclusive &&
                        c.DonHang.TrangThaiDon != OrderStatuses.DaHuy &&
                        c.DonHang.TrangThaiDon != OrderStatuses.TuChoi)
            .GroupBy(c => c.SanPham.TenSanPham)
            .Select(g => new TopProductPoint
            {
                ProductName = g.Key,
                TotalQty = g.Sum(x => x.SoLuong),
                TotalRevenue = g.Sum(x => x.ThanhTien)
            })
            .OrderByDescending(x => x.TotalQty)
            .Take(5)
            .ToListAsync();

        var lowStocks = await _db.TonKhos
            .AsNoTracking()
            .Include(t => t.SanPham)
            .Include(t => t.KhoHang)
            .Where(t => (t.SoLuongTon - t.SoLuongTamGiu) <= 15)
            .OrderBy(t => t.SoLuongTon - t.SoLuongTamGiu)
            .ToListAsync();

        var pendingCod = await _db.VanDons
            .AsNoTracking()
            .Include(v => v.DonHang)
            .Include(v => v.NhanVienGiao).ThenInclude(nv => nv.NguoiDung)
            .Where(v => v.TrangThaiNopCod == CodRemitStatuses.ChuaNop && v.TrangThaiGiao == DeliveryStatuses.GiaoThanhCong)
            .ToListAsync();

        return View(new AdminDashboardViewModel
        {
            FromDate = start,
            ToDate = end,
            TotalRevenue = totalRevenue,
            TotalOrders = orders.Count,
            CompletedOrders = orders.Count(o => o.TrangThaiDon == OrderStatuses.DaGiao),
            PendingOrders = orders.Count(o => o.TrangThaiDon == OrderStatuses.ChoXuLy),
            LowStockCount = lowStocks.Count,
            PendingCodAmount = pendingCod.Sum(v => v.TienThuHoCod),
            RevenueSeries = series,
            StatusBreakdown = statusBreakdown,
            TopProducts = topProducts,
            LowStockItems = lowStocks,
            PendingCodWaybills = pendingCod
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequirePermission(PermissionCodes.ReportView)]
    public async Task<IActionResult> ConfirmCodRemit(long vanDonId)
    {
        var res = await _deliveryService.MarkCodRemittedAsync(vanDonId, User.GetUserId());
        TempData[res.Success ? "Success" : "Error"] = res.Message;
        return RedirectToAction(nameof(Dashboard));
    }

    /// <summary>
    /// SCR-16 / UC-17 / FR-026, FR-036: Quản lý Sản phẩm, Danh mục, NSX, NCC.
    /// </summary>
    [HttpGet]
    [RequirePermission(PermissionCodes.CatalogManage)]
    public async Task<IActionResult> Products(string? search)
    {
        var q = _db.SanPhams
            .AsNoTracking()
            .Include(s => s.DanhMuc)
            .Include(s => s.NhaSanXuat)
            .Include(s => s.NhaCungCap)
            .Include(s => s.TonKhos)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var kw = search.Trim();
            q = q.Where(s => s.TenSanPham.Contains(kw) || s.MaCodeSp.Contains(kw));
        }

        ViewBag.Search = search;
        ViewBag.Categories = await _db.DanhMucs.AsNoTracking().OrderBy(d => d.TenDanhMuc).ToListAsync();
        ViewBag.Manufacturers = await _db.NhaSanXuats.AsNoTracking().OrderBy(n => n.TenNsx).ToListAsync();
        ViewBag.Suppliers = await _db.NhaCungCaps.AsNoTracking().OrderBy(n => n.TenNcc).ToListAsync();
        ViewBag.Warehouses = await _db.KhoHangs.AsNoTracking().OrderBy(k => k.MaKho).ToListAsync();

        return View(await q.OrderBy(s => s.MaCodeSp).ToListAsync());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequirePermission(PermissionCodes.CatalogManage)]
    public async Task<IActionResult> SaveProduct(
        long? maSanPham, string maCodeSp, string tenSanPham, int maDanhMuc, int maNsx, int maNcc,
        string donViTinh, decimal giaBan, string? hinhAnhUrl, string? moTa)
    {
        if (string.IsNullOrWhiteSpace(maCodeSp) || string.IsNullOrWhiteSpace(tenSanPham) || giaBan <= 0)
        {
            TempData["Error"] = "Mã SKU, tên sản phẩm phải đầy đủ và giá bán phải > 0.";
            return RedirectToAction(nameof(Products));
        }

        var code = maCodeSp.Trim().ToUpperInvariant();
        var duplicate = await _db.SanPhams.AnyAsync(s => s.MaCodeSp == code && (!maSanPham.HasValue || s.MaSanPham != maSanPham.Value));
        if (duplicate)
        {
            TempData["Error"] = $"Mã sản phẩm {code} đã tồn tại (FR-036).";
            return RedirectToAction(nameof(Products));
        }

        var now = DateTime.Now;
        if (maSanPham.HasValue && maSanPham.Value > 0)
        {
            var sp = await _db.SanPhams.FirstOrDefaultAsync(s => s.MaSanPham == maSanPham.Value);
            if (sp == null) return NotFound();

            sp.MaCodeSp = code;
            sp.TenSanPham = tenSanPham.Trim();
            sp.MaDanhMuc = maDanhMuc;
            sp.MaNsx = maNsx;
            sp.MaNcc = maNcc;
            sp.DonViTinh = donViTinh.Trim();
            sp.GiaBan = giaBan;
            sp.HinhAnhUrl = string.IsNullOrWhiteSpace(hinhAnhUrl) ? sp.HinhAnhUrl : hinhAnhUrl.Trim();
            sp.MoTa = moTa?.Trim();
            sp.NgayCapNhat = now;
            await _db.SaveChangesAsync();
            TempData["Success"] = $"Đã cập nhật sản phẩm {code}.";
        }
        else
        {
            var sp = new SanPham
            {
                MaCodeSp = code,
                TenSanPham = tenSanPham.Trim(),
                MaDanhMuc = maDanhMuc,
                MaNsx = maNsx,
                MaNcc = maNcc,
                DonViTinh = string.IsNullOrWhiteSpace(donViTinh) ? "Cái" : donViTinh.Trim(),
                GiaBan = giaBan,
                HinhAnhUrl = string.IsNullOrWhiteSpace(hinhAnhUrl) ? "/images/products/pen-blue.svg" : hinhAnhUrl.Trim(),
                MoTa = moTa?.Trim(),
                TrangThai = "DANG_KINH_DOANH",
                NgayTao = now,
                NgayCapNhat = now
            };
            _db.SanPhams.Add(sp);
            await _db.SaveChangesAsync();

            // Initialize 0 stock rows across active warehouses
            var warehouses = await _db.KhoHangs.Where(k => k.TrangThai == "HOAT_DONG").ToListAsync();
            foreach (var k in warehouses)
            {
                _db.TonKhos.Add(new TonKho
                {
                    MaSanPham = sp.MaSanPham,
                    MaKho = k.MaKho,
                    SoLuongTon = 0,
                    SoLuongTamGiu = 0,
                    NgayCapNhat = now
                });
            }
            await _db.SaveChangesAsync();
            TempData["Success"] = $"Đã thêm mới sản phẩm {code}.";
        }

        return RedirectToAction(nameof(Products));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequirePermission(PermissionCodes.CatalogManage)]
    public async Task<IActionResult> ToggleProductStatus(long id)
    {
        var sp = await _db.SanPhams.FirstOrDefaultAsync(s => s.MaSanPham == id);
        if (sp == null) return NotFound();

        sp.TrangThai = sp.TrangThai == "DANG_KINH_DOANH" ? "NGUNG_KINH_DOANH" : "DANG_KINH_DOANH";
        sp.NgayCapNhat = DateTime.Now;
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Đã chuyển trạng thái sản phẩm {sp.MaCodeSp} sang {sp.TrangThai}.";
        return RedirectToAction(nameof(Products));
    }

    [HttpGet]
    [RequirePermission(PermissionCodes.CatalogManage)]
    public async Task<IActionResult> Categories()
    {
        var list = await _db.DanhMucs
            .AsNoTracking()
            .Include(d => d.SanPhams)
            .OrderBy(d => d.MaCodeDm)
            .ToListAsync();
        return View(list);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequirePermission(PermissionCodes.CatalogManage)]
    public async Task<IActionResult> SaveCategory(int? maDanhMuc, string maCodeDm, string tenDanhMuc, string? moTa)
    {
        if (string.IsNullOrWhiteSpace(maCodeDm) || string.IsNullOrWhiteSpace(tenDanhMuc))
        {
            TempData["Error"] = "Mã và tên danh mục không được để trống.";
            return RedirectToAction(nameof(Categories));
        }

        var code = maCodeDm.Trim().ToUpperInvariant();
        if (await _db.DanhMucs.AnyAsync(d => d.MaCodeDm == code && (!maDanhMuc.HasValue || d.MaDanhMuc != maDanhMuc.Value)))
        {
            TempData["Error"] = $"Mã danh mục {code} đã tồn tại (FR-036).";
            return RedirectToAction(nameof(Categories));
        }

        if (maDanhMuc.HasValue && maDanhMuc.Value > 0)
        {
            var dm = await _db.DanhMucs.FirstOrDefaultAsync(d => d.MaDanhMuc == maDanhMuc.Value);
            if (dm == null) return NotFound();
            dm.MaCodeDm = code;
            dm.TenDanhMuc = tenDanhMuc.Trim();
            dm.MoTa = moTa?.Trim();
            await _db.SaveChangesAsync();
            TempData["Success"] = $"Đã cập nhật danh mục {code}.";
        }
        else
        {
            _db.DanhMucs.Add(new DanhMuc
            {
                MaCodeDm = code,
                TenDanhMuc = tenDanhMuc.Trim(),
                MoTa = moTa?.Trim(),
                TrangThai = "DANG_SU_DUNG"
            });
            await _db.SaveChangesAsync();
            TempData["Success"] = $"Đã thêm danh mục {code}.";
        }

        return RedirectToAction(nameof(Categories));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequirePermission(PermissionCodes.CatalogManage)]
    public async Task<IActionResult> ToggleCategoryStatus(int id)
    {
        var dm = await _db.DanhMucs.FirstOrDefaultAsync(d => d.MaDanhMuc == id);
        if (dm == null) return NotFound();

        dm.TrangThai = dm.TrangThai == "DANG_SU_DUNG" ? "NGUNG_SU_DUNG" : "DANG_SU_DUNG";
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Đã cập nhật trạng thái danh mục {dm.MaCodeDm}.";
        return RedirectToAction(nameof(Categories));
    }

    /// <summary>
    /// SCR-17 / UC-18: Quản lý tài khoản người dùng & nhân viên (FR-018).
    /// </summary>
    [HttpGet]
    [RequirePermission(PermissionCodes.UserManage)]
    public async Task<IActionResult> Users(string? search, string? role)
    {
        var q = _db.NguoiDungs
            .AsNoTracking()
            .Include(u => u.VaiTro)
            .Include(u => u.NhanVien)
            .Include(u => u.KhachHang)
            .Where(u => u.TrangThai != UserStatuses.DaXoa);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var kw = search.Trim();
            q = q.Where(u => u.HoTen.Contains(kw) || (u.Email != null && u.Email.Contains(kw)) || (u.SoDienThoai != null && u.SoDienThoai.Contains(kw)));
        }
        if (!string.IsNullOrWhiteSpace(role))
            q = q.Where(u => u.VaiTro.TenVaiTro == role);

        ViewBag.Search = search;
        ViewBag.Role = role;
        ViewBag.Roles = await _db.VaiTros.AsNoTracking().ToListAsync();
        return View(await q.OrderBy(u => u.MaVaiTro).ThenBy(u => u.HoTen).ToListAsync());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequirePermission(PermissionCodes.UserManage)]
    public async Task<IActionResult> CreateStaff(string hoTen, string email, string soDienThoai, string password, int maVaiTro, string maCodeNv, string chucVu)
    {
        if (string.IsNullOrWhiteSpace(hoTen) || string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            TempData["Error"] = "Vui lòng nhập đầy đủ họ tên, email và mật khẩu.";
            return RedirectToAction(nameof(Users));
        }

        var normalizedEmail = email.Trim().ToLowerInvariant();
        if (await _db.NguoiDungs.AnyAsync(u => u.Email == normalizedEmail))
        {
            TempData["Error"] = "Email đã tồn tại.";
            return RedirectToAction(nameof(Users));
        }

        var now = DateTime.Now;
        var user = new NguoiDung
        {
            MaVaiTro = maVaiTro,
            HoTen = hoTen.Trim(),
            Email = normalizedEmail,
            SoDienThoai = string.IsNullOrWhiteSpace(soDienThoai) ? null : soDienThoai.Trim(),
            TrangThai = UserStatuses.HoatDong,
            NgayTao = now,
            NgayCapNhat = now
        };
        user.MatKhauBam = _security.HashPassword(user, password);
        _db.NguoiDungs.Add(user);
        await _db.SaveChangesAsync();

        var role = await _db.VaiTros.FirstAsync(r => r.MaVaiTro == maVaiTro);
        if (role.TenVaiTro == RoleNames.KhachHang)
        {
            _db.KhachHangs.Add(new KhachHang { MaKhachHang = user.MaNguoiDung, TongChiTieu = 0m });
            _db.GioHangs.Add(new GioHang { MaKhachHang = user.MaNguoiDung, NgayCapNhat = now });
        }
        else
        {
            _db.NhanViens.Add(new NhanVien
            {
                MaNhanVien = user.MaNguoiDung,
                MaCodeNv = string.IsNullOrWhiteSpace(maCodeNv) ? $"NV-{user.MaNguoiDung:D4}" : maCodeNv.Trim().ToUpperInvariant(),
                ChucVu = string.IsNullOrWhiteSpace(chucVu) ? (role.MoTa ?? role.TenVaiTro) : chucVu.Trim(),
                NgayVaoLam = now.Date
            });
        }
        await _db.SaveChangesAsync();

        TempData["Success"] = $"Đã tạo tài khoản {normalizedEmail}.";
        return RedirectToAction(nameof(Users));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequirePermission(PermissionCodes.UserManage)]
    public async Task<IActionResult> ToggleUserStatus(long id, string targetStatus)
    {
        if (id == User.GetUserId())
        {
            TempData["Error"] = "Không thể tự khóa hoặc xóa tài khoản đang đăng nhập.";
            return RedirectToAction(nameof(Users));
        }

        var user = await _db.NguoiDungs.FirstOrDefaultAsync(u => u.MaNguoiDung == id);
        if (user == null) return NotFound();

        if (targetStatus is UserStatuses.HoatDong or UserStatuses.Khoa or UserStatuses.DaXoa)
        {
            user.TrangThai = targetStatus;
            user.NgayCapNhat = DateTime.Now;
            await _db.SaveChangesAsync();
            TempData["Success"] = $"Đã cập nhật trạng thái tài khoản {user.HoTen} -> {targetStatus}.";
        }
        return RedirectToAction(nameof(Users));
    }

    /// <summary>
    /// SCR-17 / UC-19 / FR-016: Ma trận phân quyền RBAC.
    /// </summary>
    [HttpGet]
    [RequirePermission(PermissionCodes.RbacManage)]
    public async Task<IActionResult> Rbac()
    {
        var roles = await _db.VaiTros.AsNoTracking().OrderBy(r => r.MaVaiTro).ToListAsync();
        var perms = await _db.Quyens.AsNoTracking().OrderBy(q => q.MaQuyen).ToListAsync();
        var pairs = await _db.VaiTroQuyens.AsNoTracking().ToListAsync();

        return View(new RbacMatrixViewModel
        {
            Roles = roles,
            Permissions = perms,
            AssignedPairs = pairs.Select(p => (p.MaVaiTro, p.MaQuyen)).ToHashSet()
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequirePermission(PermissionCodes.RbacManage)]
    public async Task<IActionResult> SaveRbac(List<string> granted)
    {
        // Format: "roleId:permId"
        var managerRoleId = await _db.VaiTros.Where(r => r.TenVaiTro == RoleNames.QuanLy).Select(r => r.MaVaiTro).FirstAsync();
        var rbacPermId = await _db.Quyens.Where(q => q.MaCodeQuyen == PermissionCodes.RbacManage).Select(q => q.MaQuyen).FirstAsync();

        var existing = await _db.VaiTroQuyens.ToListAsync();
        _db.VaiTroQuyens.RemoveRange(existing);

        var set = new HashSet<(int RoleId, int PermId)>();
        foreach (var entry in granted)
        {
            var parts = entry.Split(':');
            if (parts.Length == 2 && int.TryParse(parts[0], out var rId) && int.TryParse(parts[1], out var pId))
            {
                set.Add((rId, pId));
            }
        }

        // Guardrail: Ensure Manager always retains RBAC_MANAGE
        set.Add((managerRoleId, rbacPermId));

        foreach (var (rId, pId) in set)
        {
            _db.VaiTroQuyens.Add(new VaiTroQuyen { MaVaiTro = rId, MaQuyen = pId });
        }

        await _db.SaveChangesAsync();
        TempData["Success"] = "Đã cập nhật ma trận phân quyền RBAC thành công (NFR-010).";
        return RedirectToAction(nameof(Rbac));
    }

    /// <summary>
    /// SCR-17 / UC-20 / FR-003: Tra cứu thông tin khách hàng & lịch sử chi tiêu.
    /// </summary>
    [HttpGet]
    [RequirePermission(PermissionCodes.CustomerManage)]
    public async Task<IActionResult> Customers(string? search)
    {
        var q = _db.KhachHangs
            .AsNoTracking()
            .Include(k => k.NguoiDung)
            .Include(k => k.DonHangs)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var kw = search.Trim();
            q = q.Where(k =>
                k.NguoiDung.HoTen.Contains(kw) ||
                (k.NguoiDung.Email != null && k.NguoiDung.Email.Contains(kw)) ||
                (k.NguoiDung.SoDienThoai != null && k.NguoiDung.SoDienThoai.Contains(kw)));
        }

        ViewBag.Search = search;
        return View(await q.OrderByDescending(k => k.TongChiTieu).ToListAsync());
    }

    [HttpGet]
    [RequirePermission(PermissionCodes.CustomerManage)]
    public async Task<IActionResult> CustomerDetail(long id)
    {
        var customer = await _db.KhachHangs
            .AsNoTracking()
            .Include(k => k.NguoiDung)
            .Include(k => k.DonHangs.OrderByDescending(d => d.NgayDat))
                .ThenInclude(d => d.HoaDon)
            .FirstOrDefaultAsync(k => k.MaKhachHang == id);

        if (customer == null) return NotFound();
        return View(customer);
    }

    /// <summary>
    /// SCR-18 / UC-21 / FR-043: Giám sát nhật ký thay đổi toàn hệ thống.
    /// </summary>
    [HttpGet]
    [RequirePermission(PermissionCodes.AuditView)]
    public async Task<IActionResult> AuditLogs(string? target)
    {
        var q = _db.LichSuThayDois
            .AsNoTracking()
            .Include(l => l.NguoiThucHien)
                .ThenInclude(u => u.VaiTro)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(target))
            q = q.Where(l => l.DoiTuong == target);

        ViewBag.Target = target;
        return View(await q.OrderByDescending(l => l.ThoiGian).Take(100).ToListAsync());
    }
}

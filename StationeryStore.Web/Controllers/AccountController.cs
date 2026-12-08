using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StationeryStore.Web.Data;
using StationeryStore.Web.Models;
using StationeryStore.Web.Models.Entities;
using StationeryStore.Web.Models.ViewModels;
using StationeryStore.Web.Services;

namespace StationeryStore.Web.Controllers;

public class AccountController : Controller
{
    private readonly StationeryDbContext _db;
    private readonly ISecurityService _security;

    public AccountController(StationeryDbContext db, ISecurityService security)
    {
        _db = db;
        _security = security;
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectByRole(User.GetRoleName());

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel vm)
    {
        if (string.IsNullOrWhiteSpace(vm.Identifier) || string.IsNullOrWhiteSpace(vm.Password))
        {
            ModelState.AddModelError("", "Vui lòng nhập Email / Số điện thoại và mật khẩu.");
            return View(vm);
        }

        var id = vm.Identifier.Trim();
        var user = await _db.NguoiDungs
            .Include(u => u.VaiTro)
            .FirstOrDefaultAsync(u => u.Email == id || u.SoDienThoai == id);

        if (user == null || !_security.VerifyPassword(user, vm.Password))
        {
            ModelState.AddModelError("", "Thông tin đăng nhập không chính xác.");
            return View(vm);
        }

        if (user.TrangThai != UserStatuses.HoatDong)
        {
            ModelState.AddModelError("", "Tài khoản đang bị khóa hoặc đã bị vô hiệu hóa.");
            return View(vm);
        }

        await _security.SignInUserAsync(HttpContext, user);
        if (!string.IsNullOrEmpty(vm.ReturnUrl) && Url.IsLocalUrl(vm.ReturnUrl))
            return Redirect(vm.ReturnUrl);

        return RedirectByRole(user.VaiTro.TenVaiTro);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DemoLogin(string email)
    {
        var user = await _db.NguoiDungs
            .Include(u => u.VaiTro)
            .FirstOrDefaultAsync(u => u.Email == email && u.TrangThai == UserStatuses.HoatDong);

        if (user == null)
        {
            TempData["Error"] = "Không tìm thấy tài khoản demo.";
            return RedirectToAction(nameof(Login));
        }

        await _security.SignInUserAsync(HttpContext, user);
        return RedirectByRole(user.VaiTro.TenVaiTro);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> OAuthLogin(string provider, string oauthEmail, string oauthName)
    {
        if (provider is not (AuthProviders.Google or AuthProviders.Facebook))
        {
            TempData["Error"] = "Nhà cung cấp xác thực không được hỗ trợ.";
            return RedirectToAction(nameof(Login));
        }

        if (string.IsNullOrWhiteSpace(oauthEmail))
        {
            TempData["Error"] = "Vui lòng nhập email tài khoản liên kết.";
            return RedirectToAction(nameof(Login));
        }

        var normalizedEmail = oauthEmail.Trim().ToLowerInvariant();
        var link = await _db.LienKetDangNhaps
            .Include(l => l.NguoiDung)
                .ThenInclude(u => u.VaiTro)
            .FirstOrDefaultAsync(l => l.NhaCungCapAuth == provider && l.ProviderUserId == normalizedEmail);

        NguoiDung? user = link?.NguoiDung;
        if (user == null)
        {
            user = await _db.NguoiDungs
                .Include(u => u.VaiTro)
                .FirstOrDefaultAsync(u => u.Email == normalizedEmail);

            if (user == null)
            {
                var roleKh = await _db.VaiTros.FirstAsync(r => r.TenVaiTro == RoleNames.KhachHang);
                var now = DateTime.Now;
                user = new NguoiDung
                {
                    MaVaiTro = roleKh.MaVaiTro,
                    VaiTro = roleKh,
                    HoTen = string.IsNullOrWhiteSpace(oauthName) ? $"Khách {provider}" : oauthName.Trim(),
                    Email = normalizedEmail,
                    TrangThai = UserStatuses.HoatDong,
                    NgayTao = now,
                    NgayCapNhat = now
                };
                _db.NguoiDungs.Add(user);
                await _db.SaveChangesAsync();

                _db.KhachHangs.Add(new KhachHang { MaKhachHang = user.MaNguoiDung, TongChiTieu = 0m });
                _db.GioHangs.Add(new GioHang { MaKhachHang = user.MaNguoiDung, NgayCapNhat = now });
            }

            _db.LienKetDangNhaps.Add(new LienKetDangNhap
            {
                MaNguoiDung = user.MaNguoiDung,
                NhaCungCapAuth = provider,
                ProviderUserId = normalizedEmail,
                DaXacThuc = true,
                NgayLienKet = DateTime.Now
            });
            await _db.SaveChangesAsync();
        }

        if (user.TrangThai != UserStatuses.HoatDong)
        {
            TempData["Error"] = "Tài khoản đang bị khóa.";
            return RedirectToAction(nameof(Login));
        }

        await _security.SignInUserAsync(HttpContext, user);
        TempData["Success"] = $"Đăng nhập qua {provider} (mô phỏng) thành công!";
        return RedirectByRole(user.VaiTro.TenVaiTro);
    }

    [HttpGet]
    public IActionResult Register() => View(new RegisterViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel vm)
    {
        if (string.IsNullOrWhiteSpace(vm.HoTen))
            ModelState.AddModelError(nameof(vm.HoTen), "Vui lòng nhập họ và tên.");

        if (string.IsNullOrWhiteSpace(vm.Email) && string.IsNullOrWhiteSpace(vm.SoDienThoai))
            ModelState.AddModelError("", "Vui lòng cung cấp ít nhất Email hoặc Số điện thoại.");

        if (string.IsNullOrWhiteSpace(vm.Password) || vm.Password.Length < 6)
            ModelState.AddModelError(nameof(vm.Password), "Mật khẩu phải từ 6 ký tự trở lên.");

        if (vm.Password != vm.ConfirmPassword)
            ModelState.AddModelError(nameof(vm.ConfirmPassword), "Mật khẩu xác nhận không khớp.");

        var email = string.IsNullOrWhiteSpace(vm.Email) ? null : vm.Email.Trim().ToLowerInvariant();
        var phone = string.IsNullOrWhiteSpace(vm.SoDienThoai) ? null : vm.SoDienThoai.Trim();

        if (email != null && await _db.NguoiDungs.AnyAsync(u => u.Email == email))
            ModelState.AddModelError(nameof(vm.Email), "Email này đã tồn tại trong hệ thống.");

        if (phone != null && await _db.NguoiDungs.AnyAsync(u => u.SoDienThoai == phone))
            ModelState.AddModelError(nameof(vm.SoDienThoai), "Số điện thoại này đã tồn tại trong hệ thống.");

        if (!ModelState.IsValid)
            return View(vm);

        var roleKh = await _db.VaiTros.FirstAsync(r => r.TenVaiTro == RoleNames.KhachHang);
        var now = DateTime.Now;
        var user = new NguoiDung
        {
            MaVaiTro = roleKh.MaVaiTro,
            VaiTro = roleKh,
            HoTen = vm.HoTen.Trim(),
            Email = email,
            SoDienThoai = phone,
            TrangThai = UserStatuses.HoatDong,
            NgayTao = now,
            NgayCapNhat = now
        };
        user.MatKhauBam = _security.HashPassword(user, vm.Password);

        _db.NguoiDungs.Add(user);
        await _db.SaveChangesAsync();

        _db.KhachHangs.Add(new KhachHang
        {
            MaKhachHang = user.MaNguoiDung,
            DiaChiMacDinh = vm.DiaChiMacDinh?.Trim(),
            TongChiTieu = 0m
        });
        _db.GioHangs.Add(new GioHang { MaKhachHang = user.MaNguoiDung, NgayCapNhat = now });

        if (email != null)
        {
            _db.LienKetDangNhaps.Add(new LienKetDangNhap
            {
                MaNguoiDung = user.MaNguoiDung,
                NhaCungCapAuth = AuthProviders.Email,
                ProviderUserId = email,
                DaXacThuc = true,
                NgayLienKet = now
            });
        }
        if (phone != null)
        {
            _db.LienKetDangNhaps.Add(new LienKetDangNhap
            {
                MaNguoiDung = user.MaNguoiDung,
                NhaCungCapAuth = AuthProviders.Phone,
                ProviderUserId = phone,
                DaXacThuc = true,
                NgayLienKet = now
            });
        }

        await _db.SaveChangesAsync();
        await _security.SignInUserAsync(HttpContext, user);
        TempData["Success"] = "Đăng ký tài khoản thành công!";
        return RedirectToAction("Index", "Home");
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Profile()
    {
        var userId = User.GetUserId();
        var user = await _db.NguoiDungs
            .Include(u => u.VaiTro)
            .Include(u => u.KhachHang)
            .Include(u => u.NhanVien)
            .Include(u => u.LienKetDangNhaps)
            .FirstOrDefaultAsync(u => u.MaNguoiDung == userId);

        if (user == null) return RedirectToAction(nameof(Login));
        return View(user);
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> LinkProvider(string provider, string providerUserId)
    {
        var userId = User.GetUserId();
        if (string.IsNullOrWhiteSpace(providerUserId))
        {
            TempData["Error"] = "Vui lòng nhập định danh liên kết (Email / SĐT).";
            return RedirectToAction(nameof(Profile));
        }

        var normalizedId = providerUserId.Trim().ToLowerInvariant();
        if (await _db.LienKetDangNhaps.AnyAsync(l => l.NhaCungCapAuth == provider && l.ProviderUserId == normalizedId))
        {
            TempData["Error"] = "Phương thức đăng nhập này đã được liên kết với một tài khoản khác.";
            return RedirectToAction(nameof(Profile));
        }

        _db.LienKetDangNhaps.Add(new LienKetDangNhap
        {
            MaNguoiDung = userId,
            NhaCungCapAuth = provider,
            ProviderUserId = normalizedId,
            DaXacThuc = true,
            NgayLienKet = DateTime.Now
        });
        await _db.SaveChangesAsync();

        TempData["Success"] = $"Đã liên kết phương thức {provider} thành công (FR-007).";
        return RedirectToAction(nameof(Profile));
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Notifications()
    {
        var userId = User.GetUserId();
        var list = await _db.ThongBaos
            .Where(t => t.MaNguoiDung == userId)
            .OrderByDescending(t => t.NgayTao)
            .ToListAsync();

        foreach (var item in list.Where(t => !t.DaDoc))
        {
            item.DaDoc = true;
        }
        await _db.SaveChangesAsync();

        return View(list);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    public IActionResult AccessDenied() => View();

    private IActionResult RedirectByRole(string role) => role switch
    {
        RoleNames.QuanLy => RedirectToAction("Dashboard", "Admin"),
        RoleNames.NvBanHang => RedirectToAction("Index", "Sales"),
        RoleNames.NvKho => RedirectToAction("Index", "Warehouse"),
        RoleNames.NvGiaoHang => RedirectToAction("Index", "Delivery"),
        _ => RedirectToAction("Index", "Home")
    };
}

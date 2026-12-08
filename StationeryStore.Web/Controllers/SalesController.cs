using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StationeryStore.Web.Data;
using StationeryStore.Web.Models;
using StationeryStore.Web.Models.ViewModels;
using StationeryStore.Web.Services;

namespace StationeryStore.Web.Controllers;

[RequirePermission(PermissionCodes.OrderView)]
public class SalesController : Controller
{
    private readonly StationeryDbContext _db;
    private readonly IOrderService _orderService;

    public SalesController(StationeryDbContext db, IOrderService orderService)
    {
        _db = db;
        _orderService = orderService;
    }

    /// <summary>
    /// SCR-08 / UC-08: Danh sách, tìm kiếm & xử lý hàng loạt đơn hàng.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Index(string? search, string? status, DateTime? fromDate, DateTime? toDate)
    {
        var query = _db.DonHangs
            .AsNoTracking()
            .Include(d => d.KhachHang)
                .ThenInclude(k => k.NguoiDung)
            .Include(d => d.VanDon)
                .ThenInclude(v => v!.NhanVienGiao)
                    .ThenInclude(nv => nv.NguoiDung)
            .Include(d => d.PhieuXuatKhos)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var kw = search.Trim();
            query = query.Where(d =>
                d.MaCodeDon.Contains(kw) ||
                d.TenNguoiNhan.Contains(kw) ||
                d.KhachHang.NguoiDung.HoTen.Contains(kw));
        }

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(d => d.TrangThaiDon == status);

        if (fromDate.HasValue)
            query = query.Where(d => d.NgayDat >= fromDate.Value.Date);

        if (toDate.HasValue)
            query = query.Where(d => d.NgayDat < toDate.Value.Date.AddDays(1));

        var orders = await query.OrderByDescending(d => d.NgayDat).ToListAsync();
        var shippers = await _db.NhanViens
            .AsNoTracking()
            .Include(n => n.NguoiDung)
                .ThenInclude(u => u.VaiTro)
            .Where(n => n.NguoiDung.VaiTro.TenVaiTro == RoleNames.NvGiaoHang && n.NguoiDung.TrangThai == UserStatuses.HoatDong)
            .ToListAsync();

        return View(new SalesOrderListViewModel
        {
            Search = search,
            Status = status,
            FromDate = fromDate,
            ToDate = toDate,
            Orders = orders,
            DeliveryStaffs = shippers
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequirePermission(PermissionCodes.OrderApprove)]
    public async Task<IActionResult> BulkAction(List<long> selectedIds, string bulkAction, string? rejectReason)
    {
        var res = await _orderService.BulkProcessOrdersAsync(selectedIds, bulkAction, User.GetUserId(), rejectReason);
        TempData[res.Success ? "Success" : "Error"] = res.Message;
        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// SCR-09 / SCR-10: Chi tiết đơn hàng, lịch sử thay đổi & phân công giao hàng.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Detail(long id)
    {
        var order = await _db.DonHangs
            .AsNoTracking()
            .Include(d => d.KhachHang)
                .ThenInclude(k => k.NguoiDung)
            .Include(d => d.NhanVienBanHang)
                .ThenInclude(nv => nv!.NguoiDung)
            .Include(d => d.ChiTiets)
                .ThenInclude(c => c.SanPham)
            .Include(d => d.ChiTiets)
                .ThenInclude(c => c.KhoHang)
            .Include(d => d.PhieuXuatKhos)
                .ThenInclude(p => p.KhoHang)
            .Include(d => d.GiaoDichThanhToans)
            .Include(d => d.HoaDon)
            .Include(d => d.VanDon)
                .ThenInclude(v => v!.NhanVienGiao)
                    .ThenInclude(nv => nv.NguoiDung)
            .FirstOrDefaultAsync(d => d.MaDonHang == id);

        if (order == null) return NotFound();

        ViewBag.History = await _db.LichSuThayDois
            .AsNoTracking()
            .Include(l => l.NguoiThucHien)
            .Where(l => l.DoiTuong == AuditTargets.DonHang && l.MaDoiTuong == id)
            .OrderByDescending(l => l.ThoiGian)
            .ToListAsync();

        ViewBag.Shippers = await _db.NhanViens
            .AsNoTracking()
            .Include(n => n.NguoiDung)
                .ThenInclude(u => u.VaiTro)
            .Where(n => n.NguoiDung.VaiTro.TenVaiTro == RoleNames.NvGiaoHang && n.NguoiDung.TrangThai == UserStatuses.HoatDong)
            .ToListAsync();

        return View(order);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequirePermission(PermissionCodes.OrderApprove)]
    public async Task<IActionResult> MoveToPacking(long id)
    {
        var res = await _orderService.MoveToPackingAsync(id, User.GetUserId());
        TempData[res.Success ? "Success" : "Error"] = res.Message;
        return RedirectToAction(nameof(Detail), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequirePermission(PermissionCodes.OrderAssignDelivery)]
    public async Task<IActionResult> AssignDelivery(long orderId, long deliveryStaffId)
    {
        var res = await _orderService.AssignDeliveryAsync(orderId, deliveryStaffId, User.GetUserId());
        TempData[res.Success ? "Success" : "Error"] = res.Message;
        return RedirectToAction(nameof(Detail), new { id = orderId });
    }

    /// <summary>
    /// UC-09 / FR-014: In phiếu xác nhận đơn hàng & phiếu đóng gói.
    /// </summary>
    [HttpGet]
    [RequirePermission(PermissionCodes.OrderPrint)]
    public async Task<IActionResult> PrintSlip(long id, string type = "confirm")
    {
        var order = await _db.DonHangs
            .AsNoTracking()
            .Include(d => d.KhachHang)
                .ThenInclude(k => k.NguoiDung)
            .Include(d => d.ChiTiets)
                .ThenInclude(c => c.SanPham)
            .Include(d => d.ChiTiets)
                .ThenInclude(c => c.KhoHang)
            .Include(d => d.VanDon)
            .FirstOrDefaultAsync(d => d.MaDonHang == id);

        if (order == null) return NotFound();
        ViewBag.SlipType = type == "packing" ? "PHIẾU ĐÓNG GÓI HÀNG HÓA" : "PHIẾU XÁC NHẬN ĐƠN HÀNG";
        return View(order);
    }
}

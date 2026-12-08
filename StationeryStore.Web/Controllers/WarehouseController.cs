using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StationeryStore.Web.Data;
using StationeryStore.Web.Models;
using StationeryStore.Web.Models.ViewModels;
using StationeryStore.Web.Services;

namespace StationeryStore.Web.Controllers;

[RequirePermission(PermissionCodes.StockView)]
public class WarehouseController : Controller
{
    private readonly StationeryDbContext _db;
    private readonly IInventoryService _inventory;

    public WarehouseController(StationeryDbContext db, IInventoryService inventory)
    {
        _db = db;
        _inventory = inventory;
    }

    /// <summary>
    /// SCR-11 / UC-11: Danh sách tồn kho & nhật ký biến động kho.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Index(int? khoId, string? search)
    {
        var query = _db.TonKhos
            .AsNoTracking()
            .Include(t => t.SanPham)
                .ThenInclude(s => s.DanhMuc)
            .Include(t => t.KhoHang)
            .AsQueryable();

        if (khoId.HasValue)
            query = query.Where(t => t.MaKho == khoId.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var kw = search.Trim();
            query = query.Where(t => t.SanPham.TenSanPham.Contains(kw) || t.SanPham.MaCodeSp.Contains(kw));
        }

        var stocks = await query.OrderBy(t => t.SanPham.MaCodeSp).ThenBy(t => t.MaKho).ToListAsync();
        var logs = await _db.LichSuThayDois
            .AsNoTracking()
            .Include(l => l.NguoiThucHien)
            .Where(l => l.DoiTuong == AuditTargets.TonKho)
            .OrderByDescending(l => l.ThoiGian)
            .Take(25)
            .ToListAsync();

        var pendingExports = await _db.PhieuXuatKhos.CountAsync(p => p.TrangThai == StockReceiptStatuses.ChoXuat);

        return View(new WarehouseDashboardViewModel
        {
            KhoId = khoId,
            Search = search,
            Warehouses = await _db.KhoHangs.AsNoTracking().OrderBy(k => k.MaKho).ToListAsync(),
            Stocks = stocks,
            RecentLogs = logs,
            PendingExportCount = pendingExports
        });
    }

    /// <summary>
    /// SCR-12 / UC-12: Quản lý phiếu nhập kho.
    /// </summary>
    [HttpGet]
    [RequirePermission(PermissionCodes.StockImport)]
    public async Task<IActionResult> Imports()
    {
        var vm = new WarehouseImportViewModel
        {
            Receipts = await _db.PhieuNhapKhos
                .AsNoTracking()
                .Include(p => p.KhoHang)
                .Include(p => p.NhaCungCap)
                .Include(p => p.NhanVienKho).ThenInclude(nv => nv.NguoiDung)
                .Include(p => p.ChiTiets).ThenInclude(c => c.SanPham)
                .OrderByDescending(p => p.NgayNhap)
                .ToListAsync(),
            Warehouses = await _db.KhoHangs.AsNoTracking().Where(k => k.TrangThai == "HOAT_DONG").ToListAsync(),
            Suppliers = await _db.NhaCungCaps.AsNoTracking().ToListAsync(),
            Products = await _db.SanPhams.AsNoTracking().OrderBy(s => s.MaCodeSp).ToListAsync()
        };
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequirePermission(PermissionCodes.StockImport)]
    public async Task<IActionResult> CreateImport(
        int maKho, int maNcc, List<long> productIds, List<int> expectedQtys, List<int> actualQtys, List<decimal> unitCosts, bool confirmImmediately = true)
    {
        var items = new List<ImportItemDto>();
        for (int i = 0; i < productIds.Count; i++)
        {
            if (productIds[i] <= 0) continue;
            items.Add(new ImportItemDto(
                productIds[i],
                i < expectedQtys.Count ? expectedQtys[i] : 0,
                i < actualQtys.Count ? actualQtys[i] : 0,
                i < unitCosts.Count ? unitCosts[i] : 0m));
        }

        var res = await _inventory.CreateAndConfirmImportAsync(maKho, maNcc, User.GetUserId(), items, confirmImmediately);
        TempData[res.Success ? "Success" : "Error"] = res.Message;
        return RedirectToAction(nameof(Imports));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequirePermission(PermissionCodes.StockImport)]
    public async Task<IActionResult> ConfirmImport(long maPhieuNhap, Dictionary<long, int> actualQuantities)
    {
        var res = await _inventory.ConfirmExistingImportAsync(maPhieuNhap, User.GetUserId(), actualQuantities);
        TempData[res.Success ? "Success" : "Error"] = res.Message;
        return RedirectToAction(nameof(Imports));
    }

    /// <summary>
    /// SCR-13 / UC-13: Danh sách phiếu xuất kho & xác nhận xuất kho theo đơn hàng.
    /// </summary>
    [HttpGet]
    [RequirePermission(PermissionCodes.StockExport)]
    public async Task<IActionResult> Exports()
    {
        var list = await _db.PhieuXuatKhos
            .AsNoTracking()
            .Include(p => p.DonHang)
            .Include(p => p.KhoHang)
            .Include(p => p.NhanVienKho).ThenInclude(nv => nv!.NguoiDung)
            .Include(p => p.ChiTiets).ThenInclude(c => c.SanPham)
            .OrderBy(p => p.TrangThai == StockReceiptStatuses.ChoXuat ? 0 : 1)
            .ThenByDescending(p => p.MaPhieuXuat)
            .ToListAsync();

        return View(list);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequirePermission(PermissionCodes.StockExport)]
    public async Task<IActionResult> ConfirmExport(long maPhieuXuat)
    {
        var res = await _inventory.ConfirmExportAsync(maPhieuXuat, User.GetUserId());
        TempData[res.Success ? "Success" : "Error"] = res.Message;
        return RedirectToAction(nameof(Exports));
    }

    /// <summary>
    /// SCR-13 / UC-14: Ghi nhận hàng lỗi, hư hỏng, hết hạn (FR-022).
    /// </summary>
    [HttpGet]
    [RequirePermission(PermissionCodes.StockAdjust)]
    public async Task<IActionResult> Adjustments()
    {
        var vm = new WarehouseAdjustmentViewModel
        {
            Adjustments = await _db.PhieuDieuChinhKhos
                .AsNoTracking()
                .Include(p => p.KhoHang)
                .Include(p => p.SanPham)
                .Include(p => p.NhanVienKho).ThenInclude(nv => nv.NguoiDung)
                .OrderByDescending(p => p.NgayTao)
                .ToListAsync(),
            Warehouses = await _db.KhoHangs.AsNoTracking().Where(k => k.TrangThai == "HOAT_DONG").ToListAsync(),
            Products = await _db.SanPhams.AsNoTracking().OrderBy(s => s.MaCodeSp).ToListAsync()
        };
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequirePermission(PermissionCodes.StockAdjust)]
    public async Task<IActionResult> RecordAdjustment(int maKho, long maSanPham, string loaiDieuChinh, int soLuong, string lyDo)
    {
        var res = await _inventory.RecordAdjustmentAsync(maKho, maSanPham, User.GetUserId(), loaiDieuChinh, soLuong, lyDo);
        TempData[res.Success ? "Success" : "Error"] = res.Message;
        return RedirectToAction(nameof(Adjustments));
    }
}

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StationeryStore.Web.Data;
using StationeryStore.Web.Models;
using StationeryStore.Web.Services;

namespace StationeryStore.Web.Controllers;

[RequirePermission(PermissionCodes.DeliveryViewAssigned)]
public class DeliveryController : Controller
{
    private readonly StationeryDbContext _db;
    private readonly IDeliveryService _deliveryService;

    public DeliveryController(StationeryDbContext db, IDeliveryService deliveryService)
    {
        _db = db;
        _deliveryService = deliveryService;
    }

    /// <summary>
    /// SCR-14 / UC-15: Danh sách đơn hàng được phân công cho chính nhân viên giao hàng (NFR-006, NFR-007).
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Index(string? status)
    {
        var shipperId = User.GetUserId();
        var query = _db.VanDons
            .AsNoTracking()
            .Include(v => v.DonHang)
                .ThenInclude(d => d.ChiTiets)
                    .ThenInclude(c => c.SanPham)
            .Where(v => v.MaNvGiao == shipperId);

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(v => v.TrangThaiGiao == status);

        var waybills = await query
            .OrderBy(v => v.TrangThaiGiao == DeliveryStatuses.ChoLayHang ? 0 : v.TrangThaiGiao == DeliveryStatuses.DangGiao ? 1 : 2)
            .ThenByDescending(v => v.NgayPhanCong)
            .ToListAsync();

        ViewBag.FilterStatus = status;
        return View(waybills);
    }

    /// <summary>
    /// SCR-15 / UC-16: Cập nhật trạng thái giao hàng & thu hộ COD.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequirePermission(PermissionCodes.DeliveryUpdateStatus)]
    public async Task<IActionResult> UpdateStatus(long vanDonId, string newStatus, string? note)
    {
        var res = await _deliveryService.UpdateDeliveryStatusAsync(vanDonId, User.GetUserId(), newStatus, note);
        TempData[res.Success ? "Success" : "Error"] = res.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequirePermission(PermissionCodes.DeliveryCodReconcile)]
    public async Task<IActionResult> RemitCod(long vanDonId)
    {
        var shipperId = User.GetUserId();
        var owns = await _db.VanDons.AnyAsync(v => v.MaVanDon == vanDonId && v.MaNvGiao == shipperId);
        if (!owns && User.GetRoleName() != RoleNames.QuanLy)
            return Forbid();

        var res = await _deliveryService.MarkCodRemittedAsync(vanDonId, shipperId);
        TempData[res.Success ? "Success" : "Error"] = res.Message;
        return RedirectToAction(nameof(Index));
    }
}

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StationeryStore.Web.Data;
using StationeryStore.Web.Models;
using StationeryStore.Web.Models.ViewModels;
using StationeryStore.Web.Services;

namespace StationeryStore.Web.Controllers;

[Authorize(Roles = RoleNames.KhachHang)]
public class MockPaymentController : Controller
{
    private readonly StationeryDbContext _db;
    private readonly IPaymentService _paymentService;

    public MockPaymentController(StationeryDbContext db, IPaymentService paymentService)
    {
        _db = db;
        _paymentService = paymentService;
    }

    /// <summary>
    /// SCR-06 / UC-05: Giao diện Cổng thanh toán giả lập (FR-001, FR-038, FR-039, NFR-011..013).
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Pay(long orderId)
    {
        var customerId = User.GetUserId();
        var order = await _db.DonHangs
            .Include(d => d.KhachHang)
                .ThenInclude(k => k.NguoiDung)
            .FirstOrDefaultAsync(d => d.MaDonHang == orderId && d.MaKhachHang == customerId);

        if (order == null) return NotFound();

        if (order.TrangThaiDon is OrderStatuses.DaHuy or OrderStatuses.TuChoi)
        {
            TempData["Error"] = "Đơn hàng đã bị hủy hoặc từ chối, không thể thanh toán.";
            return RedirectToAction("OrderDetail", "Cart", new { id = orderId });
        }

        if (order.TrangThaiTt == PaymentStatuses.DaThanhToan)
        {
            TempData["Success"] = "Đơn hàng này đã được thanh toán.";
            return RedirectToAction("OrderDetail", "Cart", new { id = orderId });
        }

        var tx = await _paymentService.InitiateGatewayPaymentAsync(orderId);
        return View(new MockPaymentViewModel
        {
            TransactionId = tx.MaGiaoDich,
            OrderId = order.MaDonHang,
            OrderCode = order.MaCodeDon,
            Amount = order.TongThanhToan,
            CustomerName = order.KhachHang.NguoiDung.HoTen
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Callback(long transactionId, long orderId, decimal amount, string outcome)
    {
        var customerId = User.GetUserId();
        var ownsOrder = await _db.DonHangs.AnyAsync(d => d.MaDonHang == orderId && d.MaKhachHang == customerId);
        if (!ownsOrder) return Forbid();

        var normalizedStatus = outcome == "SUCCESS"
            ? PaymentStatuses.ThanhCong
            : PaymentStatuses.ThatBai;

        var msg = outcome == "TIMEOUT"
            ? "Quá thời gian phản hồi 5 giây từ cổng thanh toán giả lập (NFR-011)"
            : null;

        var res = await _paymentService.ProcessGatewayCallbackAsync(transactionId, orderId, amount, normalizedStatus, msg);
        TempData[res.Success ? "Success" : "Error"] = res.Message;

        return RedirectToAction("OrderDetail", "Cart", new { id = orderId });
    }
}

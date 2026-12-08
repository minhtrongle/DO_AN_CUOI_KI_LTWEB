using System.Data;
using Microsoft.EntityFrameworkCore;
using StationeryStore.Web.Data;
using StationeryStore.Web.Models;
using StationeryStore.Web.Models.Entities;

namespace StationeryStore.Web.Services;

public interface IPaymentService
{
    Task<GiaoDichThanhToan> InitiateGatewayPaymentAsync(long orderId);
    Task<ServiceResult> ProcessGatewayCallbackAsync(long transactionId, long orderId, decimal amount, string resultStatus, string? message);
}

public class PaymentService : IPaymentService
{
    private readonly StationeryDbContext _db;
    private readonly IOrderService _orderService;

    public PaymentService(StationeryDbContext db, IOrderService orderService)
    {
        _db = db;
        _orderService = orderService;
    }

    public async Task<GiaoDichThanhToan> InitiateGatewayPaymentAsync(long orderId)
    {
        var order = await _db.DonHangs.FirstOrDefaultAsync(d => d.MaDonHang == orderId)
            ?? throw new InvalidOperationException("Không tìm thấy đơn hàng.");

        if (order.TrangThaiTt == PaymentStatuses.DaThanhToan)
            throw new InvalidOperationException("Đơn hàng đã được thanh toán.");

        var txRecord = new GiaoDichThanhToan
        {
            MaDonHang = order.MaDonHang,
            PhuongThuc = PaymentMethods.CongGiaLap,
            SoTien = order.TongThanhToan,
            TrangThai = PaymentStatuses.KhoiTao,
            ThongDiepPhanHoi = "Khởi tạo yêu cầu sang Cổng thanh toán giả lập",
            ThoiGianGd = DateTime.Now
        };

        _db.GiaoDichThanhToans.Add(txRecord);
        await _db.SaveChangesAsync();
        return txRecord;
    }

    /// <summary>
    /// Thuật toán 4.3.3: Đối chiếu callback Cổng thanh toán giả lập (FR-038, FR-039, NFR-011..013).
    /// </summary>
    public async Task<ServiceResult> ProcessGatewayCallbackAsync(
        long transactionId, long orderId, decimal amount, string resultStatus, string? message)
    {
        await using var dbTx = await _db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead);
        try
        {
            var gd = await _db.GiaoDichThanhToans
                .FromSqlInterpolated($"SELECT * FROM dbo.giao_dich_thanh_toan WITH (UPDLOCK, ROWLOCK) WHERE ma_giao_dich = {transactionId}")
                .FirstOrDefaultAsync();

            if (gd == null)
                return ServiceResult.Fail("Không tìm thấy giao dịch thanh toán.");

            // Idempotency check
            if (gd.TrangThai != PaymentStatuses.KhoiTao)
                return ServiceResult.Ok("Giao dịch đã được xử lý trước đó.", gd.MaGiaoDich);

            var order = await _db.DonHangs
                .FromSqlInterpolated($"SELECT * FROM dbo.don_hang WITH (UPDLOCK, ROWLOCK) WHERE ma_don_hang = {orderId}")
                .FirstOrDefaultAsync();

            // NFR-012: Đối chiếu chính xác mã đơn hàng và số tiền
            if (order == null || gd.MaDonHang != order.MaDonHang || gd.SoTien != amount || order.TongThanhToan != amount)
                return ServiceResult.Fail("Dữ liệu đối chiếu mã đơn hàng hoặc số tiền không khớp (NFR-012).");

            var now = DateTime.Now;
            var gatewayTxCode = $"MOCKGW-{now:yyyyMMddHHmmss}-{gd.MaGiaoDich}";
            gd.MaGdCongTt = gatewayTxCode;
            gd.ThoiGianGd = now;

            if (resultStatus == PaymentStatuses.ThanhCong)
            {
                gd.TrangThai = PaymentStatuses.ThanhCong;
                gd.ThongDiepPhanHoi = string.IsNullOrWhiteSpace(message) ? "Thanh toán trực tuyến giả lập thành công" : message;

                order.TrangThaiTt = PaymentStatuses.DaThanhToan;
                order.NgayCapNhat = now;
                await _db.SaveChangesAsync();

                // FR-009: Tự động sinh hóa đơn
                var invoice = await _orderService.EnsureInvoiceCreatedAsync(order);

                _db.ThongBaos.Add(new ThongBao
                {
                    MaNguoiDung = order.MaKhachHang,
                    MaDonHang = order.MaDonHang,
                    TieuDe = $"Thanh toán thành công #{order.MaCodeDon}",
                    NoiDung = $"Giao dịch {gatewayTxCode} ({amount:N0} đ) đã hoàn tất. Hóa đơn {invoice.SoHoaDon} đã được phát hành.",
                    DaDoc = false,
                    NgayTao = now
                });

                _db.LichSuThayDois.Add(new LichSuThayDoi
                {
                    DoiTuong = AuditTargets.DonHang,
                    MaDoiTuong = order.MaDonHang,
                    TrangThaiCu = PaymentStatuses.ChuaThanhToan,
                    TrangThaiMoi = PaymentStatuses.DaThanhToan,
                    NoiDungThayDoi = $"Thanh toán Online thành công qua cổng giả lập ({gatewayTxCode}), xuất hóa đơn {invoice.SoHoaDon}",
                    MaNguoiThucHien = order.MaKhachHang,
                    ThoiGian = now
                });

                await _db.SaveChangesAsync();
                await dbTx.CommitAsync();
                return ServiceResult.Ok($"Thanh toán thành công! Mã giao dịch: {gatewayTxCode}. Hóa đơn {invoice.SoHoaDon} đã được tạo.", gd.MaGiaoDich);
            }
            else
            {
                // NFR-013: Tuyệt đối KHÔNG cập nhật trạng thái thanh toán đơn hàng thành DA_THANH_TOAN khi thất bại
                gd.TrangThai = PaymentStatuses.ThatBai;
                gd.ThongDiepPhanHoi = string.IsNullOrWhiteSpace(message) ? "Giao dịch thất bại hoặc quá thời gian chờ từ cổng giả lập" : message;
                order.TrangThaiTt = PaymentStatuses.ThatBai;
                order.NgayCapNhat = now;

                await _db.SaveChangesAsync();
                await dbTx.CommitAsync();
                return ServiceResult.Fail("Thanh toán thất bại hoặc đã bị hủy tại cổng thanh toán giả lập. Đơn hàng vẫn ở trạng thái chưa thanh toán (NFR-013).");
            }
        }
        catch (Exception ex)
        {
            await dbTx.RollbackAsync();
            return ServiceResult.Fail($"Lỗi xử lý thanh toán: {ex.Message}");
        }
    }
}

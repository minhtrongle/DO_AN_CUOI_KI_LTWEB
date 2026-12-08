using System.Data;
using Microsoft.EntityFrameworkCore;
using StationeryStore.Web.Data;
using StationeryStore.Web.Models;
using StationeryStore.Web.Models.Entities;

namespace StationeryStore.Web.Services;

public interface IDeliveryService
{
    Task<ServiceResult> UpdateDeliveryStatusAsync(long vanDonId, long shipperId, string newStatus, string? note);
    Task<ServiceResult> MarkCodRemittedAsync(long vanDonId, long actorId);
}

public class DeliveryService : IDeliveryService
{
    private readonly StationeryDbContext _db;
    private readonly IOrderService _orderService;

    public DeliveryService(StationeryDbContext db, IOrderService orderService)
    {
        _db = db;
        _orderService = orderService;
    }

    /// <summary>
    /// UC-16 / FR-020, FR-033, FR-042, NFR-006: Nhân viên giao hàng cập nhật trạng thái vận đơn hợp lệ.
    /// </summary>
    public async Task<ServiceResult> UpdateDeliveryStatusAsync(long vanDonId, long shipperId, string newStatus, string? note)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead);
        try
        {
            var vd = await _db.VanDons
                .Include(v => v.DonHang)
                .FirstOrDefaultAsync(v => v.MaVanDon == vanDonId);

            if (vd == null)
                return ServiceResult.Fail("Không tìm thấy vận đơn.");

            // NFR-006 / NFR-007: Chỉ nhân viên được phân công mới được cập nhật
            if (vd.MaNvGiao != shipperId)
                return ServiceResult.Fail("Bạn không có quyền cập nhật vận đơn không được phân công cho mình (NFR-006).");

            // FR-033: Kiểm tra chuyển trạng thái hợp lệ
            bool validTransition = (vd.TrangThaiGiao, newStatus) switch
            {
                (DeliveryStatuses.ChoLayHang, DeliveryStatuses.DangGiao) => true,
                (DeliveryStatuses.DangGiao, DeliveryStatuses.GiaoThanhCong) => true,
                (DeliveryStatuses.DangGiao, DeliveryStatuses.GiaoThatBai) => true,
                _ => false
            };

            if (!validTransition)
                return ServiceResult.Fail($"Không thể chuyển trạng thái từ {vd.TrangThaiGiao} sang {newStatus} (FR-033).");

            if (newStatus == DeliveryStatuses.GiaoThatBai && string.IsNullOrWhiteSpace(note))
                return ServiceResult.Fail("Vui lòng nhập lý do khi giao hàng thất bại.");

            var now = DateTime.Now;
            var oldDeliveryStatus = vd.TrangThaiGiao;
            var oldOrderStatus = vd.DonHang.TrangThaiDon;

            vd.TrangThaiGiao = newStatus;
            if (!string.IsNullOrWhiteSpace(note))
                vd.GhiChu = note.Trim();

            if (newStatus == DeliveryStatuses.DangGiao)
            {
                vd.DonHang.TrangThaiDon = OrderStatuses.DangGiao;
            }
            else if (newStatus == DeliveryStatuses.GiaoThanhCong)
            {
                vd.NgayHoanTat = now;
                vd.DonHang.TrangThaiDon = OrderStatuses.DaGiao;

                if (vd.DonHang.PhuongThucTt == PaymentMethods.Cod)
                {
                    vd.DonHang.TrangThaiTt = PaymentStatuses.DaThanhToan;
                    vd.TienThuHoCod = vd.DonHang.TongThanhToan;
                    vd.TrangThaiNopCod = CodRemitStatuses.ChuaNop;

                    _db.GiaoDichThanhToans.Add(new GiaoDichThanhToan
                    {
                        MaDonHang = vd.MaDonHang,
                        PhuongThuc = PaymentMethods.Cod,
                        MaGdCongTt = $"COD-{vd.MaCodeVanDon}",
                        SoTien = vd.DonHang.TongThanhToan,
                        TrangThai = PaymentStatuses.ThanhCong,
                        ThongDiepPhanHoi = "Thu tiền mặt COD khi giao thành công",
                        ThoiGianGd = now
                    });
                }

                await _db.SaveChangesAsync();
                var invoice = await _orderService.EnsureInvoiceCreatedAsync(vd.DonHang);

                _db.ThongBaos.Add(new ThongBao
                {
                    MaNguoiDung = vd.DonHang.MaKhachHang,
                    MaDonHang = vd.MaDonHang,
                    TieuDe = $"Giao hàng thành công #{vd.DonHang.MaCodeDon}",
                    NoiDung = $"Đơn hàng {vd.DonHang.MaCodeDon} (Vận đơn {vd.MaCodeVanDon}) đã được giao thành công. Hóa đơn {invoice.SoHoaDon} đã sẵn sàng.",
                    DaDoc = false,
                    NgayTao = now
                });
            }
            else if (newStatus == DeliveryStatuses.GiaoThatBai)
            {
                vd.NgayHoanTat = now;
                vd.DonHang.TrangThaiDon = OrderStatuses.GiaoThatBai;
                vd.TienThuHoCod = 0m;
                vd.TrangThaiNopCod = CodRemitStatuses.KhongApDung;
            }

            vd.DonHang.NgayCapNhat = now;

            _db.LichSuThayDois.Add(new LichSuThayDoi
            {
                DoiTuong = AuditTargets.VanDon,
                MaDoiTuong = vd.MaVanDon,
                TrangThaiCu = oldDeliveryStatus,
                TrangThaiMoi = newStatus,
                NoiDungThayDoi = $"NV giao hàng cập nhật vận đơn {vd.MaCodeVanDon} -> {newStatus}" +
                                 (string.IsNullOrWhiteSpace(note) ? "" : $" ({note.Trim()})"),
                MaNguoiThucHien = shipperId,
                ThoiGian = now
            });

            _db.LichSuThayDois.Add(new LichSuThayDoi
            {
                DoiTuong = AuditTargets.DonHang,
                MaDoiTuong = vd.MaDonHang,
                TrangThaiCu = oldOrderStatus,
                TrangThaiMoi = vd.DonHang.TrangThaiDon,
                NoiDungThayDoi = $"Cập nhật từ vận đơn {vd.MaCodeVanDon} -> {vd.DonHang.TrangThaiDon}",
                MaNguoiThucHien = shipperId,
                ThoiGian = now
            });

            await _db.SaveChangesAsync();
            await tx.CommitAsync();
            return ServiceResult.Ok($"Đã cập nhật vận đơn {vd.MaCodeVanDon} sang trạng thái {DeliveryStatuses.ToDisplayName(newStatus)}.");
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            return ServiceResult.Fail($"Lỗi cập nhật giao hàng: {ex.Message}");
        }
    }

    public async Task<ServiceResult> MarkCodRemittedAsync(long vanDonId, long actorId)
    {
        var vd = await _db.VanDons.FirstOrDefaultAsync(v => v.MaVanDon == vanDonId);
        if (vd == null) return ServiceResult.Fail("Không tìm thấy vận đơn.");

        if (vd.TrangThaiGiao != DeliveryStatuses.GiaoThanhCong || vd.TrangThaiNopCod != CodRemitStatuses.ChuaNop)
            return ServiceResult.Fail("Vận đơn không có khoản COD chờ nộp.");

        vd.TrangThaiNopCod = CodRemitStatuses.DaNop;
        _db.LichSuThayDois.Add(new LichSuThayDoi
        {
            DoiTuong = AuditTargets.VanDon,
            MaDoiTuong = vd.MaVanDon,
            TrangThaiCu = CodRemitStatuses.ChuaNop,
            TrangThaiMoi = CodRemitStatuses.DaNop,
            NoiDungThayDoi = $"Xác nhận đã nộp đủ {vd.TienThuHoCod:N0} đ tiền COD cho vận đơn {vd.MaCodeVanDon}",
            MaNguoiThucHien = actorId,
            ThoiGian = DateTime.Now
        });

        await _db.SaveChangesAsync();
        return ServiceResult.Ok($"Đã xác nhận nộp tiền COD {vd.TienThuHoCod:N0} đ cho vận đơn {vd.MaCodeVanDon}.");
    }
}

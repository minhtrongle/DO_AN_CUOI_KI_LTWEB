using System.Data;
using Microsoft.EntityFrameworkCore;
using StationeryStore.Web.Data;
using StationeryStore.Web.Models;
using StationeryStore.Web.Models.Entities;

namespace StationeryStore.Web.Services;

public record StockReservationItem(long MaSanPham, int MaKho, int SoLuong);
public record ImportItemDto(long MaSanPham, int SoLuongDuKien, int SoLuongThucTe, decimal DonGiaNhap);

public class ServiceResult
{
    public bool Success { get; init; }
    public string Message { get; init; } = string.Empty;
    public long? EntityId { get; init; }

    public static ServiceResult Ok(string message, long? id = null) => new() { Success = true, Message = message, EntityId = id };
    public static ServiceResult Fail(string message) => new() { Success = false, Message = message };
}

public interface IInventoryService
{
    Task<int> GetTotalAvailableAsync(long maSanPham);
    Task<TonKho?> PickBestWarehouseForProductAsync(long maSanPham, int requiredQty);
    Task ReserveStockAsync(IEnumerable<StockReservationItem> items);
    Task ReleaseReservedStockAsync(IEnumerable<StockReservationItem> items);
    Task<ServiceResult> CreateAndConfirmImportAsync(int maKho, int maNcc, long maNvKho, List<ImportItemDto> items, bool confirmImmediately);
    Task<ServiceResult> ConfirmExistingImportAsync(long maPhieuNhap, long maNvKho, Dictionary<long, int> actualQuantities);
    Task<ServiceResult> ConfirmExportAsync(long maPhieuXuat, long maNvKho);
    Task<ServiceResult> RecordAdjustmentAsync(int maKho, long maSanPham, long maNvKho, string loaiDieuChinh, int soLuong, string lyDo);
}

public class InventoryService : IInventoryService
{
    private readonly StationeryDbContext _db;

    public InventoryService(StationeryDbContext db)
    {
        _db = db;
    }

    public async Task<int> GetTotalAvailableAsync(long maSanPham)
    {
        return await _db.TonKhos
            .Where(t => t.MaSanPham == maSanPham && t.KhoHang.TrangThai == "HOAT_DONG")
            .SumAsync(t => t.SoLuongTon - t.SoLuongTamGiu);
    }

    public async Task<TonKho?> PickBestWarehouseForProductAsync(long maSanPham, int requiredQty)
    {
        return await _db.TonKhos
            .Include(t => t.KhoHang)
            .Where(t => t.MaSanPham == maSanPham && t.KhoHang.TrangThai == "HOAT_DONG" && (t.SoLuongTon - t.SoLuongTamGiu) >= requiredQty)
            .OrderByDescending(t => t.SoLuongTon - t.SoLuongTamGiu)
            .FirstOrDefaultAsync();
    }

    /// <summary>
    /// Thuật toán 4.3.2: Tạm giữ tồn kho nguyên tử trong giao dịch (cần được gọi trong Transaction đang mở).
    /// Sắp xếp theo (MaSanPham, MaKho) tăng dần để tránh deadlock.
    /// </summary>
    public async Task ReserveStockAsync(IEnumerable<StockReservationItem> items)
    {
        var sorted = items
            .GroupBy(i => (i.MaSanPham, i.MaKho))
            .Select(g => new StockReservationItem(g.Key.MaSanPham, g.Key.MaKho, g.Sum(x => x.SoLuong)))
            .OrderBy(i => i.MaSanPham)
            .ThenBy(i => i.MaKho)
            .ToList();

        foreach (var item in sorted)
        {
            if (item.SoLuong <= 0)
                throw new InvalidOperationException("Số lượng đặt hàng phải là số nguyên dương.");

            // Lock row with UPDLOCK, ROWLOCK in SQL Server
            var ton = await _db.TonKhos
                .FromSqlInterpolated($"SELECT * FROM dbo.ton_kho WITH (UPDLOCK, ROWLOCK) WHERE ma_san_pham = {item.MaSanPham} AND ma_kho = {item.MaKho}")
                .FirstOrDefaultAsync();

            if (ton == null)
                throw new InvalidOperationException($"Sản phẩm #{item.MaSanPham} chưa được thiết lập tồn kho tại kho #{item.MaKho}.");

            var khaDung = ton.SoLuongTon - ton.SoLuongTamGiu;
            if (khaDung < item.SoLuong)
            {
                var spName = await _db.SanPhams.Where(s => s.MaSanPham == item.MaSanPham).Select(s => s.TenSanPham).FirstOrDefaultAsync();
                throw new InvalidOperationException($"Sản phẩm \"{spName}\" chỉ còn {khaDung} sản phẩm khả dụng tại kho.");
            }

            ton.SoLuongTamGiu += item.SoLuong;
            ton.NgayCapNhat = DateTime.Now;
        }

        await _db.SaveChangesAsync();
    }

    public async Task ReleaseReservedStockAsync(IEnumerable<StockReservationItem> items)
    {
        var sorted = items
            .GroupBy(i => (i.MaSanPham, i.MaKho))
            .Select(g => new StockReservationItem(g.Key.MaSanPham, g.Key.MaKho, g.Sum(x => x.SoLuong)))
            .OrderBy(i => i.MaSanPham)
            .ThenBy(i => i.MaKho)
            .ToList();

        foreach (var item in sorted)
        {
            var ton = await _db.TonKhos
                .FromSqlInterpolated($"SELECT * FROM dbo.ton_kho WITH (UPDLOCK, ROWLOCK) WHERE ma_san_pham = {item.MaSanPham} AND ma_kho = {item.MaKho}")
                .FirstOrDefaultAsync();

            if (ton != null)
            {
                ton.SoLuongTamGiu = Math.Max(0, ton.SoLuongTamGiu - item.SoLuong);
                ton.NgayCapNhat = DateTime.Now;
            }
        }

        await _db.SaveChangesAsync();
    }

    public async Task<ServiceResult> CreateAndConfirmImportAsync(
        int maKho, int maNcc, long maNvKho, List<ImportItemDto> items, bool confirmImmediately)
    {
        if (items.Count == 0)
            return ServiceResult.Fail("Phiếu nhập kho phải có ít nhất 1 sản phẩm.");

        foreach (var item in items)
        {
            if (item.SoLuongDuKien <= 0 || item.SoLuongThucTe <= 0)
                return ServiceResult.Fail("Số lượng dự kiến và thực tế nhập kho phải là số nguyên dương (FR-035).");
            if (item.DonGiaNhap < 0)
                return ServiceResult.Fail("Đơn giá nhập không được âm.");
        }

        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead);
        try
        {
            var now = DateTime.Now;
            var code = $"PN-{now:yyyyMMddHHmmss}-{Random.Shared.Next(100, 999)}";
            var phieu = new PhieuNhapKho
            {
                MaCodePn = code,
                MaKho = maKho,
                MaNcc = maNcc,
                MaNvKho = maNvKho,
                TrangThai = confirmImmediately ? StockReceiptStatuses.DaXacNhan : StockReceiptStatuses.Nhap,
                NgayNhap = now,
                NgayXacNhan = confirmImmediately ? now : null
            };

            foreach (var item in items)
            {
                phieu.ChiTiets.Add(new ChiTietNhapKho
                {
                    MaSanPham = item.MaSanPham,
                    SoLuongDuKien = item.SoLuongDuKien,
                    SoLuongThucTe = item.SoLuongThucTe,
                    DonGiaNhap = item.DonGiaNhap
                });
            }

            _db.PhieuNhapKhos.Add(phieu);
            await _db.SaveChangesAsync();

            if (confirmImmediately)
            {
                await ApplyImportToStockAsync(phieu, maNvKho, now);
            }

            await tx.CommitAsync();
            return ServiceResult.Ok(
                confirmImmediately ? $"Đã lập và xác nhận nhập kho phiếu {code}." : $"Đã lưu nháp phiếu nhập {code}.",
                phieu.MaPhieuNhap);
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            return ServiceResult.Fail($"Lỗi nhập kho: {ex.Message}");
        }
    }

    public async Task<ServiceResult> ConfirmExistingImportAsync(long maPhieuNhap, long maNvKho, Dictionary<long, int> actualQuantities)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead);
        try
        {
            var phieu = await _db.PhieuNhapKhos
                .Include(p => p.ChiTiets)
                .FirstOrDefaultAsync(p => p.MaPhieuNhap == maPhieuNhap);

            if (phieu == null) return ServiceResult.Fail("Không tìm thấy phiếu nhập kho.");
            if (phieu.TrangThai != StockReceiptStatuses.Nhap)
                return ServiceResult.Fail("Chỉ phiếu nhập ở trạng thái NHAP mới có thể xác nhận.");

            foreach (var ct in phieu.ChiTiets)
            {
                if (actualQuantities.TryGetValue(ct.MaCtNhap, out var qty))
                {
                    if (qty <= 0)
                        return ServiceResult.Fail("Số lượng thực tế nhận phải là số nguyên dương (FR-035).");
                    ct.SoLuongThucTe = qty;
                }
            }

            var now = DateTime.Now;
            phieu.TrangThai = StockReceiptStatuses.DaXacNhan;
            phieu.NgayXacNhan = now;

            await ApplyImportToStockAsync(phieu, maNvKho, now);
            await tx.CommitAsync();
            return ServiceResult.Ok($"Đã xác nhận nhập kho phiếu {phieu.MaCodePn}.", phieu.MaPhieuNhap);
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            return ServiceResult.Fail($"Không thể xác nhận phiếu nhập: {ex.Message}");
        }
    }

    private async Task ApplyImportToStockAsync(PhieuNhapKho phieu, long maNvKho, DateTime now)
    {
        foreach (var ct in phieu.ChiTiets.OrderBy(c => c.MaSanPham))
        {
            var ton = await _db.TonKhos
                .FromSqlInterpolated($"SELECT * FROM dbo.ton_kho WITH (UPDLOCK, ROWLOCK) WHERE ma_san_pham = {ct.MaSanPham} AND ma_kho = {phieu.MaKho}")
                .FirstOrDefaultAsync();

            int oldQty = 0;
            if (ton == null)
            {
                ton = new TonKho
                {
                    MaSanPham = ct.MaSanPham,
                    MaKho = phieu.MaKho,
                    SoLuongTon = ct.SoLuongThucTe,
                    SoLuongTamGiu = 0,
                    NgayCapNhat = now
                };
                _db.TonKhos.Add(ton);
            }
            else
            {
                oldQty = ton.SoLuongTon;
                ton.SoLuongTon += ct.SoLuongThucTe;
                ton.NgayCapNhat = now;
            }

            await _db.SaveChangesAsync();

            _db.LichSuThayDois.Add(new LichSuThayDoi
            {
                DoiTuong = AuditTargets.TonKho,
                MaDoiTuong = ton.MaTonKho,
                TrangThaiCu = oldQty.ToString(),
                TrangThaiMoi = ton.SoLuongTon.ToString(),
                NoiDungThayDoi = $"Nhập kho +{ct.SoLuongThucTe} (SP #{ct.MaSanPham}) theo phiếu {phieu.MaCodePn}",
                MaNguoiThucHien = maNvKho,
                ThoiGian = now
            });
        }

        await _db.SaveChangesAsync();
    }

    /// <summary>
    /// Thuật toán 4.3.2: Xác nhận xuất kho theo đơn hàng (UC-13, FR-023, FR-031, FR-032).
    /// </summary>
    public async Task<ServiceResult> ConfirmExportAsync(long maPhieuXuat, long maNvKho)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead);
        try
        {
            var phieu = await _db.PhieuXuatKhos
                .FromSqlInterpolated($"SELECT * FROM dbo.phieu_xuat_kho WITH (UPDLOCK, ROWLOCK) WHERE ma_phieu_xuat = {maPhieuXuat}")
                .FirstOrDefaultAsync();

            if (phieu == null) return ServiceResult.Fail("Không tìm thấy phiếu xuất kho.");
            if (phieu.TrangThai != StockReceiptStatuses.ChoXuat)
                return ServiceResult.Fail("Phiếu xuất kho không ở trạng thái CHO_XUAT.");

            var chiTiets = await _db.ChiTietXuatKhos
                .Where(c => c.MaPhieuXuat == maPhieuXuat)
                .OrderBy(c => c.MaSanPham)
                .ToListAsync();

            var now = DateTime.Now;
            foreach (var ct in chiTiets)
            {
                if (ct.SoLuongXuat <= 0)
                    return ServiceResult.Fail("Số lượng xuất kho phải là số nguyên dương.");

                var ton = await _db.TonKhos
                    .FromSqlInterpolated($"SELECT * FROM dbo.ton_kho WITH (UPDLOCK, ROWLOCK) WHERE ma_san_pham = {ct.MaSanPham} AND ma_kho = {phieu.MaKho}")
                    .FirstOrDefaultAsync();

                if (ton == null || ton.SoLuongTon < ct.SoLuongXuat || ton.SoLuongTamGiu < ct.SoLuongXuat)
                    return ServiceResult.Fail($"Tồn kho hoặc số lượng tạm giữ không đủ để xuất cho sản phẩm #{ct.MaSanPham}.");

                var oldQty = ton.SoLuongTon;
                ton.SoLuongTon -= ct.SoLuongXuat;
                ton.SoLuongTamGiu -= ct.SoLuongXuat;
                ton.NgayCapNhat = now;

                _db.LichSuThayDois.Add(new LichSuThayDoi
                {
                    DoiTuong = AuditTargets.TonKho,
                    MaDoiTuong = ton.MaTonKho,
                    TrangThaiCu = oldQty.ToString(),
                    TrangThaiMoi = ton.SoLuongTon.ToString(),
                    NoiDungThayDoi = $"Xuất kho -{ct.SoLuongXuat} (SP #{ct.MaSanPham}) theo phiếu {phieu.MaCodePx}",
                    MaNguoiThucHien = maNvKho,
                    ThoiGian = now
                });
            }

            phieu.TrangThai = StockReceiptStatuses.DaXuat;
            phieu.MaNvKho = maNvKho;
            phieu.NgayXuat = now;

            var donHang = await _db.DonHangs.FirstOrDefaultAsync(d => d.MaDonHang == phieu.MaDonHang);
            if (donHang != null)
            {
                var oldStatus = donHang.TrangThaiDon;
                donHang.TrangThaiDon = OrderStatuses.DaXuatKho;
                donHang.NgayCapNhat = now;

                _db.LichSuThayDois.Add(new LichSuThayDoi
                {
                    DoiTuong = AuditTargets.DonHang,
                    MaDoiTuong = donHang.MaDonHang,
                    TrangThaiCu = oldStatus,
                    TrangThaiMoi = OrderStatuses.DaXuatKho,
                    NoiDungThayDoi = $"Nhân viên kho xác nhận xuất kho phiếu {phieu.MaCodePx}",
                    MaNguoiThucHien = maNvKho,
                    ThoiGian = now
                });
            }

            await _db.SaveChangesAsync();
            await tx.CommitAsync();
            return ServiceResult.Ok($"Đã xác nhận xuất kho phiếu {phieu.MaCodePx}.", phieu.MaPhieuXuat);
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            return ServiceResult.Fail($"Lỗi xuất kho: {ex.Message}");
        }
    }

    /// <summary>
    /// UC-14: Ghi nhận hàng lỗi, hư hỏng, hết hạn (FR-022, FR-031, FR-032, FR-035).
    /// </summary>
    public async Task<ServiceResult> RecordAdjustmentAsync(
        int maKho, long maSanPham, long maNvKho, string loaiDieuChinh, int soLuong, string lyDo)
    {
        if (soLuong <= 0)
            return ServiceResult.Fail("Số lượng điều chỉnh phải là số nguyên dương (FR-035).");
        if (string.IsNullOrWhiteSpace(lyDo))
            return ServiceResult.Fail("Vui lòng nhập lý do điều chỉnh kho.");

        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead);
        try
        {
            var ton = await _db.TonKhos
                .FromSqlInterpolated($"SELECT * FROM dbo.ton_kho WITH (UPDLOCK, ROWLOCK) WHERE ma_san_pham = {maSanPham} AND ma_kho = {maKho}")
                .FirstOrDefaultAsync();

            if (ton == null)
                return ServiceResult.Fail("Không tìm thấy bản ghi tồn kho cho sản phẩm tại kho này.");

            var khaDung = ton.SoLuongTon - ton.SoLuongTamGiu;
            if (khaDung < soLuong)
                return ServiceResult.Fail($"Số lượng khả dụng chỉ còn {khaDung} (tồn {ton.SoLuongTon}, đang tạm giữ {ton.SoLuongTamGiu}). Không thể điều chỉnh giảm {soLuong}.");

            var now = DateTime.Now;
            var oldQty = ton.SoLuongTon;
            ton.SoLuongTon -= soLuong;
            ton.NgayCapNhat = now;

            var phieu = new PhieuDieuChinhKho
            {
                MaKho = maKho,
                MaSanPham = maSanPham,
                MaNvKho = maNvKho,
                LoaiDieuChinh = loaiDieuChinh,
                SoLuong = soLuong,
                LyDo = lyDo.Trim(),
                NgayTao = now
            };
            _db.PhieuDieuChinhKhos.Add(phieu);

            _db.LichSuThayDois.Add(new LichSuThayDoi
            {
                DoiTuong = AuditTargets.TonKho,
                MaDoiTuong = ton.MaTonKho,
                TrangThaiCu = oldQty.ToString(),
                TrangThaiMoi = ton.SoLuongTon.ToString(),
                NoiDungThayDoi = $"Điều chỉnh [{loaiDieuChinh}] -{soLuong} (SP #{maSanPham}): {lyDo.Trim()}",
                MaNguoiThucHien = maNvKho,
                ThoiGian = now
            });

            await _db.SaveChangesAsync();
            await tx.CommitAsync();
            return ServiceResult.Ok($"Đã ghi nhận điều chỉnh kho -{soLuong} sản phẩm.", phieu.MaDieuChinh);
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            return ServiceResult.Fail($"Lỗi điều chỉnh kho: {ex.Message}");
        }
    }
}

using System.Data;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using StationeryStore.Web.Data;
using StationeryStore.Web.Models;
using StationeryStore.Web.Models.Entities;

namespace StationeryStore.Web.Services;

public class CheckoutRequestDto
{
    public string TenNguoiNhan { get; set; } = string.Empty;
    public string SdtNguoiNhan { get; set; } = string.Empty;
    public string DiaChiGiao { get; set; } = string.Empty;
    public string PhuongThucTt { get; set; } = PaymentMethods.Cod;
}

public class OrderPlaceResult
{
    public bool Success { get; init; }
    public string Message { get; init; } = string.Empty;
    public long? OrderId { get; init; }
    public string? OrderCode { get; init; }
    public bool RequiresOnlinePayment { get; init; }

    public static OrderPlaceResult Fail(string msg) => new() { Success = false, Message = msg };
}

public interface IOrderService
{
    Task<OrderPlaceResult> PlaceOrderAsync(long customerId, CheckoutRequestDto dto);
    Task<ServiceResult> CancelOrderByCustomerAsync(long orderId, long customerId, string? reason);
    Task<ServiceResult> BulkProcessOrdersAsync(List<long> orderIds, string action, long salesStaffId, string? rejectReason);
    Task<ServiceResult> MoveToPackingAsync(long orderId, long salesStaffId);
    Task<ServiceResult> AssignDeliveryAsync(long orderId, long deliveryStaffId, long assignedByStaffId);
    Task<HoaDon> EnsureInvoiceCreatedAsync(DonHang order);
}

public class OrderService : IOrderService
{
    private readonly StationeryDbContext _db;
    private readonly IInventoryService _inventory;

    public OrderService(StationeryDbContext db, IInventoryService inventory)
    {
        _db = db;
        _inventory = inventory;
    }

    public static string ComputeCartHash(long customerId, IEnumerable<(long ProductId, int Qty)> items, string paymentMethod, string address)
    {
        var sb = new StringBuilder();
        sb.Append(customerId).Append('|');
        foreach (var (pid, qty) in items.OrderBy(i => i.ProductId))
        {
            sb.Append(pid).Append(':').Append(qty).Append('|');
        }
        sb.Append(paymentMethod.Trim().ToUpperInvariant()).Append('|');
        sb.Append(address.Trim().ToLowerInvariant());

        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()));
        return Convert.ToHexString(bytes);
    }

    /// <summary>
    /// UC-04: Đặt hàng, tính chi phí, chống gửi trùng 60 giây (FR-024) và tạm giữ tồn kho nguyên tử.
    /// </summary>
    public async Task<OrderPlaceResult> PlaceOrderAsync(long customerId, CheckoutRequestDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.TenNguoiNhan) ||
            string.IsNullOrWhiteSpace(dto.SdtNguoiNhan) ||
            string.IsNullOrWhiteSpace(dto.DiaChiGiao))
        {
            return OrderPlaceResult.Fail("Vui lòng nhập đầy đủ họ tên, số điện thoại và địa chỉ người nhận (FR-029).");
        }

        if (dto.PhuongThucTt != PaymentMethods.Cod && dto.PhuongThucTt != PaymentMethods.TrucTuyen)
            return OrderPlaceResult.Fail("Phương thức thanh toán không hợp lệ.");

        var cart = await _db.GioHangs
            .Include(g => g.ChiTiets)
                .ThenInclude(c => c.SanPham)
            .FirstOrDefaultAsync(g => g.MaKhachHang == customerId);

        if (cart == null || cart.ChiTiets.Count == 0)
            return OrderPlaceResult.Fail("Giỏ hàng của bạn đang trống.");

        var activeItems = cart.ChiTiets
            .Where(c => c.SanPham.TrangThai == "DANG_KINH_DOANH" && c.SoLuong > 0)
            .ToList();

        if (activeItems.Count != cart.ChiTiets.Count)
            return OrderPlaceResult.Fail("Một số sản phẩm trong giỏ hàng đã ngừng kinh doanh, vui lòng kiểm tra lại.");

        var cartHash = ComputeCartHash(
            customerId,
            activeItems.Select(i => (i.MaSanPham, i.SoLuong)),
            dto.PhuongThucTt,
            dto.DiaChiGiao);

        // Thuật toán 4.3.1: Chặn gửi lặp trong vòng 60 giây (FR-024)
        var threshold = DateTime.Now.AddSeconds(-60);
        var dupOrder = await _db.DonHangs
            .AsNoTracking()
            .Where(d => d.MaKhachHang == customerId && d.HashGioHang == cartHash && d.NgayDat >= threshold)
            .OrderByDescending(d => d.NgayDat)
            .Select(d => new { d.MaCodeDon })
            .FirstOrDefaultAsync();

        if (dupOrder != null)
        {
            return OrderPlaceResult.Fail(
                $"Phát hiện đơn hàng trùng lặp trong vòng 60 giây (FR-024). Vui lòng kiểm tra đơn {dupOrder.MaCodeDon}.");
        }

        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead);
        try
        {
            var reservationItems = new List<StockReservationItem>();
            var orderLines = new List<ChiTietDonHang>();
            decimal subtotal = 0m;

            foreach (var item in activeItems)
            {
                var bestTon = await _inventory.PickBestWarehouseForProductAsync(item.MaSanPham, item.SoLuong);
                if (bestTon == null)
                {
                    var totalAvail = await _inventory.GetTotalAvailableAsync(item.MaSanPham);
                    return OrderPlaceResult.Fail(
                        $"Sản phẩm \"{item.SanPham.TenSanPham}\" không đủ tồn kho khả dụng tại một kho (tổng khả dụng: {totalAvail}).");
                }

                reservationItems.Add(new StockReservationItem(item.MaSanPham, bestTon.MaKho, item.SoLuong));

                var lineTotal = item.SanPham.GiaBan * item.SoLuong;
                subtotal += lineTotal;

                orderLines.Add(new ChiTietDonHang
                {
                    MaSanPham = item.MaSanPham,
                    MaKho = bestTon.MaKho,
                    SoLuong = item.SoLuong,
                    DonGia = item.SanPham.GiaBan,
                    ThanhTien = lineTotal
                });
            }

            await _inventory.ReserveStockAsync(reservationItems);

            // FR-008: Tính phí vận chuyển, thuế VAT 8% và phụ phí
            decimal shippingFee = subtotal >= 300_000m ? 0m : 20_000m;
            decimal tax = Math.Round(subtotal * 0.08m, 0, MidpointRounding.AwayFromZero);
            decimal surcharge = 0m;
            decimal grandTotal = subtotal + shippingFee + tax + surcharge;

            var now = DateTime.Now;
            var orderCode = $"DH-{now:yyyyMMdd}-{Random.Shared.Next(1000, 9999)}";

            var order = new DonHang
            {
                MaCodeDon = orderCode,
                MaKhachHang = customerId,
                TenNguoiNhan = dto.TenNguoiNhan.Trim(),
                SdtNguoiNhan = dto.SdtNguoiNhan.Trim(),
                DiaChiGiao = dto.DiaChiGiao.Trim(),
                PhuongThucTt = dto.PhuongThucTt,
                TongTienHang = subtotal,
                PhiVanChuyen = shippingFee,
                Thue = tax,
                PhuPhi = surcharge,
                TongThanhToan = grandTotal,
                TrangThaiDon = OrderStatuses.ChoXuLy,
                TrangThaiTt = PaymentStatuses.ChuaThanhToan,
                HashGioHang = cartHash,
                NgayDat = now,
                NgayCapNhat = now,
                ChiTiets = orderLines
            };

            _db.DonHangs.Add(order);
            _db.ChiTietGioHangs.RemoveRange(cart.ChiTiets);
            cart.NgayCapNhat = now;
            await _db.SaveChangesAsync();

            _db.LichSuThayDois.Add(new LichSuThayDoi
            {
                DoiTuong = AuditTargets.DonHang,
                MaDoiTuong = order.MaDonHang,
                TrangThaiCu = null,
                TrangThaiMoi = OrderStatuses.ChoXuLy,
                NoiDungThayDoi = $"Khách hàng đặt đơn {order.MaCodeDon} ({order.PhuongThucTt}) tổng {grandTotal:N0} đ",
                MaNguoiThucHien = customerId,
                ThoiGian = now
            });

            if (dto.PhuongThucTt == PaymentMethods.Cod)
            {
                _db.ThongBaos.Add(new ThongBao
                {
                    MaNguoiDung = customerId,
                    MaDonHang = order.MaDonHang,
                    TieuDe = $"Đặt hàng thành công #{order.MaCodeDon}",
                    NoiDung = $"Đơn hàng COD trị giá {grandTotal:N0} đ đã được tiếp nhận và đang chờ xác nhận.",
                    DaDoc = false,
                    NgayTao = now
                });
            }

            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            return new OrderPlaceResult
            {
                Success = true,
                Message = dto.PhuongThucTt == PaymentMethods.Cod
                    ? $"Đặt hàng thành công! Mã đơn hàng: {order.MaCodeDon}."
                    : $"Đã khởi tạo đơn hàng {order.MaCodeDon}. Vui lòng hoàn tất thanh toán trực tuyến.",
                OrderId = order.MaDonHang,
                OrderCode = order.MaCodeDon,
                RequiresOnlinePayment = dto.PhuongThucTt == PaymentMethods.TrucTuyen
            };
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            return OrderPlaceResult.Fail(ex.Message);
        }
    }

    /// <summary>
    /// UC-06 / FR-006: Khách hàng hủy đơn hàng khi còn CHO_XU_LY và chưa xuất kho.
    /// </summary>
    public async Task<ServiceResult> CancelOrderByCustomerAsync(long orderId, long customerId, string? reason)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead);
        try
        {
            var order = await _db.DonHangs
                .Include(d => d.ChiTiets)
                .Include(d => d.PhieuXuatKhos)
                .FirstOrDefaultAsync(d => d.MaDonHang == orderId && d.MaKhachHang == customerId);

            if (order == null)
                return ServiceResult.Fail("Không tìm thấy đơn hàng của bạn.");

            if (order.TrangThaiDon != OrderStatuses.ChoXuLy ||
                order.PhieuXuatKhos.Any(p => p.TrangThai == StockReceiptStatuses.DaXuat))
            {
                return ServiceResult.Fail("Đơn hàng đã được xác nhận hoặc xuất kho, không thể hủy trực tuyến (FR-006).");
            }

            await _inventory.ReleaseReservedStockAsync(
                order.ChiTiets.Select(c => new StockReservationItem(c.MaSanPham, c.MaKho, c.SoLuong)));

            var now = DateTime.Now;
            var oldStatus = order.TrangThaiDon;
            order.TrangThaiDon = OrderStatuses.DaHuy;
            order.NgayCapNhat = now;

            _db.LichSuThayDois.Add(new LichSuThayDoi
            {
                DoiTuong = AuditTargets.DonHang,
                MaDoiTuong = order.MaDonHang,
                TrangThaiCu = oldStatus,
                TrangThaiMoi = OrderStatuses.DaHuy,
                NoiDungThayDoi = $"Khách hàng hủy đơn. Lý do: {(string.IsNullOrWhiteSpace(reason) ? "Không nêu" : reason.Trim())}",
                MaNguoiThucHien = customerId,
                ThoiGian = now
            });

            await _db.SaveChangesAsync();
            await tx.CommitAsync();
            return ServiceResult.Ok($"Đã hủy đơn hàng {order.MaCodeDon} và hoàn trả giữ chỗ tồn kho.");
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            return ServiceResult.Fail($"Lỗi hủy đơn hàng: {ex.Message}");
        }
    }

    /// <summary>
    /// UC-08 / FR-004, FR-030, FR-034: Nhân viên bán hàng duyệt hoặc từ chối hàng loạt đơn hàng.
    /// </summary>
    public async Task<ServiceResult> BulkProcessOrdersAsync(List<long> orderIds, string action, long salesStaffId, string? rejectReason)
    {
        if (orderIds == null || orderIds.Count == 0)
            return ServiceResult.Fail("Vui lòng chọn ít nhất một đơn hàng.");

        bool isApprove = action.Equals("APPROVE", StringComparison.OrdinalIgnoreCase);
        bool isReject = action.Equals("REJECT", StringComparison.OrdinalIgnoreCase);
        if (!isApprove && !isReject)
            return ServiceResult.Fail("Thao tác không hợp lệ.");

        if (isReject && string.IsNullOrWhiteSpace(rejectReason))
            return ServiceResult.Fail("Vui lòng nhập lý do khi từ chối đơn hàng.");

        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead);
        try
        {
            var orders = await _db.DonHangs
                .Include(d => d.ChiTiets)
                .Include(d => d.PhieuXuatKhos)
                .Where(d => orderIds.Contains(d.MaDonHang))
                .ToListAsync();

            var now = DateTime.Now;
            int processed = 0;

            foreach (var order in orders)
            {
                if (order.TrangThaiDon != OrderStatuses.ChoXuLy)
                    continue;

                var oldStatus = order.TrangThaiDon;
                order.MaNvBanHang = salesStaffId;
                order.NgayCapNhat = now;

                if (isApprove)
                {
                    order.TrangThaiDon = OrderStatuses.DaXacNhan;

                    // Tự động tạo phiếu xuất kho CHO_XUAT theo từng kho (UC-08 / FR-041)
                    foreach (var grp in order.ChiTiets.GroupBy(c => c.MaKho))
                    {
                        var px = new PhieuXuatKho
                        {
                            MaCodePx = $"PX-{now:yyyyMMddHHmmss}-{order.MaDonHang}-{grp.Key}",
                            MaDonHang = order.MaDonHang,
                            MaKho = grp.Key,
                            TrangThai = StockReceiptStatuses.ChoXuat
                        };
                        foreach (var line in grp)
                        {
                            px.ChiTiets.Add(new ChiTietXuatKho
                            {
                                MaSanPham = line.MaSanPham,
                                SoLuongXuat = line.SoLuong
                            });
                        }
                        _db.PhieuXuatKhos.Add(px);
                    }

                    _db.LichSuThayDois.Add(new LichSuThayDoi
                    {
                        DoiTuong = AuditTargets.DonHang,
                        MaDoiTuong = order.MaDonHang,
                        TrangThaiCu = oldStatus,
                        TrangThaiMoi = OrderStatuses.DaXacNhan,
                        NoiDungThayDoi = $"NV bán hàng duyệt đơn {order.MaCodeDon} và lập yêu cầu xuất kho.",
                        MaNguoiThucHien = salesStaffId,
                        ThoiGian = now
                    });
                }
                else
                {
                    order.TrangThaiDon = OrderStatuses.TuChoi;
                    await _inventory.ReleaseReservedStockAsync(
                        order.ChiTiets.Select(c => new StockReservationItem(c.MaSanPham, c.MaKho, c.SoLuong)));

                    _db.LichSuThayDois.Add(new LichSuThayDoi
                    {
                        DoiTuong = AuditTargets.DonHang,
                        MaDoiTuong = order.MaDonHang,
                        TrangThaiCu = oldStatus,
                        TrangThaiMoi = OrderStatuses.TuChoi,
                        NoiDungThayDoi = $"NV bán hàng từ chối đơn {order.MaCodeDon}. Lý do: {rejectReason!.Trim()}",
                        MaNguoiThucHien = salesStaffId,
                        ThoiGian = now
                    });

                    _db.ThongBaos.Add(new ThongBao
                    {
                        MaNguoiDung = order.MaKhachHang,
                        MaDonHang = order.MaDonHang,
                        TieuDe = $"Đơn hàng #{order.MaCodeDon} bị từ chối",
                        NoiDung = $"Lý do: {rejectReason!.Trim()}",
                        DaDoc = false,
                        NgayTao = now
                    });
                }

                processed++;
            }

            if (processed == 0)
                return ServiceResult.Fail("Không có đơn hàng nào ở trạng thái CHỜ XỬ LÝ trong danh sách đã chọn.");

            await _db.SaveChangesAsync();
            await tx.CommitAsync();
            return ServiceResult.Ok(
                isApprove
                    ? $"Đã duyệt thành công {processed} đơn hàng và gửi yêu cầu xuất kho."
                    : $"Đã từ chối {processed} đơn hàng và hoàn trả tồn kho tạm giữ.");
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            return ServiceResult.Fail($"Lỗi xử lý hàng loạt: {ex.Message}");
        }
    }

    public async Task<ServiceResult> MoveToPackingAsync(long orderId, long salesStaffId)
    {
        var order = await _db.DonHangs.FirstOrDefaultAsync(d => d.MaDonHang == orderId);
        if (order == null) return ServiceResult.Fail("Không tìm thấy đơn hàng.");
        if (order.TrangThaiDon != OrderStatuses.DaXacNhan)
            return ServiceResult.Fail("Chỉ đơn đã xác nhận mới chuyển sang đóng gói.");

        var now = DateTime.Now;
        order.TrangThaiDon = OrderStatuses.DangDongGoi;
        order.NgayCapNhat = now;

        _db.LichSuThayDois.Add(new LichSuThayDoi
        {
            DoiTuong = AuditTargets.DonHang,
            MaDoiTuong = order.MaDonHang,
            TrangThaiCu = OrderStatuses.DaXacNhan,
            TrangThaiMoi = OrderStatuses.DangDongGoi,
            NoiDungThayDoi = $"Lập phiếu đóng gói cho đơn {order.MaCodeDon}.",
            MaNguoiThucHien = salesStaffId,
            ThoiGian = now
        });

        await _db.SaveChangesAsync();
        return ServiceResult.Ok($"Đơn {order.MaCodeDon} đã chuyển sang trạng thái Đang đóng gói.");
    }

    /// <summary>
    /// UC-10 / FR-041: Phân công nhân viên giao hàng và sinh mã vận đơn/QR.
    /// </summary>
    public async Task<ServiceResult> AssignDeliveryAsync(long orderId, long deliveryStaffId, long assignedByStaffId)
    {
        var order = await _db.DonHangs
            .Include(d => d.VanDon)
            .FirstOrDefaultAsync(d => d.MaDonHang == orderId);

        if (order == null) return ServiceResult.Fail("Không tìm thấy đơn hàng.");
        if (order.TrangThaiDon is not (OrderStatuses.DaXacNhan or OrderStatuses.DangDongGoi or OrderStatuses.DaXuatKho))
            return ServiceResult.Fail("Đơn hàng phải ở trạng thái Đã xác nhận, Đang đóng gói hoặc Đã xuất kho mới có thể phân công giao hàng.");

        var shipper = await _db.NhanViens
            .Include(n => n.NguoiDung)
                .ThenInclude(u => u.VaiTro)
            .FirstOrDefaultAsync(n => n.MaNhanVien == deliveryStaffId && n.NguoiDung.VaiTro.TenVaiTro == RoleNames.NvGiaoHang);

        if (shipper == null)
            return ServiceResult.Fail("Nhân viên giao hàng không hợp lệ.");

        if (order.VanDon != null)
            return ServiceResult.Fail($"Đơn hàng đã có vận đơn {order.VanDon.MaCodeVanDon}.");

        var now = DateTime.Now;
        bool isCodUnpaid = order.PhuongThucTt == PaymentMethods.Cod && order.TrangThaiTt != PaymentStatuses.DaThanhToan;
        var waybillCode = $"VD-{now:yyyyMMdd}-{order.MaDonHang}-{Random.Shared.Next(100, 999)}";

        var vanDon = new VanDon
        {
            MaCodeVanDon = waybillCode,
            MaDonHang = order.MaDonHang,
            MaNvGiao = deliveryStaffId,
            MaNvPhanCong = assignedByStaffId,
            TrangThaiGiao = DeliveryStatuses.ChoLayHang,
            TienThuHoCod = isCodUnpaid ? order.TongThanhToan : 0m,
            TrangThaiNopCod = isCodUnpaid ? CodRemitStatuses.ChuaNop : CodRemitStatuses.KhongApDung,
            NgayPhanCong = now
        };

        _db.VanDons.Add(vanDon);
        await _db.SaveChangesAsync();

        _db.LichSuThayDois.Add(new LichSuThayDoi
        {
            DoiTuong = AuditTargets.VanDon,
            MaDoiTuong = vanDon.MaVanDon,
            TrangThaiCu = null,
            TrangThaiMoi = DeliveryStatuses.ChoLayHang,
            NoiDungThayDoi = $"Phân công vận đơn {waybillCode} (đơn {order.MaCodeDon}) cho NV giao hàng {shipper.NguoiDung.HoTen}",
            MaNguoiThucHien = assignedByStaffId,
            ThoiGian = now
        });

        await _db.SaveChangesAsync();
        return ServiceResult.Ok($"Đã phân công giao hàng thành công. Mã vận đơn: {waybillCode}.", vanDon.MaVanDon);
    }

    public async Task<HoaDon> EnsureInvoiceCreatedAsync(DonHang order)
    {
        var existing = await _db.HoaDons.FirstOrDefaultAsync(h => h.MaDonHang == order.MaDonHang);
        if (existing != null) return existing;

        var now = DateTime.Now;
        var invoice = new HoaDon
        {
            SoHoaDon = $"HD-{now:yyyyMMdd}-{order.MaDonHang:D4}",
            MaDonHang = order.MaDonHang,
            MaKhachHang = order.MaKhachHang,
            TongCong = order.TongThanhToan,
            NgayXuatHd = now
        };
        _db.HoaDons.Add(invoice);

        var customer = await _db.KhachHangs.FirstOrDefaultAsync(k => k.MaKhachHang == order.MaKhachHang);
        if (customer != null)
        {
            customer.TongChiTieu += order.TongThanhToan;
        }

        await _db.SaveChangesAsync();
        return invoice;
    }
}

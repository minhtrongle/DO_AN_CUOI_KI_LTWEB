using StationeryStore.Web.Models.Entities;

namespace StationeryStore.Web.Models.ViewModels;

public class LoginViewModel
{
    public string Identifier { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string? ReturnUrl { get; set; }
}

public class RegisterViewModel
{
    public string HoTen { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? SoDienThoai { get; set; }
    public string Password { get; set; } = string.Empty;
    public string ConfirmPassword { get; set; } = string.Empty;
    public string? DiaChiMacDinh { get; set; }
}

public class StorefrontViewModel
{
    public string? Search { get; set; }
    public int? CategoryId { get; set; }
    public decimal? MaxPrice { get; set; }
    public string? Sort { get; set; }
    public List<DanhMuc> Categories { get; set; } = new();
    public List<ProductCardViewModel> Products { get; set; } = new();
}

public class ProductCardViewModel
{
    public SanPham Product { get; set; } = null!;
    public int AvailableQty { get; set; }
}

public class ProductDetailViewModel
{
    public SanPham Product { get; set; } = null!;
    public List<TonKho> WarehouseStocks { get; set; } = new();
    public int TotalAvailable => WarehouseStocks.Sum(t => t.SoLuongKhaDung);
}

public class CartViewModel
{
    public List<CartLineViewModel> Items { get; set; } = new();
    public decimal Subtotal => Items.Sum(i => i.LineTotal);
    public decimal ShippingFee => Items.Count == 0 ? 0m : (Subtotal >= 300_000m ? 0m : 20_000m);
    public decimal Tax => Math.Round(Subtotal * 0.08m, 0, MidpointRounding.AwayFromZero);
    public decimal GrandTotal => Subtotal + ShippingFee + Tax;
}

public class CartLineViewModel
{
    public long ItemId { get; set; }
    public long ProductId { get; set; }
    public string ProductCode { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
    public int AvailableStock { get; set; }
    public decimal LineTotal => UnitPrice * Quantity;
}

public class CheckoutViewModel
{
    public CartViewModel Cart { get; set; } = new();
    public string TenNguoiNhan { get; set; } = string.Empty;
    public string SdtNguoiNhan { get; set; } = string.Empty;
    public string DiaChiGiao { get; set; } = string.Empty;
    public string PhuongThucTt { get; set; } = PaymentMethods.Cod;
}

public class MockPaymentViewModel
{
    public long TransactionId { get; set; }
    public long OrderId { get; set; }
    public string OrderCode { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string CustomerName { get; set; } = string.Empty;
}

public class SalesOrderListViewModel
{
    public string? Search { get; set; }
    public string? Status { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public List<DonHang> Orders { get; set; } = new();
    public List<NhanVien> DeliveryStaffs { get; set; } = new();
}

public class WarehouseDashboardViewModel
{
    public int? KhoId { get; set; }
    public string? Search { get; set; }
    public List<KhoHang> Warehouses { get; set; } = new();
    public List<TonKho> Stocks { get; set; } = new();
    public List<LichSuThayDoi> RecentLogs { get; set; } = new();
    public int PendingExportCount { get; set; }
}

public class WarehouseImportViewModel
{
    public List<PhieuNhapKho> Receipts { get; set; } = new();
    public List<KhoHang> Warehouses { get; set; } = new();
    public List<NhaCungCap> Suppliers { get; set; } = new();
    public List<SanPham> Products { get; set; } = new();
}

public class WarehouseAdjustmentViewModel
{
    public List<PhieuDieuChinhKho> Adjustments { get; set; } = new();
    public List<KhoHang> Warehouses { get; set; } = new();
    public List<SanPham> Products { get; set; } = new();
}

public class AdminDashboardViewModel
{
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
    public decimal TotalRevenue { get; set; }
    public int TotalOrders { get; set; }
    public int CompletedOrders { get; set; }
    public int PendingOrders { get; set; }
    public int LowStockCount { get; set; }
    public decimal PendingCodAmount { get; set; }

    public List<DailyRevenuePoint> RevenueSeries { get; set; } = new();
    public List<StatusCountPoint> StatusBreakdown { get; set; } = new();
    public List<TopProductPoint> TopProducts { get; set; } = new();
    public List<TonKho> LowStockItems { get; set; } = new();
    public List<VanDon> PendingCodWaybills { get; set; } = new();
}

public class DailyRevenuePoint
{
    public string Label { get; set; } = string.Empty;
    public decimal Revenue { get; set; }
    public int OrderCount { get; set; }
}

public class StatusCountPoint
{
    public string Status { get; set; } = string.Empty;
    public int Count { get; set; }
}

public class TopProductPoint
{
    public string ProductName { get; set; } = string.Empty;
    public int TotalQty { get; set; }
    public decimal TotalRevenue { get; set; }
}

public class RbacMatrixViewModel
{
    public List<VaiTro> Roles { get; set; } = new();
    public List<Quyen> Permissions { get; set; } = new();
    public HashSet<(int RoleId, int PermId)> AssignedPairs { get; set; } = new();
}

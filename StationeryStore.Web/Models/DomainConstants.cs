namespace StationeryStore.Web.Models;

public static class RoleNames
{
    public const string KhachHang = "KHACH_HANG";
    public const string NvBanHang = "NV_BAN_HANG";
    public const string NvKho = "NV_KHO";
    public const string NvGiaoHang = "NV_GIAO_HANG";
    public const string QuanLy = "QUAN_LY";
}

public static class PermissionCodes
{
    public const string OrderView = "ORDER_VIEW";
    public const string OrderApprove = "ORDER_APPROVE";
    public const string OrderPrint = "ORDER_PRINT";
    public const string OrderAssignDelivery = "ORDER_ASSIGN_DELIVERY";

    public const string StockView = "STOCK_VIEW";
    public const string StockImport = "STOCK_IMPORT";
    public const string StockExport = "STOCK_EXPORT";
    public const string StockAdjust = "STOCK_ADJUST";

    public const string DeliveryViewAssigned = "DELIVERY_VIEW_ASSIGNED";
    public const string DeliveryUpdateStatus = "DELIVERY_UPDATE_STATUS";
    public const string DeliveryCodReconcile = "DELIVERY_COD_RECONCILE";

    public const string CatalogManage = "CATALOG_MANAGE";
    public const string UserManage = "USER_MANAGE";
    public const string RbacManage = "RBAC_MANAGE";
    public const string CustomerManage = "CUSTOMER_MANAGE";
    public const string ReportView = "REPORT_VIEW";
    public const string AuditView = "AUDIT_VIEW";
}

public static class UserStatuses
{
    public const string HoatDong = "HOAT_DONG";
    public const string Khoa = "KHOA";
    public const string DaXoa = "DA_XOA";
}

public static class AuthProviders
{
    public const string Email = "EMAIL";
    public const string Phone = "PHONE";
    public const string Google = "GOOGLE";
    public const string Facebook = "FACEBOOK";
}

public static class OrderStatuses
{
    public const string ChoXuLy = "CHO_XU_LY";
    public const string DaXacNhan = "DA_XAC_NHAN";
    public const string DangDongGoi = "DANG_DONG_GOI";
    public const string DaXuatKho = "DA_XUAT_KHO";
    public const string DangGiao = "DANG_GIAO";
    public const string DaGiao = "DA_GIAO";
    public const string GiaoThatBai = "GIAO_THAT_BAI";
    public const string DaHuy = "DA_HUY";
    public const string TuChoi = "TU_CHOI";

    public static string ToDisplayName(string status) => status switch
    {
        ChoXuLy => "Chờ xử lý",
        DaXacNhan => "Đã xác nhận",
        DangDongGoi => "Đang đóng gói",
        DaXuatKho => "Đã xuất kho",
        DangGiao => "Đang giao",
        DaGiao => "Đã giao",
        GiaoThatBai => "Giao thất bại",
        DaHuy => "Đã hủy",
        TuChoi => "Từ chối",
        _ => status
    };

    public static string ToBadgeClass(string status) => status switch
    {
        ChoXuLy => "bg-warning text-dark",
        DaXacNhan => "bg-info text-dark",
        DangDongGoi => "bg-primary",
        DaXuatKho => "bg-indigo text-white",
        DangGiao => "bg-primary",
        DaGiao => "bg-success",
        GiaoThatBai => "bg-danger",
        DaHuy => "bg-secondary",
        TuChoi => "bg-danger",
        _ => "bg-secondary"
    };
}

public static class PaymentMethods
{
    public const string Cod = "COD";
    public const string TrucTuyen = "TRUC_TUYEN";
    public const string CongGiaLap = "CONG_GIA_LAP";
}

public static class PaymentStatuses
{
    public const string ChuaThanhToan = "CHUA_THANH_TOAN";
    public const string DaThanhToan = "DA_THANH_TOAN";
    public const string ThatBai = "THAT_BAI";
    public const string KhoiTao = "KHOI_TAO";
    public const string ThanhCong = "THANH_CONG";
}

public static class DeliveryStatuses
{
    public const string ChoLayHang = "CHO_LAY_HANG";
    public const string DangGiao = "DANG_GIAO";
    public const string GiaoThanhCong = "GIAO_THANH_CONG";
    public const string GiaoThatBai = "GIAO_THAT_BAI";

    public static string ToDisplayName(string status) => status switch
    {
        ChoLayHang => "Chờ lấy hàng",
        DangGiao => "Đang giao",
        GiaoThanhCong => "Giao thành công",
        GiaoThatBai => "Giao thất bại",
        _ => status
    };
}

public static class CodRemitStatuses
{
    public const string KhongApDung = "KHONG_AP_DUNG";
    public const string ChuaNop = "CHUA_NOP";
    public const string DaNop = "DA_NOP";
}

public static class StockReceiptStatuses
{
    public const string Nhap = "NHAP";
    public const string DaXacNhan = "DA_XAC_NHAN";
    public const string Huy = "HUY";

    public const string ChoXuat = "CHO_XUAT";
    public const string DaXuat = "DA_XUAT";
}

public static class AdjustmentTypes
{
    public const string HuHong = "HU_HONG";
    public const string Loi = "LOI";
    public const string HetHan = "HET_HAN";
    public const string KiemKe = "KIEM_KE";
}

public static class AuditTargets
{
    public const string DonHang = "DON_HANG";
    public const string VanDon = "VAN_DON";
    public const string TonKho = "TON_KHO";
}

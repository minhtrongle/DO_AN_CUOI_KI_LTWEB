using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace StationeryStore.Web.Models.Entities;

[Table("gio_hang")]
public class GioHang
{
    [Key]
    [Column("ma_gio_hang")]
    public long MaGioHang { get; set; }

    [Column("ma_khach_hang")]
    public long MaKhachHang { get; set; }
    public KhachHang KhachHang { get; set; } = null!;

    [Column("ngay_cap_nhat")]
    public DateTime NgayCapNhat { get; set; } = DateTime.Now;

    public ICollection<ChiTietGioHang> ChiTiets { get; set; } = new List<ChiTietGioHang>();
}

[Table("chi_tiet_gio_hang")]
public class ChiTietGioHang
{
    [Key]
    [Column("ma_ct_gh")]
    public long MaCtGh { get; set; }

    [Column("ma_gio_hang")]
    public long MaGioHang { get; set; }
    public GioHang GioHang { get; set; } = null!;

    [Column("ma_san_pham")]
    public long MaSanPham { get; set; }
    public SanPham SanPham { get; set; } = null!;

    [Column("so_luong")]
    public int SoLuong { get; set; }
}

[Table("don_hang")]
public class DonHang
{
    [Key]
    [Column("ma_don_hang")]
    public long MaDonHang { get; set; }

    [Required, MaxLength(40)]
    [Column("ma_code_don")]
    public string MaCodeDon { get; set; } = string.Empty;

    [Column("ma_khach_hang")]
    public long MaKhachHang { get; set; }
    public KhachHang KhachHang { get; set; } = null!;

    [Column("ma_nv_ban_hang")]
    public long? MaNvBanHang { get; set; }
    public NhanVien? NhanVienBanHang { get; set; }

    [Required, MaxLength(120)]
    [Column("ten_nguoi_nhan")]
    public string TenNguoiNhan { get; set; } = string.Empty;

    [Required, MaxLength(20)]
    [Column("sdt_nguoi_nhan")]
    public string SdtNguoiNhan { get; set; } = string.Empty;

    [Required, MaxLength(255)]
    [Column("dia_chi_giao")]
    public string DiaChiGiao { get; set; } = string.Empty;

    [Required, MaxLength(20)]
    [Column("phuong_thuc_tt")]
    public string PhuongThucTt { get; set; } = PaymentMethods.Cod;

    [Column("tong_tien_hang", TypeName = "decimal(15,2)")]
    public decimal TongTienHang { get; set; }

    [Column("phi_van_chuyen", TypeName = "decimal(12,2)")]
    public decimal PhiVanChuyen { get; set; }

    [Column("thue", TypeName = "decimal(12,2)")]
    public decimal Thue { get; set; }

    [Column("phu_phi", TypeName = "decimal(12,2)")]
    public decimal PhuPhi { get; set; }

    [Column("tong_thanh_toan", TypeName = "decimal(15,2)")]
    public decimal TongThanhToan { get; set; }

    [Required, MaxLength(25)]
    [Column("trang_thai_don")]
    public string TrangThaiDon { get; set; } = OrderStatuses.ChoXuLy;

    [Required, MaxLength(25)]
    [Column("trang_thai_tt")]
    public string TrangThaiTt { get; set; } = PaymentStatuses.ChuaThanhToan;

    [Required, MaxLength(64)]
    [Column("hash_gio_hang")]
    public string HashGioHang { get; set; } = string.Empty;

    [Column("ngay_dat")]
    public DateTime NgayDat { get; set; } = DateTime.Now;

    [Column("ngay_cap_nhat")]
    public DateTime NgayCapNhat { get; set; } = DateTime.Now;

    public ICollection<ChiTietDonHang> ChiTiets { get; set; } = new List<ChiTietDonHang>();
    public ICollection<GiaoDichThanhToan> GiaoDichThanhToans { get; set; } = new List<GiaoDichThanhToan>();
    public ICollection<PhieuXuatKho> PhieuXuatKhos { get; set; } = new List<PhieuXuatKho>();
    public HoaDon? HoaDon { get; set; }
    public VanDon? VanDon { get; set; }

    [NotMapped]
    public bool CoTheHuy =>
        TrangThaiDon == OrderStatuses.ChoXuLy &&
        !PhieuXuatKhos.Any(p => p.TrangThai == StockReceiptStatuses.DaXuat);
}

[Table("chi_tiet_don_hang")]
public class ChiTietDonHang
{
    [Key]
    [Column("ma_ct_don")]
    public long MaCtDon { get; set; }

    [Column("ma_don_hang")]
    public long MaDonHang { get; set; }
    public DonHang DonHang { get; set; } = null!;

    [Column("ma_san_pham")]
    public long MaSanPham { get; set; }
    public SanPham SanPham { get; set; } = null!;

    [Column("ma_kho")]
    public int MaKho { get; set; }
    public KhoHang KhoHang { get; set; } = null!;

    [Column("so_luong")]
    public int SoLuong { get; set; }

    [Column("don_gia", TypeName = "decimal(12,2)")]
    public decimal DonGia { get; set; }

    [Column("thanh_tien", TypeName = "decimal(15,2)")]
    public decimal ThanhTien { get; set; }
}

[Table("giao_dich_thanh_toan")]
public class GiaoDichThanhToan
{
    [Key]
    [Column("ma_giao_dich")]
    public long MaGiaoDich { get; set; }

    [Column("ma_don_hang")]
    public long MaDonHang { get; set; }
    public DonHang DonHang { get; set; } = null!;

    [Required, MaxLength(25)]
    [Column("phuong_thuc")]
    public string PhuongThuc { get; set; } = PaymentMethods.CongGiaLap;

    [MaxLength(100)]
    [Column("ma_gd_cong_tt")]
    public string? MaGdCongTt { get; set; }

    [Column("so_tien", TypeName = "decimal(15,2)")]
    public decimal SoTien { get; set; }

    [Required, MaxLength(20)]
    [Column("trang_thai")]
    public string TrangThai { get; set; } = PaymentStatuses.KhoiTao;

    [MaxLength(255)]
    [Column("thong_diep_phan_hoi")]
    public string? ThongDiepPhanHoi { get; set; }

    [Column("thoi_gian_gd")]
    public DateTime ThoiGianGd { get; set; } = DateTime.Now;
}

[Table("hoa_don")]
public class HoaDon
{
    [Key]
    [Column("ma_hoa_don")]
    public long MaHoaDon { get; set; }

    [Required, MaxLength(40)]
    [Column("so_hoa_don")]
    public string SoHoaDon { get; set; } = string.Empty;

    [Column("ma_don_hang")]
    public long MaDonHang { get; set; }
    public DonHang DonHang { get; set; } = null!;

    [Column("ma_khach_hang")]
    public long MaKhachHang { get; set; }
    public KhachHang KhachHang { get; set; } = null!;

    [Column("tong_cong", TypeName = "decimal(15,2)")]
    public decimal TongCong { get; set; }

    [Column("ngay_xuat_hd")]
    public DateTime NgayXuatHd { get; set; } = DateTime.Now;
}

[Table("van_don")]
public class VanDon
{
    [Key]
    [Column("ma_van_don")]
    public long MaVanDon { get; set; }

    [Required, MaxLength(50)]
    [Column("ma_code_van_don")]
    public string MaCodeVanDon { get; set; } = string.Empty;

    [Column("ma_don_hang")]
    public long MaDonHang { get; set; }
    public DonHang DonHang { get; set; } = null!;

    [Column("ma_nv_giao")]
    public long MaNvGiao { get; set; }
    public NhanVien NhanVienGiao { get; set; } = null!;

    [Column("ma_nv_phan_cong")]
    public long MaNvPhanCong { get; set; }
    public NhanVien NhanVienPhanCong { get; set; } = null!;

    [Required, MaxLength(25)]
    [Column("trang_thai_giao")]
    public string TrangThaiGiao { get; set; } = DeliveryStatuses.ChoLayHang;

    [Column("tien_thu_ho_cod", TypeName = "decimal(15,2)")]
    public decimal TienThuHoCod { get; set; }

    [Required, MaxLength(20)]
    [Column("trang_thai_nop_cod")]
    public string TrangThaiNopCod { get; set; } = CodRemitStatuses.KhongApDung;

    [MaxLength(255)]
    [Column("ghi_chu")]
    public string? GhiChu { get; set; }

    [Column("ngay_phan_cong")]
    public DateTime NgayPhanCong { get; set; } = DateTime.Now;

    [Column("ngay_hoan_tat")]
    public DateTime? NgayHoanTat { get; set; }
}

[Table("lich_su_thay_doi")]
public class LichSuThayDoi
{
    [Key]
    [Column("ma_nhat_ky")]
    public long MaNhatKy { get; set; }

    [Required, MaxLength(30)]
    [Column("doi_tuong")]
    public string DoiTuong { get; set; } = string.Empty;

    [Column("ma_doi_tuong")]
    public long MaDoiTuong { get; set; }

    [MaxLength(30)]
    [Column("trang_thai_cu")]
    public string? TrangThaiCu { get; set; }

    [Required, MaxLength(30)]
    [Column("trang_thai_moi")]
    public string TrangThaiMoi { get; set; } = string.Empty;

    [Required, MaxLength(500)]
    [Column("noi_dung_thay_doi")]
    public string NoiDungThayDoi { get; set; } = string.Empty;

    [Column("ma_nguoi_thuc_hien")]
    public long MaNguoiThucHien { get; set; }
    public NguoiDung NguoiThucHien { get; set; } = null!;

    [Column("thoi_gian")]
    public DateTime ThoiGian { get; set; } = DateTime.Now;
}

[Table("thong_bao")]
public class ThongBao
{
    [Key]
    [Column("ma_thong_bao")]
    public long MaThongBao { get; set; }

    [Column("ma_nguoi_dung")]
    public long MaNguoiDung { get; set; }
    public NguoiDung NguoiDung { get; set; } = null!;

    [Column("ma_don_hang")]
    public long? MaDonHang { get; set; }
    public DonHang? DonHang { get; set; }

    [Required, MaxLength(150)]
    [Column("tieu_de")]
    public string TieuDe { get; set; } = string.Empty;

    [Required, MaxLength(500)]
    [Column("noi_dung")]
    public string NoiDung { get; set; } = string.Empty;

    [Column("da_doc")]
    public bool DaDoc { get; set; }

    [Column("ngay_tao")]
    public DateTime NgayTao { get; set; } = DateTime.Now;
}

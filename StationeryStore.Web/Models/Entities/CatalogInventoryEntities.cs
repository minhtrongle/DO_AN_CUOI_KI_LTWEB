using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace StationeryStore.Web.Models.Entities;

[Table("danh_muc")]
public class DanhMuc
{
    [Key]
    [Column("ma_danh_muc")]
    public int MaDanhMuc { get; set; }

    [Required, MaxLength(30)]
    [Column("ma_code_dm")]
    public string MaCodeDm { get; set; } = string.Empty;

    [Required, MaxLength(120)]
    [Column("ten_danh_muc")]
    public string TenDanhMuc { get; set; } = string.Empty;

    [Column("danh_muc_cha_id")]
    public int? DanhMucChaId { get; set; }
    public DanhMuc? DanhMucCha { get; set; }

    [Column("mo_ta")]
    public string? MoTa { get; set; }

    [Required, MaxLength(20)]
    [Column("trang_thai")]
    public string TrangThai { get; set; } = "DANG_SU_DUNG";

    public ICollection<DanhMuc> DanhMucCons { get; set; } = new List<DanhMuc>();
    public ICollection<SanPham> SanPhams { get; set; } = new List<SanPham>();
}

[Table("nha_san_xuat")]
public class NhaSanXuat
{
    [Key]
    [Column("ma_nsx")]
    public int MaNsx { get; set; }

    [Required, MaxLength(150)]
    [Column("ten_nsx")]
    public string TenNsx { get; set; } = string.Empty;

    [MaxLength(80)]
    [Column("quoc_gia")]
    public string? QuocGia { get; set; }

    public ICollection<SanPham> SanPhams { get; set; } = new List<SanPham>();
}

[Table("nha_cung_cap")]
public class NhaCungCap
{
    [Key]
    [Column("ma_ncc")]
    public int MaNcc { get; set; }

    [Required, MaxLength(150)]
    [Column("ten_ncc")]
    public string TenNcc { get; set; } = string.Empty;

    [MaxLength(20)]
    [Column("so_dien_thoai")]
    public string? SoDienThoai { get; set; }

    [MaxLength(150)]
    [Column("email")]
    public string? Email { get; set; }

    [MaxLength(255)]
    [Column("dia_chi")]
    public string? DiaChi { get; set; }

    public ICollection<SanPham> SanPhams { get; set; } = new List<SanPham>();
}

[Table("kho_hang")]
public class KhoHang
{
    [Key]
    [Column("ma_kho")]
    public int MaKho { get; set; }

    [Required, MaxLength(120)]
    [Column("ten_kho")]
    public string TenKho { get; set; } = string.Empty;

    [Required, MaxLength(255)]
    [Column("dia_chi")]
    public string DiaChi { get; set; } = string.Empty;

    [Required, MaxLength(20)]
    [Column("trang_thai")]
    public string TrangThai { get; set; } = "HOAT_DONG";

    public ICollection<TonKho> TonKhos { get; set; } = new List<TonKho>();
}

[Table("san_pham")]
public class SanPham
{
    [Key]
    [Column("ma_san_pham")]
    public long MaSanPham { get; set; }

    [Required, MaxLength(40)]
    [Column("ma_code_sp")]
    public string MaCodeSp { get; set; } = string.Empty;

    [Required, MaxLength(200)]
    [Column("ten_san_pham")]
    public string TenSanPham { get; set; } = string.Empty;

    [Column("ma_danh_muc")]
    public int MaDanhMuc { get; set; }
    public DanhMuc DanhMuc { get; set; } = null!;

    [Column("ma_nsx")]
    public int MaNsx { get; set; }
    public NhaSanXuat NhaSanXuat { get; set; } = null!;

    [Column("ma_ncc")]
    public int MaNcc { get; set; }
    public NhaCungCap NhaCungCap { get; set; } = null!;

    [Column("mo_ta")]
    public string? MoTa { get; set; }

    [Required, MaxLength(30)]
    [Column("don_vi_tinh")]
    public string DonViTinh { get; set; } = string.Empty;

    [Column("gia_ban", TypeName = "decimal(12,2)")]
    public decimal GiaBan { get; set; }

    [MaxLength(500)]
    [Column("hinh_anh_url")]
    public string? HinhAnhUrl { get; set; }

    [Required, MaxLength(25)]
    [Column("trang_thai")]
    public string TrangThai { get; set; } = "DANG_KINH_DOANH";

    [Column("ngay_tao")]
    public DateTime NgayTao { get; set; } = DateTime.Now;

    [Column("ngay_cap_nhat")]
    public DateTime NgayCapNhat { get; set; } = DateTime.Now;

    public ICollection<TonKho> TonKhos { get; set; } = new List<TonKho>();
}

[Table("ton_kho")]
public class TonKho
{
    [Key]
    [Column("ma_ton_kho")]
    public long MaTonKho { get; set; }

    [Column("ma_san_pham")]
    public long MaSanPham { get; set; }
    public SanPham SanPham { get; set; } = null!;

    [Column("ma_kho")]
    public int MaKho { get; set; }
    public KhoHang KhoHang { get; set; } = null!;

    [Column("so_luong_ton")]
    public int SoLuongTon { get; set; }

    [Column("so_luong_tam_giu")]
    public int SoLuongTamGiu { get; set; }

    [Column("ngay_cap_nhat")]
    public DateTime NgayCapNhat { get; set; } = DateTime.Now;

    [NotMapped]
    public int SoLuongKhaDung => Math.Max(0, SoLuongTon - SoLuongTamGiu);
}

[Table("phieu_nhap_kho")]
public class PhieuNhapKho
{
    [Key]
    [Column("ma_phieu_nhap")]
    public long MaPhieuNhap { get; set; }

    [Required, MaxLength(40)]
    [Column("ma_code_pn")]
    public string MaCodePn { get; set; } = string.Empty;

    [Column("ma_kho")]
    public int MaKho { get; set; }
    public KhoHang KhoHang { get; set; } = null!;

    [Column("ma_ncc")]
    public int MaNcc { get; set; }
    public NhaCungCap NhaCungCap { get; set; } = null!;

    [Column("ma_nv_kho")]
    public long MaNvKho { get; set; }
    public NhanVien NhanVienKho { get; set; } = null!;

    [Required, MaxLength(20)]
    [Column("trang_thai")]
    public string TrangThai { get; set; } = StockReceiptStatuses.Nhap;

    [Column("ngay_nhap")]
    public DateTime NgayNhap { get; set; } = DateTime.Now;

    [Column("ngay_xac_nhan")]
    public DateTime? NgayXacNhan { get; set; }

    public ICollection<ChiTietNhapKho> ChiTiets { get; set; } = new List<ChiTietNhapKho>();
}

[Table("chi_tiet_nhap_kho")]
public class ChiTietNhapKho
{
    [Key]
    [Column("ma_ct_nhap")]
    public long MaCtNhap { get; set; }

    [Column("ma_phieu_nhap")]
    public long MaPhieuNhap { get; set; }
    public PhieuNhapKho PhieuNhapKho { get; set; } = null!;

    [Column("ma_san_pham")]
    public long MaSanPham { get; set; }
    public SanPham SanPham { get; set; } = null!;

    [Column("so_luong_du_kien")]
    public int SoLuongDuKien { get; set; }

    [Column("so_luong_thuc_te")]
    public int SoLuongThucTe { get; set; }

    [Column("don_gia_nhap", TypeName = "decimal(12,2)")]
    public decimal DonGiaNhap { get; set; }
}

[Table("phieu_xuat_kho")]
public class PhieuXuatKho
{
    [Key]
    [Column("ma_phieu_xuat")]
    public long MaPhieuXuat { get; set; }

    [Required, MaxLength(40)]
    [Column("ma_code_px")]
    public string MaCodePx { get; set; } = string.Empty;

    [Column("ma_don_hang")]
    public long MaDonHang { get; set; }
    public DonHang DonHang { get; set; } = null!;

    [Column("ma_kho")]
    public int MaKho { get; set; }
    public KhoHang KhoHang { get; set; } = null!;

    [Column("ma_nv_kho")]
    public long? MaNvKho { get; set; }
    public NhanVien? NhanVienKho { get; set; }

    [Required, MaxLength(20)]
    [Column("trang_thai")]
    public string TrangThai { get; set; } = StockReceiptStatuses.ChoXuat;

    [Column("ngay_xuat")]
    public DateTime? NgayXuat { get; set; }

    public ICollection<ChiTietXuatKho> ChiTiets { get; set; } = new List<ChiTietXuatKho>();
}

[Table("chi_tiet_xuat_kho")]
public class ChiTietXuatKho
{
    [Key]
    [Column("ma_ct_xuat")]
    public long MaCtXuat { get; set; }

    [Column("ma_phieu_xuat")]
    public long MaPhieuXuat { get; set; }
    public PhieuXuatKho PhieuXuatKho { get; set; } = null!;

    [Column("ma_san_pham")]
    public long MaSanPham { get; set; }
    public SanPham SanPham { get; set; } = null!;

    [Column("so_luong_xuat")]
    public int SoLuongXuat { get; set; }
}

[Table("phieu_dieu_chinh_kho")]
public class PhieuDieuChinhKho
{
    [Key]
    [Column("ma_dieu_chinh")]
    public long MaDieuChinh { get; set; }

    [Column("ma_kho")]
    public int MaKho { get; set; }
    public KhoHang KhoHang { get; set; } = null!;

    [Column("ma_san_pham")]
    public long MaSanPham { get; set; }
    public SanPham SanPham { get; set; } = null!;

    [Column("ma_nv_kho")]
    public long MaNvKho { get; set; }
    public NhanVien NhanVienKho { get; set; } = null!;

    [Required, MaxLength(20)]
    [Column("loai_dieu_chinh")]
    public string LoaiDieuChinh { get; set; } = AdjustmentTypes.HuHong;

    [Column("so_luong")]
    public int SoLuong { get; set; }

    [Required, MaxLength(255)]
    [Column("ly_do")]
    public string LyDo { get; set; } = string.Empty;

    [Column("ngay_tao")]
    public DateTime NgayTao { get; set; } = DateTime.Now;
}

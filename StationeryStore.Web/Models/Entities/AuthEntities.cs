using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace StationeryStore.Web.Models.Entities;

[Table("vai_tro")]
public class VaiTro
{
    [Key]
    [Column("ma_vai_tro")]
    public int MaVaiTro { get; set; }

    [Required, MaxLength(50)]
    [Column("ten_vai_tro")]
    public string TenVaiTro { get; set; } = string.Empty;

    [MaxLength(255)]
    [Column("mo_ta")]
    public string? MoTa { get; set; }

    public ICollection<VaiTroQuyen> VaiTroQuyens { get; set; } = new List<VaiTroQuyen>();
    public ICollection<NguoiDung> NguoiDungs { get; set; } = new List<NguoiDung>();
}

[Table("quyen")]
public class Quyen
{
    [Key]
    [Column("ma_quyen")]
    public int MaQuyen { get; set; }

    [Required, MaxLength(80)]
    [Column("ma_code_quyen")]
    public string MaCodeQuyen { get; set; } = string.Empty;

    [Required, MaxLength(150)]
    [Column("ten_quyen")]
    public string TenQuyen { get; set; } = string.Empty;

    public ICollection<VaiTroQuyen> VaiTroQuyens { get; set; } = new List<VaiTroQuyen>();
}

[Table("vai_tro_quyen")]
public class VaiTroQuyen
{
    [Column("ma_vai_tro")]
    public int MaVaiTro { get; set; }
    public VaiTro VaiTro { get; set; } = null!;

    [Column("ma_quyen")]
    public int MaQuyen { get; set; }
    public Quyen Quyen { get; set; } = null!;
}

[Table("nguoi_dung")]
public class NguoiDung
{
    [Key]
    [Column("ma_nguoi_dung")]
    public long MaNguoiDung { get; set; }

    [Column("ma_vai_tro")]
    public int MaVaiTro { get; set; }
    public VaiTro VaiTro { get; set; } = null!;

    [Required, MaxLength(120)]
    [Column("ho_ten")]
    public string HoTen { get; set; } = string.Empty;

    [MaxLength(150)]
    [Column("email")]
    public string? Email { get; set; }

    [MaxLength(20)]
    [Column("so_dien_thoai")]
    public string? SoDienThoai { get; set; }

    [MaxLength(255)]
    [Column("mat_khau_bam")]
    public string? MatKhauBam { get; set; }

    [Required, MaxLength(20)]
    [Column("trang_thai")]
    public string TrangThai { get; set; } = UserStatuses.HoatDong;

    [Column("ngay_tao")]
    public DateTime NgayTao { get; set; } = DateTime.Now;

    [Column("ngay_cap_nhat")]
    public DateTime NgayCapNhat { get; set; } = DateTime.Now;

    public KhachHang? KhachHang { get; set; }
    public NhanVien? NhanVien { get; set; }
    public ICollection<LienKetDangNhap> LienKetDangNhaps { get; set; } = new List<LienKetDangNhap>();
    public ICollection<ThongBao> ThongBaos { get; set; } = new List<ThongBao>();
}

[Table("lien_ket_dang_nhap")]
public class LienKetDangNhap
{
    [Key]
    [Column("ma_lien_ket")]
    public long MaLienKet { get; set; }

    [Column("ma_nguoi_dung")]
    public long MaNguoiDung { get; set; }
    public NguoiDung NguoiDung { get; set; } = null!;

    [Required, MaxLength(30)]
    [Column("nha_cung_cap_auth")]
    public string NhaCungCapAuth { get; set; } = string.Empty;

    [Required, MaxLength(150)]
    [Column("provider_user_id")]
    public string ProviderUserId { get; set; } = string.Empty;

    [Column("da_xac_thuc")]
    public bool DaXacThuc { get; set; }

    [Column("ngay_lien_ket")]
    public DateTime NgayLienKet { get; set; } = DateTime.Now;
}

[Table("khach_hang")]
public class KhachHang
{
    [Key]
    [Column("ma_khach_hang")]
    public long MaKhachHang { get; set; }
    public NguoiDung NguoiDung { get; set; } = null!;

    [MaxLength(255)]
    [Column("dia_chi_mac_dinh")]
    public string? DiaChiMacDinh { get; set; }

    [Column("tong_chi_tieu", TypeName = "decimal(15,2)")]
    public decimal TongChiTieu { get; set; }

    public GioHang? GioHang { get; set; }
    public ICollection<DonHang> DonHangs { get; set; } = new List<DonHang>();
    public ICollection<HoaDon> HoaDons { get; set; } = new List<HoaDon>();
}

[Table("nhan_vien")]
public class NhanVien
{
    [Key]
    [Column("ma_nhan_vien")]
    public long MaNhanVien { get; set; }
    public NguoiDung NguoiDung { get; set; } = null!;

    [Required, MaxLength(30)]
    [Column("ma_code_nv")]
    public string MaCodeNv { get; set; } = string.Empty;

    [Required, MaxLength(80)]
    [Column("chuc_vu")]
    public string ChucVu { get; set; } = string.Empty;

    [Column("ngay_vao_lam", TypeName = "date")]
    public DateTime NgayVaoLam { get; set; } = DateTime.Today;
}

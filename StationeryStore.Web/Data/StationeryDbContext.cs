using Microsoft.EntityFrameworkCore;
using StationeryStore.Web.Models.Entities;

namespace StationeryStore.Web.Data;

public class StationeryDbContext : DbContext
{
    public StationeryDbContext(DbContextOptions<StationeryDbContext> options) : base(options)
    {
    }

    public DbSet<VaiTro> VaiTros => Set<VaiTro>();
    public DbSet<Quyen> Quyens => Set<Quyen>();
    public DbSet<VaiTroQuyen> VaiTroQuyens => Set<VaiTroQuyen>();
    public DbSet<NguoiDung> NguoiDungs => Set<NguoiDung>();
    public DbSet<LienKetDangNhap> LienKetDangNhaps => Set<LienKetDangNhap>();
    public DbSet<KhachHang> KhachHangs => Set<KhachHang>();
    public DbSet<NhanVien> NhanViens => Set<NhanVien>();

    public DbSet<DanhMuc> DanhMucs => Set<DanhMuc>();
    public DbSet<NhaSanXuat> NhaSanXuats => Set<NhaSanXuat>();
    public DbSet<NhaCungCap> NhaCungCaps => Set<NhaCungCap>();
    public DbSet<KhoHang> KhoHangs => Set<KhoHang>();
    public DbSet<SanPham> SanPhams => Set<SanPham>();
    public DbSet<TonKho> TonKhos => Set<TonKho>();
    public DbSet<PhieuNhapKho> PhieuNhapKhos => Set<PhieuNhapKho>();
    public DbSet<ChiTietNhapKho> ChiTietNhapKhos => Set<ChiTietNhapKho>();
    public DbSet<PhieuXuatKho> PhieuXuatKhos => Set<PhieuXuatKho>();
    public DbSet<ChiTietXuatKho> ChiTietXuatKhos => Set<ChiTietXuatKho>();
    public DbSet<PhieuDieuChinhKho> PhieuDieuChinhKhos => Set<PhieuDieuChinhKho>();

    public DbSet<GioHang> GioHangs => Set<GioHang>();
    public DbSet<ChiTietGioHang> ChiTietGioHangs => Set<ChiTietGioHang>();
    public DbSet<DonHang> DonHangs => Set<DonHang>();
    public DbSet<ChiTietDonHang> ChiTietDonHangs => Set<ChiTietDonHang>();
    public DbSet<GiaoDichThanhToan> GiaoDichThanhToans => Set<GiaoDichThanhToan>();
    public DbSet<HoaDon> HoaDons => Set<HoaDon>();
    public DbSet<VanDon> VanDons => Set<VanDon>();
    public DbSet<LichSuThayDoi> LichSuThayDois => Set<LichSuThayDoi>();
    public DbSet<ThongBao> ThongBaos => Set<ThongBao>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // 5.1.1 Users & RBAC
        modelBuilder.Entity<VaiTro>(e =>
        {
            e.HasIndex(x => x.TenVaiTro).IsUnique();
        });

        modelBuilder.Entity<Quyen>(e =>
        {
            e.HasIndex(x => x.MaCodeQuyen).IsUnique();
        });

        modelBuilder.Entity<VaiTroQuyen>(e =>
        {
            e.HasKey(x => new { x.MaVaiTro, x.MaQuyen });
            e.HasOne(x => x.VaiTro).WithMany(v => v.VaiTroQuyens).HasForeignKey(x => x.MaVaiTro).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Quyen).WithMany(q => q.VaiTroQuyens).HasForeignKey(x => x.MaQuyen).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<NguoiDung>(e =>
        {
            e.HasIndex(x => x.Email).IsUnique().HasFilter("[email] IS NOT NULL");
            e.HasIndex(x => x.SoDienThoai).IsUnique().HasFilter("[so_dien_thoai] IS NOT NULL");
            e.HasOne(x => x.VaiTro).WithMany(v => v.NguoiDungs).HasForeignKey(x => x.MaVaiTro).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t => t.HasCheckConstraint("CHK_nd_trang_thai", "[trang_thai] IN ('HOAT_DONG','KHOA','DA_XOA')"));
        });

        modelBuilder.Entity<LienKetDangNhap>(e =>
        {
            e.HasIndex(x => new { x.NhaCungCapAuth, x.ProviderUserId }).IsUnique();
            e.HasOne(x => x.NguoiDung).WithMany(u => u.LienKetDangNhaps).HasForeignKey(x => x.MaNguoiDung).OnDelete(DeleteBehavior.Cascade);
            e.ToTable(t => t.HasCheckConstraint("CHK_lk_provider", "[nha_cung_cap_auth] IN ('EMAIL','PHONE','GOOGLE','FACEBOOK')"));
        });

        modelBuilder.Entity<KhachHang>(e =>
        {
            e.HasOne(x => x.NguoiDung).WithOne(u => u.KhachHang).HasForeignKey<KhachHang>(x => x.MaKhachHang).OnDelete(DeleteBehavior.Cascade);
            e.ToTable(t => t.HasCheckConstraint("CHK_kh_tong_chi_tieu", "[tong_chi_tieu] >= 0"));
        });

        modelBuilder.Entity<NhanVien>(e =>
        {
            e.HasIndex(x => x.MaCodeNv).IsUnique();
            e.HasOne(x => x.NguoiDung).WithOne(u => u.NhanVien).HasForeignKey<NhanVien>(x => x.MaNhanVien).OnDelete(DeleteBehavior.Cascade);
        });

        // 5.1.2 Catalog & Warehouse
        modelBuilder.Entity<DanhMuc>(e =>
        {
            e.HasIndex(x => x.MaCodeDm).IsUnique();
            e.HasOne(x => x.DanhMucCha).WithMany(x => x.DanhMucCons).HasForeignKey(x => x.DanhMucChaId).OnDelete(DeleteBehavior.NoAction);
            e.ToTable(t => t.HasCheckConstraint("CHK_dm_trang_thai", "[trang_thai] IN ('DANG_SU_DUNG','NGUNG_SU_DUNG')"));
        });

        modelBuilder.Entity<KhoHang>(e =>
        {
            e.ToTable(t => t.HasCheckConstraint("CHK_kho_trang_thai", "[trang_thai] IN ('HOAT_DONG','NGUNG_HOAT_DONG')"));
        });

        modelBuilder.Entity<SanPham>(e =>
        {
            e.HasIndex(x => x.MaCodeSp).IsUnique();
            e.HasOne(x => x.DanhMuc).WithMany(d => d.SanPhams).HasForeignKey(x => x.MaDanhMuc).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.NhaSanXuat).WithMany(n => n.SanPhams).HasForeignKey(x => x.MaNsx).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.NhaCungCap).WithMany(n => n.SanPhams).HasForeignKey(x => x.MaNcc).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CHK_sp_gia_ban", "[gia_ban] > 0");
                t.HasCheckConstraint("CHK_sp_trang_thai", "[trang_thai] IN ('DANG_KINH_DOANH','NGUNG_KINH_DOANH')");
            });
        });

        modelBuilder.Entity<TonKho>(e =>
        {
            e.HasIndex(x => new { x.MaSanPham, x.MaKho }).IsUnique();
            e.HasOne(x => x.SanPham).WithMany(s => s.TonKhos).HasForeignKey(x => x.MaSanPham).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.KhoHang).WithMany(k => k.TonKhos).HasForeignKey(x => x.MaKho).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t => t.HasCheckConstraint("CHK_ton_kho_khong_am", "[so_luong_ton] >= 0 AND [so_luong_tam_giu] >= 0 AND [so_luong_ton] >= [so_luong_tam_giu]"));
        });

        modelBuilder.Entity<PhieuNhapKho>(e =>
        {
            e.HasIndex(x => x.MaCodePn).IsUnique();
            e.HasOne(x => x.KhoHang).WithMany().HasForeignKey(x => x.MaKho).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.NhaCungCap).WithMany().HasForeignKey(x => x.MaNcc).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.NhanVienKho).WithMany().HasForeignKey(x => x.MaNvKho).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t => t.HasCheckConstraint("CHK_pn_trang_thai", "[trang_thai] IN ('NHAP','DA_XAC_NHAN','HUY')"));
        });

        modelBuilder.Entity<ChiTietNhapKho>(e =>
        {
            e.HasOne(x => x.PhieuNhapKho).WithMany(p => p.ChiTiets).HasForeignKey(x => x.MaPhieuNhap).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.SanPham).WithMany().HasForeignKey(x => x.MaSanPham).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CHK_nhap_so_luong_duong", "[so_luong_du_kien] > 0 AND [so_luong_thuc_te] > 0");
                t.HasCheckConstraint("CHK_nhap_don_gia", "[don_gia_nhap] >= 0");
            });
        });

        modelBuilder.Entity<PhieuXuatKho>(e =>
        {
            e.HasIndex(x => x.MaCodePx).IsUnique();
            e.HasOne(x => x.DonHang).WithMany(d => d.PhieuXuatKhos).HasForeignKey(x => x.MaDonHang).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.KhoHang).WithMany().HasForeignKey(x => x.MaKho).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.NhanVienKho).WithMany().HasForeignKey(x => x.MaNvKho).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t => t.HasCheckConstraint("CHK_px_trang_thai", "[trang_thai] IN ('CHO_XUAT','DA_XUAT','HUY')"));
        });

        modelBuilder.Entity<ChiTietXuatKho>(e =>
        {
            e.HasOne(x => x.PhieuXuatKho).WithMany(p => p.ChiTiets).HasForeignKey(x => x.MaPhieuXuat).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.SanPham).WithMany().HasForeignKey(x => x.MaSanPham).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t => t.HasCheckConstraint("CHK_xuat_so_luong_duong", "[so_luong_xuat] > 0"));
        });

        modelBuilder.Entity<PhieuDieuChinhKho>(e =>
        {
            e.HasOne(x => x.KhoHang).WithMany().HasForeignKey(x => x.MaKho).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.SanPham).WithMany().HasForeignKey(x => x.MaSanPham).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.NhanVienKho).WithMany().HasForeignKey(x => x.MaNvKho).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CHK_dc_loai", "[loai_dieu_chinh] IN ('HU_HONG','LOI','HET_HAN','KIEM_KE')");
                t.HasCheckConstraint("CHK_dieu_chinh_duong", "[so_luong] > 0");
            });
        });

        // 5.1.3 Cart, Order, Payment, Invoice, Delivery
        modelBuilder.Entity<GioHang>(e =>
        {
            e.HasIndex(x => x.MaKhachHang).IsUnique();
            e.HasOne(x => x.KhachHang).WithOne(k => k.GioHang).HasForeignKey<GioHang>(x => x.MaKhachHang).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ChiTietGioHang>(e =>
        {
            e.HasIndex(x => new { x.MaGioHang, x.MaSanPham }).IsUnique();
            e.HasOne(x => x.GioHang).WithMany(g => g.ChiTiets).HasForeignKey(x => x.MaGioHang).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.SanPham).WithMany().HasForeignKey(x => x.MaSanPham).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t => t.HasCheckConstraint("CHK_ctgh_sl", "[so_luong] > 0"));
        });

        modelBuilder.Entity<DonHang>(e =>
        {
            e.HasIndex(x => x.MaCodeDon).IsUnique();
            e.HasIndex(x => new { x.MaKhachHang, x.HashGioHang, x.NgayDat });
            e.HasOne(x => x.KhachHang).WithMany(k => k.DonHangs).HasForeignKey(x => x.MaKhachHang).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.NhanVienBanHang).WithMany().HasForeignKey(x => x.MaNvBanHang).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CHK_dh_pttt", "[phuong_thuc_tt] IN ('COD','TRUC_TUYEN')");
                t.HasCheckConstraint("CHK_dh_tt_don", "[trang_thai_don] IN ('CHO_XU_LY','DA_XAC_NHAN','DANG_DONG_GOI','DA_XUAT_KHO','DANG_GIAO','DA_GIAO','GIAO_THAT_BAI','DA_HUY','TU_CHOI')");
                t.HasCheckConstraint("CHK_dh_tt_tt", "[trang_thai_tt] IN ('CHUA_THANH_TOAN','DA_THANH_TOAN','THAT_BAI')");
            });
        });

        modelBuilder.Entity<ChiTietDonHang>(e =>
        {
            e.HasOne(x => x.DonHang).WithMany(d => d.ChiTiets).HasForeignKey(x => x.MaDonHang).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.SanPham).WithMany().HasForeignKey(x => x.MaSanPham).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.KhoHang).WithMany().HasForeignKey(x => x.MaKho).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t => t.HasCheckConstraint("CHK_ctdh_sl", "[so_luong] > 0"));
        });

        modelBuilder.Entity<GiaoDichThanhToan>(e =>
        {
            e.HasIndex(x => x.MaGdCongTt).IsUnique().HasFilter("[ma_gd_cong_tt] IS NOT NULL");
            e.HasOne(x => x.DonHang).WithMany(d => d.GiaoDichThanhToans).HasForeignKey(x => x.MaDonHang).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CHK_gd_pt", "[phuong_thuc] IN ('COD','CONG_GIA_LAP')");
                t.HasCheckConstraint("CHK_gd_tt", "[trang_thai] IN ('KHOI_TAO','THANH_CONG','THAT_BAI')");
            });
        });

        modelBuilder.Entity<HoaDon>(e =>
        {
            e.HasIndex(x => x.SoHoaDon).IsUnique();
            e.HasIndex(x => x.MaDonHang).IsUnique();
            e.HasOne(x => x.DonHang).WithOne(d => d.HoaDon).HasForeignKey<HoaDon>(x => x.MaDonHang).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.KhachHang).WithMany(k => k.HoaDons).HasForeignKey(x => x.MaKhachHang).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<VanDon>(e =>
        {
            e.HasIndex(x => x.MaCodeVanDon).IsUnique();
            e.HasIndex(x => x.MaDonHang).IsUnique();
            e.HasOne(x => x.DonHang).WithOne(d => d.VanDon).HasForeignKey<VanDon>(x => x.MaDonHang).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.NhanVienGiao).WithMany().HasForeignKey(x => x.MaNvGiao).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.NhanVienPhanCong).WithMany().HasForeignKey(x => x.MaNvPhanCong).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CHK_vd_tt_giao", "[trang_thai_giao] IN ('CHO_LAY_HANG','DANG_GIAO','GIAO_THANH_CONG','GIAO_THAT_BAI')");
                t.HasCheckConstraint("CHK_vd_nop_cod", "[trang_thai_nop_cod] IN ('KHONG_AP_DUNG','CHUA_NOP','DA_NOP')");
            });
        });

        // 5.1.4 Audit & Notifications
        modelBuilder.Entity<LichSuThayDoi>(e =>
        {
            e.HasIndex(x => new { x.DoiTuong, x.MaDoiTuong, x.ThoiGian });
            e.HasOne(x => x.NguoiThucHien).WithMany().HasForeignKey(x => x.MaNguoiThucHien).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t => t.HasCheckConstraint("CHK_ls_doi_tuong", "[doi_tuong] IN ('DON_HANG','VAN_DON','TON_KHO')"));
        });

        modelBuilder.Entity<ThongBao>(e =>
        {
            e.HasOne(x => x.NguoiDung).WithMany(u => u.ThongBaos).HasForeignKey(x => x.MaNguoiDung).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.DonHang).WithMany().HasForeignKey(x => x.MaDonHang).OnDelete(DeleteBehavior.NoAction);
        });
    }
}

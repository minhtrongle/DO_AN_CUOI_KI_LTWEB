-- ============================================================================
-- HỆ THỐNG QUẢN LÝ BÁN HÀNG VÀ KHO CHO CỬA HÀNG VĂN PHÒNG PHẨM
-- Lược đồ Cơ sở dữ liệu SQL Server (T-SQL) - Đầy đủ 27 bảng chuẩn 3NF
-- Theo đặc tả Chương 5 (Bảng 5.1.1 - 5.1.22 & Bảng 5.2.1)
-- ============================================================================

IF DB_ID(N'StationeryStoreDb') IS NULL
BEGIN
    CREATE DATABASE [StationeryStoreDb];
END
GO

USE [StationeryStoreDb];
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

-- ============================================================================
-- 5.1.1 PHÂN HỆ NGƯỜI DÙNG VÀ PHÂN QUYỀN
-- ============================================================================

IF OBJECT_ID(N'dbo.vai_tro', N'U') IS NULL
CREATE TABLE dbo.vai_tro (
    ma_vai_tro  INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ten_vai_tro NVARCHAR(50)      NOT NULL UNIQUE,
    mo_ta       NVARCHAR(255)     NULL
);
GO

IF OBJECT_ID(N'dbo.quyen', N'U') IS NULL
CREATE TABLE dbo.quyen (
    ma_quyen      INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ma_code_quyen VARCHAR(80)       NOT NULL UNIQUE,
    ten_quyen     NVARCHAR(150)     NOT NULL
);
GO

IF OBJECT_ID(N'dbo.vai_tro_quyen', N'U') IS NULL
CREATE TABLE dbo.vai_tro_quyen (
    ma_vai_tro INT NOT NULL,
    ma_quyen   INT NOT NULL,
    CONSTRAINT PK_vai_tro_quyen PRIMARY KEY (ma_vai_tro, ma_quyen),
    CONSTRAINT FK_vtq_vai_tro FOREIGN KEY (ma_vai_tro) REFERENCES dbo.vai_tro(ma_vai_tro) ON DELETE CASCADE,
    CONSTRAINT FK_vtq_quyen   FOREIGN KEY (ma_quyen)   REFERENCES dbo.quyen(ma_quyen)     ON DELETE CASCADE
);
GO

IF OBJECT_ID(N'dbo.nguoi_dung', N'U') IS NULL
CREATE TABLE dbo.nguoi_dung (
    ma_nguoi_dung BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ma_vai_tro    INT                  NOT NULL,
    ho_ten        NVARCHAR(120)        NOT NULL,
    email         NVARCHAR(150)        NULL,
    so_dien_thoai VARCHAR(20)          NULL,
    mat_khau_bam  NVARCHAR(255)        NULL,
    trang_thai    VARCHAR(20)          NOT NULL CONSTRAINT DF_nd_trang_thai DEFAULT 'HOAT_DONG',
    ngay_tao      DATETIME2            NOT NULL CONSTRAINT DF_nd_ngay_tao   DEFAULT GETDATE(),
    ngay_cap_nhat DATETIME2            NOT NULL CONSTRAINT DF_nd_ngay_cn    DEFAULT GETDATE(),
    CONSTRAINT FK_nd_vai_tro FOREIGN KEY (ma_vai_tro) REFERENCES dbo.vai_tro(ma_vai_tro),
    CONSTRAINT CHK_nd_trang_thai CHECK (trang_thai IN ('HOAT_DONG', 'KHOA', 'DA_XOA'))
);
GO
CREATE UNIQUE INDEX UX_nguoi_dung_email ON dbo.nguoi_dung(email) WHERE email IS NOT NULL;
CREATE UNIQUE INDEX UX_nguoi_dung_sdt   ON dbo.nguoi_dung(so_dien_thoai) WHERE so_dien_thoai IS NOT NULL;
GO

IF OBJECT_ID(N'dbo.lien_ket_dang_nhap', N'U') IS NULL
CREATE TABLE dbo.lien_ket_dang_nhap (
    ma_lien_ket      BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ma_nguoi_dung    BIGINT               NOT NULL,
    nha_cung_cap_auth VARCHAR(30)         NOT NULL,
    provider_user_id VARCHAR(150)         NOT NULL,
    da_xac_thuc      BIT                  NOT NULL CONSTRAINT DF_lk_xac_thuc DEFAULT 0,
    ngay_lien_ket    DATETIME2            NOT NULL CONSTRAINT DF_lk_ngay     DEFAULT GETDATE(),
    CONSTRAINT FK_lk_nguoi_dung FOREIGN KEY (ma_nguoi_dung) REFERENCES dbo.nguoi_dung(ma_nguoi_dung) ON DELETE CASCADE,
    CONSTRAINT UQ_lk_provider UNIQUE (nha_cung_cap_auth, provider_user_id),
    CONSTRAINT CHK_lk_provider CHECK (nha_cung_cap_auth IN ('EMAIL', 'PHONE', 'GOOGLE', 'FACEBOOK'))
);
GO

IF OBJECT_ID(N'dbo.khach_hang', N'U') IS NULL
CREATE TABLE dbo.khach_hang (
    ma_khach_hang    BIGINT        NOT NULL PRIMARY KEY,
    dia_chi_mac_dinh NVARCHAR(255) NULL,
    tong_chi_tieu    DECIMAL(15,2) NOT NULL CONSTRAINT DF_kh_tong_chi_tieu DEFAULT 0,
    CONSTRAINT FK_kh_nguoi_dung FOREIGN KEY (ma_khach_hang) REFERENCES dbo.nguoi_dung(ma_nguoi_dung) ON DELETE CASCADE,
    CONSTRAINT CHK_kh_tong_chi_tieu CHECK (tong_chi_tieu >= 0)
);
GO

IF OBJECT_ID(N'dbo.nhan_vien', N'U') IS NULL
CREATE TABLE dbo.nhan_vien (
    ma_nhan_vien BIGINT       NOT NULL PRIMARY KEY,
    ma_code_nv   VARCHAR(30)  NOT NULL UNIQUE,
    chuc_vu      NVARCHAR(80) NOT NULL,
    ngay_vao_lam DATE         NOT NULL,
    CONSTRAINT FK_nv_nguoi_dung FOREIGN KEY (ma_nhan_vien) REFERENCES dbo.nguoi_dung(ma_nguoi_dung) ON DELETE CASCADE
);
GO

-- ============================================================================
-- 5.1.2 PHÂN HỆ SẢN PHẨM VÀ KHO HÀNG
-- ============================================================================

IF OBJECT_ID(N'dbo.danh_muc', N'U') IS NULL
CREATE TABLE dbo.danh_muc (
    ma_danh_muc     INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ma_code_dm      VARCHAR(30)       NOT NULL UNIQUE,
    ten_danh_muc    NVARCHAR(120)     NOT NULL,
    danh_muc_cha_id INT               NULL,
    mo_ta           NVARCHAR(MAX)     NULL,
    trang_thai      VARCHAR(20)       NOT NULL CONSTRAINT DF_dm_trang_thai DEFAULT 'DANG_SU_DUNG',
    CONSTRAINT FK_dm_cha FOREIGN KEY (danh_muc_cha_id) REFERENCES dbo.danh_muc(ma_danh_muc),
    CONSTRAINT CHK_dm_trang_thai CHECK (trang_thai IN ('DANG_SU_DUNG', 'NGUNG_SU_DUNG'))
);
GO

IF OBJECT_ID(N'dbo.nha_san_xuat', N'U') IS NULL
CREATE TABLE dbo.nha_san_xuat (
    ma_nsx   INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ten_nsx  NVARCHAR(150)     NOT NULL,
    quoc_gia NVARCHAR(80)      NULL
);
GO

IF OBJECT_ID(N'dbo.nha_cung_cap', N'U') IS NULL
CREATE TABLE dbo.nha_cung_cap (
    ma_ncc        INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ten_ncc       NVARCHAR(150)     NOT NULL,
    so_dien_thoai VARCHAR(20)       NULL,
    email         NVARCHAR(150)     NULL,
    dia_chi       NVARCHAR(255)     NULL
);
GO

IF OBJECT_ID(N'dbo.kho_hang', N'U') IS NULL
CREATE TABLE dbo.kho_hang (
    ma_kho     INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ten_kho    NVARCHAR(120)     NOT NULL,
    dia_chi    NVARCHAR(255)     NOT NULL,
    trang_thai VARCHAR(20)       NOT NULL CONSTRAINT DF_kho_trang_thai DEFAULT 'HOAT_DONG',
    CONSTRAINT CHK_kho_trang_thai CHECK (trang_thai IN ('HOAT_DONG', 'NGUNG_HOAT_DONG'))
);
GO

IF OBJECT_ID(N'dbo.san_pham', N'U') IS NULL
CREATE TABLE dbo.san_pham (
    ma_san_pham   BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ma_code_sp    VARCHAR(40)          NOT NULL UNIQUE,
    ten_san_pham  NVARCHAR(200)        NOT NULL,
    ma_danh_muc   INT                  NOT NULL,
    ma_nsx        INT                  NOT NULL,
    ma_ncc        INT                  NOT NULL,
    mo_ta         NVARCHAR(MAX)        NULL,
    don_vi_tinh   NVARCHAR(30)         NOT NULL,
    gia_ban       DECIMAL(12,2)        NOT NULL,
    hinh_anh_url  NVARCHAR(500)        NULL,
    trang_thai    VARCHAR(25)          NOT NULL CONSTRAINT DF_sp_trang_thai DEFAULT 'DANG_KINH_DOANH',
    ngay_tao      DATETIME2            NOT NULL CONSTRAINT DF_sp_ngay_tao   DEFAULT GETDATE(),
    ngay_cap_nhat DATETIME2            NOT NULL CONSTRAINT DF_sp_ngay_cn    DEFAULT GETDATE(),
    CONSTRAINT FK_sp_danh_muc FOREIGN KEY (ma_danh_muc) REFERENCES dbo.danh_muc(ma_danh_muc),
    CONSTRAINT FK_sp_nsx      FOREIGN KEY (ma_nsx)      REFERENCES dbo.nha_san_xuat(ma_nsx),
    CONSTRAINT FK_sp_ncc      FOREIGN KEY (ma_ncc)      REFERENCES dbo.nha_cung_cap(ma_ncc),
    CONSTRAINT CHK_sp_gia_ban CHECK (gia_ban > 0),
    CONSTRAINT CHK_sp_trang_thai CHECK (trang_thai IN ('DANG_KINH_DOANH', 'NGUNG_KINH_DOANH'))
);
GO

IF OBJECT_ID(N'dbo.ton_kho', N'U') IS NULL
CREATE TABLE dbo.ton_kho (
    ma_ton_kho       BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ma_san_pham      BIGINT               NOT NULL,
    ma_kho           INT                  NOT NULL,
    so_luong_ton     INT                  NOT NULL CONSTRAINT DF_tk_ton     DEFAULT 0,
    so_luong_tam_giu INT                  NOT NULL CONSTRAINT DF_tk_tam_giu DEFAULT 0,
    ngay_cap_nhat    DATETIME2            NOT NULL CONSTRAINT DF_tk_ngay_cn DEFAULT GETDATE(),
    CONSTRAINT FK_tk_san_pham FOREIGN KEY (ma_san_pham) REFERENCES dbo.san_pham(ma_san_pham),
    CONSTRAINT FK_tk_kho      FOREIGN KEY (ma_kho)      REFERENCES dbo.kho_hang(ma_kho),
    CONSTRAINT UQ_ton_kho_sp_kho UNIQUE (ma_san_pham, ma_kho),
    CONSTRAINT CHK_ton_kho_khong_am CHECK (so_luong_ton >= 0 AND so_luong_tam_giu >= 0 AND so_luong_ton >= so_luong_tam_giu)
);
GO

IF OBJECT_ID(N'dbo.phieu_nhap_kho', N'U') IS NULL
CREATE TABLE dbo.phieu_nhap_kho (
    ma_phieu_nhap BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ma_code_pn    VARCHAR(40)          NOT NULL UNIQUE,
    ma_kho        INT                  NOT NULL,
    ma_ncc        INT                  NOT NULL,
    ma_nv_kho     BIGINT               NOT NULL,
    trang_thai    VARCHAR(20)          NOT NULL CONSTRAINT DF_pn_trang_thai DEFAULT 'NHAP',
    ngay_nhap     DATETIME2            NOT NULL CONSTRAINT DF_pn_ngay_nhap  DEFAULT GETDATE(),
    ngay_xac_nhan DATETIME2            NULL,
    CONSTRAINT FK_pn_kho  FOREIGN KEY (ma_kho)    REFERENCES dbo.kho_hang(ma_kho),
    CONSTRAINT FK_pn_ncc  FOREIGN KEY (ma_ncc)    REFERENCES dbo.nha_cung_cap(ma_ncc),
    CONSTRAINT FK_pn_nv   FOREIGN KEY (ma_nv_kho) REFERENCES dbo.nhan_vien(ma_nhan_vien),
    CONSTRAINT CHK_pn_trang_thai CHECK (trang_thai IN ('NHAP', 'DA_XAC_NHAN', 'HUY'))
);
GO

IF OBJECT_ID(N'dbo.chi_tiet_nhap_kho', N'U') IS NULL
CREATE TABLE dbo.chi_tiet_nhap_kho (
    ma_ct_nhap       BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ma_phieu_nhap    BIGINT               NOT NULL,
    ma_san_pham      BIGINT               NOT NULL,
    so_luong_du_kien INT                  NOT NULL,
    so_luong_thuc_te INT                  NOT NULL,
    don_gia_nhap     DECIMAL(12,2)        NOT NULL,
    CONSTRAINT FK_ctpn_pn FOREIGN KEY (ma_phieu_nhap) REFERENCES dbo.phieu_nhap_kho(ma_phieu_nhap) ON DELETE CASCADE,
    CONSTRAINT FK_ctpn_sp FOREIGN KEY (ma_san_pham)   REFERENCES dbo.san_pham(ma_san_pham),
    CONSTRAINT CHK_nhap_so_luong_duong CHECK (so_luong_du_kien > 0 AND so_luong_thuc_te > 0),
    CONSTRAINT CHK_nhap_don_gia CHECK (don_gia_nhap >= 0)
);
GO

-- ============================================================================
-- 5.1.3 PHÂN HỆ GIỎ HÀNG, ĐƠN HÀNG, THANH TOÁN VÀ GIAO HÀNG
-- ============================================================================

IF OBJECT_ID(N'dbo.gio_hang', N'U') IS NULL
CREATE TABLE dbo.gio_hang (
    ma_gio_hang   BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ma_khach_hang BIGINT               NOT NULL UNIQUE,
    ngay_cap_nhat DATETIME2            NOT NULL CONSTRAINT DF_gh_ngay_cn DEFAULT GETDATE(),
    CONSTRAINT FK_gh_khach_hang FOREIGN KEY (ma_khach_hang) REFERENCES dbo.khach_hang(ma_khach_hang) ON DELETE CASCADE
);
GO

IF OBJECT_ID(N'dbo.chi_tiet_gio_hang', N'U') IS NULL
CREATE TABLE dbo.chi_tiet_gio_hang (
    ma_ct_gh    BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ma_gio_hang BIGINT               NOT NULL,
    ma_san_pham BIGINT               NOT NULL,
    so_luong    INT                  NOT NULL,
    CONSTRAINT FK_ctgh_gh FOREIGN KEY (ma_gio_hang) REFERENCES dbo.gio_hang(ma_gio_hang) ON DELETE CASCADE,
    CONSTRAINT FK_ctgh_sp FOREIGN KEY (ma_san_pham) REFERENCES dbo.san_pham(ma_san_pham),
    CONSTRAINT UQ_ctgh_gh_sp UNIQUE (ma_gio_hang, ma_san_pham),
    CONSTRAINT CHK_ctgh_sl CHECK (so_luong > 0)
);
GO

IF OBJECT_ID(N'dbo.don_hang', N'U') IS NULL
CREATE TABLE dbo.don_hang (
    ma_don_hang    BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ma_code_don    VARCHAR(40)          NOT NULL UNIQUE,
    ma_khach_hang  BIGINT               NOT NULL,
    ma_nv_ban_hang BIGINT               NULL,
    ten_nguoi_nhan NVARCHAR(120)        NOT NULL,
    sdt_nguoi_nhan VARCHAR(20)          NOT NULL,
    dia_chi_giao   NVARCHAR(255)        NOT NULL,
    phuong_thuc_tt VARCHAR(20)          NOT NULL,
    tong_tien_hang DECIMAL(15,2)        NOT NULL,
    phi_van_chuyen DECIMAL(12,2)        NOT NULL CONSTRAINT DF_dh_ship     DEFAULT 0,
    thue           DECIMAL(12,2)        NOT NULL CONSTRAINT DF_dh_thue     DEFAULT 0,
    phu_phi        DECIMAL(12,2)        NOT NULL CONSTRAINT DF_dh_phu_phi  DEFAULT 0,
    tong_thanh_toan DECIMAL(15,2)       NOT NULL,
    trang_thai_don VARCHAR(25)          NOT NULL CONSTRAINT DF_dh_tt_don   DEFAULT 'CHO_XU_LY',
    trang_thai_tt  VARCHAR(25)          NOT NULL CONSTRAINT DF_dh_tt_tt    DEFAULT 'CHUA_THANH_TOAN',
    hash_gio_hang  VARCHAR(64)          NOT NULL,
    ngay_dat       DATETIME2            NOT NULL CONSTRAINT DF_dh_ngay_dat DEFAULT GETDATE(),
    ngay_cap_nhat  DATETIME2            NOT NULL CONSTRAINT DF_dh_ngay_cn  DEFAULT GETDATE(),
    CONSTRAINT FK_dh_khach_hang FOREIGN KEY (ma_khach_hang)  REFERENCES dbo.khach_hang(ma_khach_hang),
    CONSTRAINT FK_dh_nv_bh      FOREIGN KEY (ma_nv_ban_hang) REFERENCES dbo.nhan_vien(ma_nhan_vien),
    CONSTRAINT CHK_dh_pttt CHECK (phuong_thuc_tt IN ('COD', 'TRUC_TUYEN')),
    CONSTRAINT CHK_dh_tt_don CHECK (trang_thai_don IN ('CHO_XU_LY', 'DA_XAC_NHAN', 'DANG_DONG_GOI', 'DA_XUAT_KHO', 'DANG_GIAO', 'DA_GIAO', 'GIAO_THAT_BAI', 'DA_HUY', 'TU_CHOI')),
    CONSTRAINT CHK_dh_tt_tt CHECK (trang_thai_tt IN ('CHUA_THANH_TOAN', 'DA_THANH_TOAN', 'THAT_BAI')),
    CONSTRAINT CHK_dh_tien CHECK (tong_tien_hang >= 0 AND phi_van_chuyen >= 0 AND thue >= 0 AND phu_phi >= 0 AND tong_thanh_toan >= 0)
);
GO
CREATE INDEX IX_don_hang_anti_dup ON dbo.don_hang(ma_khach_hang, hash_gio_hang, ngay_dat DESC);
GO

IF OBJECT_ID(N'dbo.chi_tiet_don_hang', N'U') IS NULL
CREATE TABLE dbo.chi_tiet_don_hang (
    ma_ct_don   BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ma_don_hang BIGINT               NOT NULL,
    ma_san_pham BIGINT               NOT NULL,
    ma_kho      INT                  NOT NULL,
    so_luong    INT                  NOT NULL,
    don_gia     DECIMAL(12,2)        NOT NULL,
    thanh_tien  DECIMAL(15,2)        NOT NULL,
    CONSTRAINT FK_ctdh_dh  FOREIGN KEY (ma_don_hang) REFERENCES dbo.don_hang(ma_don_hang) ON DELETE CASCADE,
    CONSTRAINT FK_ctdh_sp  FOREIGN KEY (ma_san_pham) REFERENCES dbo.san_pham(ma_san_pham),
    CONSTRAINT FK_ctdh_kho FOREIGN KEY (ma_kho)      REFERENCES dbo.kho_hang(ma_kho),
    CONSTRAINT CHK_ctdh_sl CHECK (so_luong > 0),
    CONSTRAINT CHK_ctdh_gia CHECK (don_gia >= 0 AND thanh_tien >= 0)
);
GO

IF OBJECT_ID(N'dbo.phieu_xuat_kho', N'U') IS NULL
CREATE TABLE dbo.phieu_xuat_kho (
    ma_phieu_xuat BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ma_code_px    VARCHAR(40)          NOT NULL UNIQUE,
    ma_don_hang   BIGINT               NOT NULL,
    ma_kho        INT                  NOT NULL,
    ma_nv_kho     BIGINT               NULL,
    trang_thai    VARCHAR(20)          NOT NULL CONSTRAINT DF_px_trang_thai DEFAULT 'CHO_XUAT',
    ngay_xuat     DATETIME2            NULL,
    CONSTRAINT FK_px_don_hang FOREIGN KEY (ma_don_hang) REFERENCES dbo.don_hang(ma_don_hang),
    CONSTRAINT FK_px_kho      FOREIGN KEY (ma_kho)      REFERENCES dbo.kho_hang(ma_kho),
    CONSTRAINT FK_px_nv       FOREIGN KEY (ma_nv_kho)   REFERENCES dbo.nhan_vien(ma_nhan_vien),
    CONSTRAINT CHK_px_trang_thai CHECK (trang_thai IN ('CHO_XUAT', 'DA_XUAT', 'HUY'))
);
GO

IF OBJECT_ID(N'dbo.chi_tiet_xuat_kho', N'U') IS NULL
CREATE TABLE dbo.chi_tiet_xuat_kho (
    ma_ct_xuat    BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ma_phieu_xuat BIGINT               NOT NULL,
    ma_san_pham   BIGINT               NOT NULL,
    so_luong_xuat INT                  NOT NULL,
    CONSTRAINT FK_ctpx_px FOREIGN KEY (ma_phieu_xuat) REFERENCES dbo.phieu_xuat_kho(ma_phieu_xuat) ON DELETE CASCADE,
    CONSTRAINT FK_ctpx_sp FOREIGN KEY (ma_san_pham)   REFERENCES dbo.san_pham(ma_san_pham),
    CONSTRAINT CHK_xuat_so_luong_duong CHECK (so_luong_xuat > 0)
);
GO

IF OBJECT_ID(N'dbo.phieu_dieu_chinh_kho', N'U') IS NULL
CREATE TABLE dbo.phieu_dieu_chinh_kho (
    ma_dieu_chinh   BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ma_kho          INT                  NOT NULL,
    ma_san_pham     BIGINT               NOT NULL,
    ma_nv_kho       BIGINT               NOT NULL,
    loai_dieu_chinh VARCHAR(20)          NOT NULL,
    so_luong        INT                  NOT NULL,
    ly_do           NVARCHAR(255)        NOT NULL,
    ngay_tao        DATETIME2            NOT NULL CONSTRAINT DF_dc_ngay_tao DEFAULT GETDATE(),
    CONSTRAINT FK_dc_kho FOREIGN KEY (ma_kho)      REFERENCES dbo.kho_hang(ma_kho),
    CONSTRAINT FK_dc_sp  FOREIGN KEY (ma_san_pham) REFERENCES dbo.san_pham(ma_san_pham),
    CONSTRAINT FK_dc_nv  FOREIGN KEY (ma_nv_kho)   REFERENCES dbo.nhan_vien(ma_nhan_vien),
    CONSTRAINT CHK_dc_loai CHECK (loai_dieu_chinh IN ('HU_HONG', 'LOI', 'HET_HAN', 'KIEM_KE')),
    CONSTRAINT CHK_dieu_chinh_duong CHECK (so_luong > 0)
);
GO

IF OBJECT_ID(N'dbo.giao_dich_thanh_toan', N'U') IS NULL
CREATE TABLE dbo.giao_dich_thanh_toan (
    ma_giao_dich        BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ma_don_hang         BIGINT               NOT NULL,
    phuong_thuc         VARCHAR(25)          NOT NULL,
    ma_gd_cong_tt       VARCHAR(100)         NULL,
    so_tien             DECIMAL(15,2)        NOT NULL,
    trang_thai          VARCHAR(20)          NOT NULL CONSTRAINT DF_gd_trang_thai DEFAULT 'KHOI_TAO',
    thong_diep_phan_hoi NVARCHAR(255)        NULL,
    thoi_gian_gd        DATETIME2            NOT NULL CONSTRAINT DF_gd_thoi_gian  DEFAULT GETDATE(),
    CONSTRAINT FK_gd_don_hang FOREIGN KEY (ma_don_hang) REFERENCES dbo.don_hang(ma_don_hang),
    CONSTRAINT CHK_gd_pt CHECK (phuong_thuc IN ('COD', 'CONG_GIA_LAP')),
    CONSTRAINT CHK_gd_tt CHECK (trang_thai IN ('KHOI_TAO', 'THANH_CONG', 'THAT_BAI')),
    CONSTRAINT CHK_gd_tien CHECK (so_tien >= 0)
);
GO
CREATE UNIQUE INDEX UX_gd_ma_cong_tt ON dbo.giao_dich_thanh_toan(ma_gd_cong_tt) WHERE ma_gd_cong_tt IS NOT NULL;
GO

IF OBJECT_ID(N'dbo.hoa_don', N'U') IS NULL
CREATE TABLE dbo.hoa_don (
    ma_hoa_don    BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    so_hoa_don    VARCHAR(40)          NOT NULL UNIQUE,
    ma_don_hang   BIGINT               NOT NULL UNIQUE,
    ma_khach_hang BIGINT               NOT NULL,
    tong_cong     DECIMAL(15,2)        NOT NULL,
    ngay_xuat_hd  DATETIME2            NOT NULL CONSTRAINT DF_hd_ngay DEFAULT GETDATE(),
    CONSTRAINT FK_hd_don_hang   FOREIGN KEY (ma_don_hang)   REFERENCES dbo.don_hang(ma_don_hang),
    CONSTRAINT FK_hd_khach_hang FOREIGN KEY (ma_khach_hang) REFERENCES dbo.khach_hang(ma_khach_hang),
    CONSTRAINT CHK_hd_tong CHECK (tong_cong >= 0)
);
GO

IF OBJECT_ID(N'dbo.van_don', N'U') IS NULL
CREATE TABLE dbo.van_don (
    ma_van_don         BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ma_code_van_don    VARCHAR(50)          NOT NULL UNIQUE,
    ma_don_hang        BIGINT               NOT NULL UNIQUE,
    ma_nv_giao         BIGINT               NOT NULL,
    ma_nv_phan_cong    BIGINT               NOT NULL,
    trang_thai_giao    VARCHAR(25)          NOT NULL CONSTRAINT DF_vd_tt_giao    DEFAULT 'CHO_LAY_HANG',
    tien_thu_ho_cod    DECIMAL(15,2)        NOT NULL CONSTRAINT DF_vd_cod        DEFAULT 0,
    trang_thai_nop_cod VARCHAR(20)          NOT NULL CONSTRAINT DF_vd_nop_cod    DEFAULT 'KHONG_AP_DUNG',
    ghi_chu            NVARCHAR(255)        NULL,
    ngay_phan_cong     DATETIME2            NOT NULL CONSTRAINT DF_vd_ngay_pc    DEFAULT GETDATE(),
    ngay_hoan_tat      DATETIME2            NULL,
    CONSTRAINT FK_vd_don_hang FOREIGN KEY (ma_don_hang)     REFERENCES dbo.don_hang(ma_don_hang),
    CONSTRAINT FK_vd_nv_giao  FOREIGN KEY (ma_nv_giao)      REFERENCES dbo.nhan_vien(ma_nhan_vien),
    CONSTRAINT FK_vd_nv_pc    FOREIGN KEY (ma_nv_phan_cong) REFERENCES dbo.nhan_vien(ma_nhan_vien),
    CONSTRAINT CHK_vd_tt_giao CHECK (trang_thai_giao IN ('CHO_LAY_HANG', 'DANG_GIAO', 'GIAO_THANH_CONG', 'GIAO_THAT_BAI')),
    CONSTRAINT CHK_vd_nop_cod CHECK (trang_thai_nop_cod IN ('KHONG_AP_DUNG', 'CHUA_NOP', 'DA_NOP')),
    CONSTRAINT CHK_vd_cod CHECK (tien_thu_ho_cod >= 0)
);
GO

-- ============================================================================
-- 5.1.4 PHÂN HỆ NHẬT KÝ TRUY VẾT VÀ THÔNG BÁO
-- ============================================================================

IF OBJECT_ID(N'dbo.lich_su_thay_doi', N'U') IS NULL
CREATE TABLE dbo.lich_su_thay_doi (
    ma_nhat_ky         BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    doi_tuong          VARCHAR(30)          NOT NULL,
    ma_doi_tuong       BIGINT               NOT NULL,
    trang_thai_cu      VARCHAR(30)          NULL,
    trang_thai_moi     VARCHAR(30)          NOT NULL,
    noi_dung_thay_doi  NVARCHAR(500)        NOT NULL,
    ma_nguoi_thuc_hien BIGINT               NOT NULL,
    thoi_gian          DATETIME2            NOT NULL CONSTRAINT DF_ls_thoi_gian DEFAULT GETDATE(),
    CONSTRAINT FK_ls_nguoi_thuc_hien FOREIGN KEY (ma_nguoi_thuc_hien) REFERENCES dbo.nguoi_dung(ma_nguoi_dung),
    CONSTRAINT CHK_ls_doi_tuong CHECK (doi_tuong IN ('DON_HANG', 'VAN_DON', 'TON_KHO'))
);
GO
CREATE INDEX IX_lich_su_lookup ON dbo.lich_su_thay_doi(doi_tuong, ma_doi_tuong, thoi_gian DESC);
GO

IF OBJECT_ID(N'dbo.thong_bao', N'U') IS NULL
CREATE TABLE dbo.thong_bao (
    ma_thong_bao  BIGINT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ma_nguoi_dung BIGINT               NOT NULL,
    ma_don_hang   BIGINT               NULL,
    tieu_de       NVARCHAR(150)        NOT NULL,
    noi_dung      NVARCHAR(500)        NOT NULL,
    da_doc        BIT                  NOT NULL CONSTRAINT DF_tb_da_doc   DEFAULT 0,
    ngay_tao      DATETIME2            NOT NULL CONSTRAINT DF_tb_ngay_tao DEFAULT GETDATE(),
    CONSTRAINT FK_tb_nguoi_dung FOREIGN KEY (ma_nguoi_dung) REFERENCES dbo.nguoi_dung(ma_nguoi_dung) ON DELETE CASCADE,
    CONSTRAINT FK_tb_don_hang   FOREIGN KEY (ma_don_hang)   REFERENCES dbo.don_hang(ma_don_hang)
);
GO

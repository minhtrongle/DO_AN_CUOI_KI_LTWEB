using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StationeryStore.Web.Data;
using StationeryStore.Web.Models.ViewModels;

namespace StationeryStore.Web.Controllers;

public class HomeController : Controller
{
    private readonly StationeryDbContext _db;

    public HomeController(StationeryDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// SCR-02 / UC-02 / FR-040: Tìm kiếm, lọc danh mục và xem sản phẩm.
    /// </summary>
    public async Task<IActionResult> Index(string? search, int? categoryId, decimal? maxPrice, string? sort)
    {
        var query = _db.SanPhams
            .AsNoTracking()
            .Include(s => s.DanhMuc)
            .Include(s => s.NhaSanXuat)
            .Include(s => s.TonKhos)
            .Where(s => s.TrangThai == "DANG_KINH_DOANH" && s.DanhMuc.TrangThai == "DANG_SU_DUNG");

        if (!string.IsNullOrWhiteSpace(search))
        {
            var kw = search.Trim();
            query = query.Where(s =>
                s.TenSanPham.Contains(kw) ||
                s.MaCodeSp.Contains(kw) ||
                (s.MoTa != null && s.MoTa.Contains(kw)));
        }

        if (categoryId.HasValue)
            query = query.Where(s => s.MaDanhMuc == categoryId.Value);

        if (maxPrice.HasValue)
            query = query.Where(s => s.GiaBan <= maxPrice.Value);

        query = sort switch
        {
            "price_asc" => query.OrderBy(s => s.GiaBan),
            "price_desc" => query.OrderByDescending(s => s.GiaBan),
            _ => query.OrderBy(s => s.MaCodeSp)
        };

        var products = await query.ToListAsync();
        var categories = await _db.DanhMucs
            .AsNoTracking()
            .Where(d => d.TrangThai == "DANG_SU_DUNG")
            .OrderBy(d => d.TenDanhMuc)
            .ToListAsync();

        var vm = new StorefrontViewModel
        {
            Search = search,
            CategoryId = categoryId,
            MaxPrice = maxPrice,
            Sort = sort,
            Categories = categories,
            Products = products.Select(p => new ProductCardViewModel
            {
                Product = p,
                AvailableQty = p.TonKhos.Sum(t => Math.Max(0, t.SoLuongTon - t.SoLuongTamGiu))
            }).ToList()
        };

        return View(vm);
    }

    /// <summary>
    /// SCR-03 / UC-02 / FR-002: Chi tiết sản phẩm kèm thông tin Nhà sản xuất, Nhà cung cấp & Kho xuất hàng.
    /// </summary>
    public async Task<IActionResult> ProductDetail(long id)
    {
        var product = await _db.SanPhams
            .AsNoTracking()
            .Include(s => s.DanhMuc)
            .Include(s => s.NhaSanXuat)
            .Include(s => s.NhaCungCap)
            .FirstOrDefaultAsync(s => s.MaSanPham == id);

        if (product == null) return NotFound();

        var stocks = await _db.TonKhos
            .AsNoTracking()
            .Include(t => t.KhoHang)
            .Where(t => t.MaSanPham == id && t.KhoHang.TrangThai == "HOAT_DONG")
            .OrderByDescending(t => t.SoLuongTon - t.SoLuongTamGiu)
            .ToListAsync();

        return View(new ProductDetailViewModel
        {
            Product = product,
            WarehouseStocks = stocks
        });
    }

    public IActionResult Error() => View();
}

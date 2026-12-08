using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StationeryStore.Web.Data;
using StationeryStore.Web.Models;
using StationeryStore.Web.Models.Entities;
using StationeryStore.Web.Models.ViewModels;
using StationeryStore.Web.Services;

namespace StationeryStore.Web.Controllers;

[Authorize(Roles = RoleNames.KhachHang)]
public class CartController : Controller
{
    private readonly StationeryDbContext _db;
    private readonly IOrderService _orderService;
    private readonly IInventoryService _inventory;

    public CartController(StationeryDbContext db, IOrderService orderService, IInventoryService inventory)
    {
        _db = db;
        _orderService = orderService;
        _inventory = inventory;
    }

    private async Task<GioHang> GetOrCreateCartAsync(long customerId)
    {
        var cart = await _db.GioHangs
            .Include(g => g.ChiTiets)
                .ThenInclude(c => c.SanPham)
                    .ThenInclude(s => s.TonKhos)
            .FirstOrDefaultAsync(g => g.MaKhachHang == customerId);

        if (cart == null)
        {
            cart = new GioHang { MaKhachHang = customerId, NgayCapNhat = DateTime.Now };
            _db.GioHangs.Add(cart);
            await _db.SaveChangesAsync();
        }

        return cart;
    }

    private CartViewModel BuildCartViewModel(GioHang cart)
    {
        return new CartViewModel
        {
            Items = cart.ChiTiets.Select(c => new CartLineViewModel
            {
                ItemId = c.MaCtGh,
                ProductId = c.MaSanPham,
                ProductCode = c.SanPham.MaCodeSp,
                ProductName = c.SanPham.TenSanPham,
                Unit = c.SanPham.DonViTinh,
                ImageUrl = c.SanPham.HinhAnhUrl,
                UnitPrice = c.SanPham.GiaBan,
                Quantity = c.SoLuong,
                AvailableStock = c.SanPham.TonKhos.Sum(t => Math.Max(0, t.SoLuongTon - t.SoLuongTamGiu))
            }).ToList()
        };
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var cart = await GetOrCreateCartAsync(User.GetUserId());
        return View(BuildCartViewModel(cart));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Add(long productId, int quantity = 1)
    {
        if (quantity <= 0)
        {
            TempData["Error"] = "Số lượng thêm vào giỏ phải lớn hơn 0.";
            return RedirectToAction("ProductDetail", "Home", new { id = productId });
        }

        var product = await _db.SanPhams.FirstOrDefaultAsync(s => s.MaSanPham == productId && s.TrangThai == "DANG_KINH_DOANH");
        if (product == null)
        {
            TempData["Error"] = "Sản phẩm không tồn tại hoặc đã ngừng kinh doanh.";
            return RedirectToAction("Index", "Home");
        }

        var avail = await _inventory.GetTotalAvailableAsync(productId);
        var cart = await GetOrCreateCartAsync(User.GetUserId());
        var existing = cart.ChiTiets.FirstOrDefault(c => c.MaSanPham == productId);
        var newQty = (existing?.SoLuong ?? 0) + quantity;

        if (newQty > avail)
        {
            TempData["Error"] = $"Sản phẩm \"{product.TenSanPham}\" chỉ còn {avail} {product.DonViTinh} khả dụng.";
            return RedirectToAction("ProductDetail", "Home", new { id = productId });
        }

        if (existing != null)
        {
            existing.SoLuong = newQty;
        }
        else
        {
            _db.ChiTietGioHangs.Add(new ChiTietGioHang
            {
                MaGioHang = cart.MaGioHang,
                MaSanPham = productId,
                SoLuong = quantity
            });
        }

        cart.NgayCapNhat = DateTime.Now;
        await _db.SaveChangesAsync();

        TempData["Success"] = $"Đã thêm {quantity} {product.DonViTinh} \"{product.TenSanPham}\" vào giỏ hàng.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateQuantity(long itemId, int quantity)
    {
        var customerId = User.GetUserId();
        var item = await _db.ChiTietGioHangs
            .Include(c => c.GioHang)
            .Include(c => c.SanPham)
            .FirstOrDefaultAsync(c => c.MaCtGh == itemId && c.GioHang.MaKhachHang == customerId);

        if (item == null) return RedirectToAction(nameof(Index));

        if (quantity <= 0)
        {
            _db.ChiTietGioHangs.Remove(item);
            await _db.SaveChangesAsync();
            TempData["Success"] = "Đã xóa sản phẩm khỏi giỏ hàng.";
            return RedirectToAction(nameof(Index));
        }

        var avail = await _inventory.GetTotalAvailableAsync(item.MaSanPham);
        if (quantity > avail)
        {
            TempData["Error"] = $"Số lượng vượt quá tồn kho khả dụng ({avail}).";
            return RedirectToAction(nameof(Index));
        }

        item.SoLuong = quantity;
        item.GioHang.NgayCapNhat = DateTime.Now;
        await _db.SaveChangesAsync();
        TempData["Success"] = "Đã cập nhật số lượng giỏ hàng.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Remove(long itemId)
    {
        var customerId = User.GetUserId();
        var item = await _db.ChiTietGioHangs
            .Include(c => c.GioHang)
            .FirstOrDefaultAsync(c => c.MaCtGh == itemId && c.GioHang.MaKhachHang == customerId);

        if (item != null)
        {
            _db.ChiTietGioHangs.Remove(item);
            item.GioHang.NgayCapNhat = DateTime.Now;
            await _db.SaveChangesAsync();
            TempData["Success"] = "Đã xóa sản phẩm khỏi giỏ hàng.";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Checkout()
    {
        var customerId = User.GetUserId();
        var cart = await GetOrCreateCartAsync(customerId);
        if (cart.ChiTiets.Count == 0)
        {
            TempData["Error"] = "Giỏ hàng trống, hãy chọn sản phẩm trước khi đặt hàng.";
            return RedirectToAction("Index", "Home");
        }

        var user = await _db.NguoiDungs
            .Include(u => u.KhachHang)
            .FirstAsync(u => u.MaNguoiDung == customerId);

        return View(new CheckoutViewModel
        {
            Cart = BuildCartViewModel(cart),
            TenNguoiNhan = user.HoTen,
            SdtNguoiNhan = user.SoDienThoai ?? string.Empty,
            DiaChiGiao = user.KhachHang?.DiaChiMacDinh ?? string.Empty,
            PhuongThucTt = PaymentMethods.Cod
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Checkout(CheckoutViewModel vm)
    {
        var customerId = User.GetUserId();
        var res = await _orderService.PlaceOrderAsync(customerId, new CheckoutRequestDto
        {
            TenNguoiNhan = vm.TenNguoiNhan,
            SdtNguoiNhan = vm.SdtNguoiNhan,
            DiaChiGiao = vm.DiaChiGiao,
            PhuongThucTt = vm.PhuongThucTt
        });

        if (!res.Success)
        {
            TempData["Error"] = res.Message;
            var cart = await GetOrCreateCartAsync(customerId);
            vm.Cart = BuildCartViewModel(cart);
            return View(vm);
        }

        if (res.RequiresOnlinePayment && res.OrderId.HasValue)
        {
            return RedirectToAction("Pay", "MockPayment", new { orderId = res.OrderId.Value });
        }

        TempData["Success"] = res.Message;
        return RedirectToAction(nameof(OrderDetail), new { id = res.OrderId });
    }

    [HttpGet]
    public async Task<IActionResult> MyOrders()
    {
        var customerId = User.GetUserId();
        var orders = await _db.DonHangs
            .AsNoTracking()
            .Include(d => d.HoaDon)
            .Include(d => d.VanDon)
            .Include(d => d.PhieuXuatKhos)
            .Where(d => d.MaKhachHang == customerId)
            .OrderByDescending(d => d.NgayDat)
            .ToListAsync();

        return View(orders);
    }

    [HttpGet]
    public async Task<IActionResult> OrderDetail(long id)
    {
        var customerId = User.GetUserId();
        var order = await _db.DonHangs
            .AsNoTracking()
            .Include(d => d.ChiTiets)
                .ThenInclude(c => c.SanPham)
            .Include(d => d.ChiTiets)
                .ThenInclude(c => c.KhoHang)
            .Include(d => d.GiaoDichThanhToans)
            .Include(d => d.PhieuXuatKhos)
            .Include(d => d.HoaDon)
            .Include(d => d.VanDon)
                .ThenInclude(v => v!.NhanVienGiao)
                    .ThenInclude(nv => nv.NguoiDung)
            .FirstOrDefaultAsync(d => d.MaDonHang == id && d.MaKhachHang == customerId);

        if (order == null) return NotFound();

        ViewBag.History = await _db.LichSuThayDois
            .AsNoTracking()
            .Include(l => l.NguoiThucHien)
            .Where(l => l.DoiTuong == AuditTargets.DonHang && l.MaDoiTuong == id)
            .OrderByDescending(l => l.ThoiGian)
            .ToListAsync();

        return View(order);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelOrder(long id, string? reason)
    {
        var res = await _orderService.CancelOrderByCustomerAsync(id, User.GetUserId(), reason);
        TempData[res.Success ? "Success" : "Error"] = res.Message;
        return RedirectToAction(nameof(OrderDetail), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> Invoice(long id)
    {
        var customerId = User.GetUserId();
        var invoice = await _db.HoaDons
            .AsNoTracking()
            .Include(h => h.KhachHang)
                .ThenInclude(k => k.NguoiDung)
            .Include(h => h.DonHang)
                .ThenInclude(d => d.ChiTiets)
                    .ThenInclude(c => c.SanPham)
            .FirstOrDefaultAsync(h => h.MaHoaDon == id && h.MaKhachHang == customerId);

        if (invoice == null) return NotFound();
        return View(invoice);
    }
}

using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using StationeryStore.Web.Data;
using StationeryStore.Web.Models;
using StationeryStore.Web.Models.Entities;

namespace StationeryStore.Web.Services;

public interface ISecurityService
{
    string HashPassword(NguoiDung user, string rawPassword);
    bool VerifyPassword(NguoiDung user, string rawPassword);
    Task<List<string>> GetRolePermissionsAsync(int roleId);
    Task SignInUserAsync(HttpContext httpContext, NguoiDung user);
}

public class SecurityService : ISecurityService
{
    private readonly StationeryDbContext _db;
    private readonly PasswordHasher<NguoiDung> _hasher = new();

    public SecurityService(StationeryDbContext db)
    {
        _db = db;
    }

    public string HashPassword(NguoiDung user, string rawPassword) =>
        _hasher.HashPassword(user, rawPassword);

    public bool VerifyPassword(NguoiDung user, string rawPassword)
    {
        if (string.IsNullOrEmpty(user.MatKhauBam)) return false;
        var res = _hasher.VerifyHashedPassword(user, user.MatKhauBam, rawPassword);
        return res is PasswordVerificationResult.Success or PasswordVerificationResult.SuccessRehashNeeded;
    }

    public async Task<List<string>> GetRolePermissionsAsync(int roleId)
    {
        return await _db.VaiTroQuyens
            .Where(vq => vq.MaVaiTro == roleId)
            .Select(vq => vq.Quyen.MaCodeQuyen)
            .ToListAsync();
    }

    public async Task SignInUserAsync(HttpContext httpContext, NguoiDung user)
    {
        var roleName = user.VaiTro?.TenVaiTro
            ?? await _db.VaiTros.Where(v => v.MaVaiTro == user.MaVaiTro).Select(v => v.TenVaiTro).FirstAsync();

        var permissions = await GetRolePermissionsAsync(user.MaVaiTro);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.MaNguoiDung.ToString()),
            new(ClaimTypes.Name, user.HoTen),
            new(ClaimTypes.Role, roleName),
            new("RoleId", user.MaVaiTro.ToString())
        };

        if (!string.IsNullOrEmpty(user.Email))
            claims.Add(new Claim(ClaimTypes.Email, user.Email));

        foreach (var perm in permissions)
        {
            claims.Add(new Claim("Permission", perm));
        }

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);
        await httpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties { IsPersistent = true, ExpiresUtc = DateTimeOffset.UtcNow.AddHours(8) });
    }
}

/// <summary>
/// Dynamic RBAC filter checking live permissions from DB for the user's current role (NFR-010).
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public class RequirePermissionAttribute : Attribute, IAsyncAuthorizationFilter
{
    public string PermissionCode { get; }

    public RequirePermissionAttribute(string permissionCode)
    {
        PermissionCode = permissionCode;
    }

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var user = context.HttpContext.User;
        if (user.Identity?.IsAuthenticated != true)
        {
            context.Result = new RedirectToActionResult("Login", "Account",
                new { returnUrl = context.HttpContext.Request.Path + context.HttpContext.Request.QueryString });
            return;
        }

        var userIdStr = user.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!long.TryParse(userIdStr, out var userId))
        {
            context.Result = new ForbidResult();
            return;
        }

        var db = context.HttpContext.RequestServices.GetRequiredService<StationeryDbContext>();
        var activeUser = await db.NguoiDungs
            .AsNoTracking()
            .Where(u => u.MaNguoiDung == userId)
            .Select(u => new { u.MaVaiTro, u.TrangThai })
            .FirstOrDefaultAsync();

        if (activeUser == null || activeUser.TrangThai != UserStatuses.HoatDong)
        {
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            context.Result = new RedirectToActionResult("Login", "Account", null);
            return;
        }

        var hasPerm = await db.VaiTroQuyens
            .AsNoTracking()
            .AnyAsync(vq => vq.MaVaiTro == activeUser.MaVaiTro && vq.Quyen.MaCodeQuyen == PermissionCode);

        if (!hasPerm)
        {
            context.Result = new RedirectToActionResult("AccessDenied", "Account", null);
        }
    }
}

public static class ClaimsPrincipalExtensions
{
    public static long GetUserId(this ClaimsPrincipal user)
    {
        var raw = user.FindFirstValue(ClaimTypes.NameIdentifier);
        return long.TryParse(raw, out var id) ? id : 0;
    }

    public static string GetRoleName(this ClaimsPrincipal user) =>
        user.FindFirstValue(ClaimTypes.Role) ?? string.Empty;

    public static bool HasPermissionClaim(this ClaimsPrincipal user, string code) =>
        user.HasClaim("Permission", code);
}

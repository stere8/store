using System.Net.Mail;
using System.Security.Cryptography;
using System.Text.Json;
using EStore.Api.Data;
using EStore.Api.Models;
using EStore.Api.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace EStore.Api.Endpoints;

public static class StoreStaffEndpoints
{
    public static void MapStoreStaffEndpoints(this WebApplication app)
    {
        var management = app.MapGroup("/api/vendor-portal/stores/{storeId:guid}/staff").WithTags("StoreStaffManagement");
        management.MapGet("", (HttpContext http, AppDbContext db, VendorAuthService auth, Guid storeId) =>
            WithOwner(http, db, auth, storeId, async (id, accounts) => Results.Ok(await accounts
                .OrderBy(x => x.Name).ThenBy(x => x.Id).Select(x => new StaffView(
                    x.Id, x.StoreId, x.Name, x.Email, x.CanEditProfile, x.Active)).ToListAsync())))
            .Produces<List<StaffView>>();
        management.MapPost("", (HttpContext http, AppDbContext db, VendorAuthService auth, Guid storeId, StaffCreate dto) =>
            WithOwner(http, db, auth, storeId, (id, _) => Create(db, auth, id, storeId, dto))).Produces<StaffView>(201);
        management.MapPut("/{staffId:guid}", (HttpContext http, AppDbContext db, VendorAuthService auth, Guid storeId, Guid staffId, StaffUpdate dto) =>
            WithOwner(http, db, auth, storeId, (_, accounts) => Update(db, auth, accounts, staffId, dto))).Produces<StaffView>();
        management.MapDelete("/{staffId:guid}", (HttpContext http, AppDbContext db, VendorAuthService auth, Guid storeId, Guid staffId) =>
            WithOwner(http, db, auth, storeId, async (_, accounts) =>
            {
                var version = Guid.NewGuid();
                var count = await accounts.Where(x => x.Id == staffId).ExecuteUpdateAsync(set => set
                    .SetProperty(x => x.Active, false).SetProperty(x => x.SessionVersion, version));
                return count == 0 ? Results.NotFound() : Results.NoContent();
            }));

        var staff = app.MapGroup("/api/store-staff").WithTags("StoreStaff");
        staff.MapPost("/login", Login).RequireRateLimiting("staff-login").Produces<StaffSession>();
        staff.MapGet("/me", async (HttpContext http, AppDbContext db, IDataProtectionProvider protection) =>
        {
            var actor = await Resolve(http, db, protection);
            if (actor is null) return Results.Unauthorized();
            http.Response.Headers.CacheControl = "no-store";
            return Results.Ok(new StaffIdentity(View(actor.Value.Account), actor.Value.Store));
        }).Produces<StaffIdentity>();
        staff.MapPatch("/store/profile", EditStoreProfile).Produces<StoreView>();
    }

    private static async Task<IResult> WithOwner(HttpContext http, AppDbContext db, VendorAuthService auth,
        Guid storeId, Func<Guid, IQueryable<StoreStaff>, Task<IResult>> action)
    {
        var owner = await VendorAuthEndpoints.ResolveVendorAsync(http, db, auth);
        if (owner is null) return Results.Unauthorized();
        if (!await StoreEndpoints.Directory(db).AnyAsync(s => s.Id == storeId && s.VendorId == owner.Id))
            return Results.NotFound();
        http.Response.Headers.CacheControl = "no-store";
        return await action(owner.Id, db.StoreStaffAccounts.Where(s => s.VendorId == owner.Id && s.StoreId == storeId));
    }

    private static async Task<IResult> Create(AppDbContext db, VendorAuthService auth, Guid vendorId, Guid storeId, StaffCreate dto)
    {
        var email = dto.Email?.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(dto.Name) || dto.Name.Trim().Length > 160 ||
            email is null || email.Length > 160 || !MailAddress.TryCreate(email, out var address) ||
            address.Address != email || !ValidPassword(dto.Password))
            return Results.BadRequest(new { error = "Provide a name, valid email and a password of 12–128 characters." });
        var password = auth.HashPassword(dto.Password);
        var account = new StoreStaff
        {
            TenantId = db.CurrentTenantId!, VendorId = vendorId, StoreId = storeId,
            Name = dto.Name.Trim(), Email = email, PasswordHash = password.PasswordHash,
            PasswordSalt = password.PasswordSalt, CanEditProfile = dto.CanEditProfile
        };
        db.StoreStaffAccounts.Add(account);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException ex) when (DatabaseErrors.IsUniqueViolation(ex))
        {
            return Results.Conflict(new { error = "That staff email already has an account in this mall." });
        }
        return Results.Json(View(account), statusCode: 201);
    }

    private static async Task<IResult> Update(AppDbContext db, VendorAuthService auth, IQueryable<StoreStaff> accounts,
        Guid staffId, StaffUpdate dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Name) || dto.Name.Trim().Length > 160 ||
            (dto.Password is not null && !ValidPassword(dto.Password)))
            return Results.BadRequest(new { error = "Provide a name and, to reset it, a password of 12–128 characters." });
        var account = await accounts.SingleOrDefaultAsync(x => x.Id == staffId);
        if (account is null) return Results.NotFound();
        if (dto.Password is not null)
        {
            var password = auth.HashPassword(dto.Password);
            account.PasswordHash = password.PasswordHash;
            account.PasswordSalt = password.PasswordSalt;
        }
        account.Name = dto.Name.Trim();
        account.Active = dto.Active;
        account.CanEditProfile = dto.CanEditProfile;
        account.SessionVersion = Guid.NewGuid();
        await db.SaveChangesAsync();
        return Results.Ok(View(account));
    }

    private static async Task<IResult> Login(HttpContext http, AppDbContext db, VendorAuthService auth,
        IDataProtectionProvider protection, StaffLogin dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Email) || dto.Email.Length > 160 || !ValidPassword(dto.Password))
            return Results.BadRequest(new { error = "Provide your staff email and password." });
        var email = dto.Email.Trim().ToLowerInvariant();
        var account = await db.StoreStaffAccounts.AsNoTracking().SingleOrDefaultAsync(x => x.Email == email && x.Active);
        if (account is null || !auth.VerifyPassword(dto.Password, account.PasswordHash, account.PasswordSalt))
            return Results.Unauthorized();
        var store = await FindStore(db, account);
        if (store is null) return Results.Unauthorized();
        var token = Protector(protection).Protect(JsonSerializer.Serialize(new StaffToken(
            account.Id, account.TenantId, account.SessionVersion)), TimeSpan.FromHours(12));
        http.Response.Headers.CacheControl = "no-store";
        return Results.Ok(new StaffSession(token, View(account), store));
    }

    private static async Task<(StoreStaff Account, StoreView Store)?> Resolve(
        HttpContext http, AppDbContext db, IDataProtectionProvider protection)
    {
        var authorization = http.Request.Headers.Authorization.FirstOrDefault();
        if (authorization is null || !authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            return null;
        StaffToken? token;
        try { token = JsonSerializer.Deserialize<StaffToken>(Protector(protection).Unprotect(authorization[7..].Trim())); }
        catch (Exception ex) when (ex is CryptographicException or JsonException or FormatException or ArgumentException)
        {
            return null;
        }
        if (token is null || token.TenantId != db.CurrentTenantId) return null;
        var account = await db.StoreStaffAccounts.AsNoTracking().SingleOrDefaultAsync(x =>
            x.Id == token.Id && x.SessionVersion == token.Version && x.Active);
        if (account is null) return null;
        var store = await FindStore(db, account);
        return store is null ? null : (account, store);
    }

    private static async Task<IResult> EditStoreProfile(HttpContext http, AppDbContext db,
        IDataProtectionProvider protection, StaffProfilePatch dto)
    {
        var actor = await Resolve(http, db, protection);
        if (actor is null) return Results.Unauthorized();
        var (account, store) = actor.Value;
        if (!account.CanEditProfile) return Results.StatusCode(403);
        if (dto.Description?.Length > 10000 || dto.LogoUrl?.Length > 2048 ||
            (!string.IsNullOrWhiteSpace(dto.LogoUrl) && !CategoryFormService.IsHttpsImageUrl(dto.LogoUrl.Trim())))
            return Results.BadRequest(new { error = "Provide a description of at most 10000 characters and an HTTPS logo URL." });

        var description = Clean(dto.Description);
        var logo = Clean(dto.LogoUrl);
        if (store.IsPrimary)
        {
            var vendor = await db.Vendors.SingleAsync(x => x.Id == account.VendorId);
            if (dto.Description is not null) vendor.Description = description;
            if (dto.LogoUrl is not null) vendor.LogoUrl = logo;
        }
        else
        {
            var branch = await db.VendorStores.SingleAsync(x => x.Id == account.StoreId && x.VendorId == account.VendorId);
            if (dto.Description is not null) branch.Description = description;
            if (dto.LogoUrl is not null) branch.LogoUrl = logo;
        }
        await db.SaveChangesAsync();
        return Results.Ok(await FindStore(db, account));
    }

    private static Task<StoreView?> FindStore(AppDbContext db, StoreStaff account) =>
        StoreEndpoints.Directory(db).SingleOrDefaultAsync(x =>
            x.Id == account.StoreId && x.VendorId == account.VendorId && x.Active);

    private static ITimeLimitedDataProtector Protector(IDataProtectionProvider provider) =>
        provider.CreateProtector("EStore.Api.StoreStaff.v1").ToTimeLimitedDataProtector();

    private static bool ValidPassword(string? password) =>
        password is { Length: >= 12 and <= 128 } && !string.IsNullOrWhiteSpace(password);
    private static string? Clean(string? field) => string.IsNullOrWhiteSpace(field) ? null : field.Trim();
    private static StaffView View(StoreStaff account) =>
        new(account.Id, account.StoreId, account.Name, account.Email, account.CanEditProfile, account.Active);
    private sealed record StaffToken(Guid Id, string TenantId, Guid Version);
}

public sealed record StaffCreate(string Name, string Email, string Password, bool CanEditProfile = false);
public sealed record StaffUpdate(string Name, bool Active, bool CanEditProfile, string? Password = null);
public sealed record StaffLogin(string Email, string Password);
public sealed record StaffProfilePatch(string? Description, string? LogoUrl);
public sealed record StaffView(Guid Id, Guid StoreId, string Name, string Email, bool CanEditProfile, bool Active);
public sealed record StaffIdentity(StaffView Account, StoreView Store);
public sealed record StaffSession(string AccessToken, StaffView Account, StoreView Store);

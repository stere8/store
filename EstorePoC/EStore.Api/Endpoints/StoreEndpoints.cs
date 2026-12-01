using EStore.Api.Data;
using EStore.Api.Models;
using EStore.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace EStore.Api.Endpoints;

public static class StoreEndpoints
{
    public static void MapStoreEndpoints(this WebApplication app)
    {
        var catalog = app.MapGroup("/api/stores").WithTags("Stores");
        catalog.MapGet("", Browse).Produces<StorePage>();
        catalog.MapGet("/{id:guid}", async (AppDbContext db, Guid id) =>
        {
            var store = await Directory(db).FirstOrDefaultAsync(s => s.Id == id && s.Active);
            return store is null ? Results.NotFound() : Results.Ok(store);
        }).Produces<StoreView>();

        var owner = app.MapGroup("/api/vendor-portal/stores").WithTags("VendorStores");
        owner.MapGet("", (HttpContext http, AppDbContext db, VendorAuthService auth) =>
            WithOwner(http, db, auth, id => List(db, id))).Produces<List<StoreView>>();
        owner.MapPost("", (HttpContext http, AppDbContext db, VendorAuthService auth, StoreWrite dto) =>
            WithOwner(http, db, auth, id => Save(db, id, dto))).Produces<StoreView>(201);
        owner.MapPut("/{storeId:guid}", (HttpContext http, AppDbContext db, VendorAuthService auth, Guid storeId, StoreWrite dto) =>
            WithOwner(http, db, auth, id => Save(db, id, dto, storeId))).Produces<StoreView>();
        owner.MapDelete("/{storeId:guid}", (HttpContext http, AppDbContext db, VendorAuthService auth, Guid storeId) =>
            WithOwner(http, db, auth, id => Deactivate(db, id, storeId)));

        var admin = app.MapGroup("/api/admin/vendors/{vendorId:guid}/stores")
            .WithTags("AdminStores").RequireAuthorization(AuthenticationSetup.Admin);
        admin.MapGet("", List).Produces<List<StoreView>>();
        admin.MapPost("", async (AppDbContext db, Guid vendorId, StoreWrite dto) =>
            await db.Vendors.AnyAsync(v => v.Id == vendorId)
                ? await Save(db, vendorId, dto) : Results.NotFound()).Produces<StoreView>(201);
        admin.MapPut("/{storeId:guid}", (AppDbContext db, Guid vendorId, Guid storeId, StoreWrite dto) =>
            Save(db, vendorId, dto, storeId)).Produces<StoreView>();
        admin.MapDelete("/{storeId:guid}", Deactivate);
    }

    internal static IQueryable<StoreView> Directory(AppDbContext db)
    {
        var primary = db.Vendors.AsNoTracking().Select(v => new
        {
            v.Id, VendorId = v.Id, Name = v.DisplayName, v.Description, v.LogoUrl, v.LocationId,
            LocationName = v.Location!.Name, v.Location.Floor, v.Location.Unit, IsPrimary = true,
            Active = v.Active && v.Verified, Enabled = true
        });
        var additional = db.VendorStores.AsNoTracking().Select(s => new
        {
            s.Id, s.VendorId, s.Name, s.Description, LogoUrl = s.LogoUrl ?? s.Vendor!.LogoUrl, s.LocationId,
            LocationName = s.Location!.Name, Floor = s.Floor ?? s.Location.Floor, Unit = s.Unit ?? s.Location.Unit,
            IsPrimary = false, Active = s.Active && s.Vendor!.Active && s.Vendor.Verified, Enabled = s.Active
        });
        return primary.Concat(additional).Select(s => new StoreView
        {
            Id = s.Id, VendorId = s.VendorId, Name = s.Name, Description = s.Description,
            LogoUrl = s.LogoUrl, LocationId = s.LocationId, LocationName = s.LocationName,
            Floor = s.Floor, Unit = s.Unit, IsPrimary = s.IsPrimary, Active = s.Active, Enabled = s.Enabled
        });
    }

    private static async Task<IResult> Browse(AppDbContext db, Guid? vendorId, Guid? locationId, int page = 1, int pageSize = 50)
    {
        if (page is < 1 or > 10000 || pageSize is < 1 or > 100) return Results.BadRequest();
        var query = Directory(db).Where(s => s.Active);
        if (vendorId.HasValue) query = query.Where(s => s.VendorId == vendorId);
        if (locationId.HasValue) query = query.Where(s => s.LocationId == locationId);
        var rows = await query.OrderBy(s => s.Name).ThenBy(s => s.Id)
            .Skip((page - 1) * pageSize).Take(pageSize + 1).ToListAsync();
        return Results.Ok(new StorePage(rows.Take(pageSize).ToList(), page, pageSize, rows.Count > pageSize));
    }

    private static async Task<IResult> WithOwner(HttpContext http, AppDbContext db, VendorAuthService auth, Func<Guid, Task<IResult>> action)
    {
        var vendor = await VendorAuthEndpoints.ResolveVendorAsync(http, db, auth);
        return vendor is null ? Results.Unauthorized() : await action(vendor.Id);
    }

    private static async Task<IResult> List(AppDbContext db, Guid vendorId)
    {
        var rows = await Directory(db).Where(s => s.VendorId == vendorId)
            .OrderByDescending(s => s.IsPrimary).ThenBy(s => s.Name).ThenBy(s => s.Id).ToListAsync();
        return rows.Count == 0 ? Results.NotFound() : Results.Ok(rows);
    }

    private static async Task<IResult> Save(AppDbContext db, Guid vendorId, StoreWrite dto, Guid? storeId = null)
    {
        var store = storeId.HasValue
            ? await db.VendorStores.FirstOrDefaultAsync(s => s.Id == storeId && s.VendorId == vendorId)
            : new VendorStore { TenantId = db.CurrentTenantId!, VendorId = vendorId };
        if (store is null) return Results.NotFound();
        if (string.IsNullOrWhiteSpace(dto.Name) || dto.Name.Trim().Length > 160 ||
            dto.Description?.Length > 10000 || dto.Floor?.Length > 80 || dto.Unit?.Length > 80 ||
            dto.LogoUrl?.Length > 2048 || (!string.IsNullOrWhiteSpace(dto.LogoUrl) &&
                !CategoryFormService.IsHttpsImageUrl(dto.LogoUrl.Trim())))
            return Results.BadRequest(new { error = "Provide a store name (1–160 characters) and valid profile fields." });
        if (dto.LocationId.HasValue && !await db.Locations.AnyAsync(l => l.Id == dto.LocationId))
            return Results.BadRequest(new { error = "Location not found in this mall." });

        store.Name = dto.Name.Trim();
        store.Description = Clean(dto.Description);
        store.LocationId = dto.LocationId;
        store.Floor = Clean(dto.Floor);
        store.Unit = Clean(dto.Unit);
        if (dto.LogoUrl is not null) store.LogoUrl = Clean(dto.LogoUrl);
        if (dto.Active.HasValue) store.Active = dto.Active.Value;
        if (!storeId.HasValue) db.VendorStores.Add(store);
        await db.SaveChangesAsync();
        var result = await Directory(db).SingleAsync(s => s.Id == store.Id);
        return storeId.HasValue ? Results.Ok(result) : Results.Created($"/api/stores/{store.Id}", result);
    }

    private static string? Clean(string? field) => string.IsNullOrWhiteSpace(field) ? null : field.Trim();

    private static async Task<IResult> Deactivate(AppDbContext db, Guid vendorId, Guid storeId)
    {
        var affected = await db.VendorStores.Where(s => s.Id == storeId && s.VendorId == vendorId)
            .ExecuteUpdateAsync(set => set.SetProperty(s => s.Active, false));
        return affected == 0 ? Results.NotFound() : Results.NoContent();
    }
}

public sealed class StoreView
{
    public Guid Id { get; init; }
    public Guid VendorId { get; init; }
    public string Name { get; init; } = null!;
    public string? Description { get; init; }
    public string? LogoUrl { get; init; }
    public Guid? LocationId { get; init; }
    public string? LocationName { get; init; }
    public string? Floor { get; init; }
    public string? Unit { get; init; }
    public bool IsPrimary { get; init; }
    public bool Active { get; init; }
    public bool Enabled { get; init; }
}

public sealed record StorePage(IReadOnlyList<StoreView> Items, int Page, int PageSize, bool HasMore);
public sealed record StoreWrite(string Name, string? Description = null, string? LogoUrl = null,
    Guid? LocationId = null, string? Floor = null, string? Unit = null, bool? Active = null);

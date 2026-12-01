using System.Text.Json;
using EStore.Api.Data;
using EStore.Api.Models;
using EStore.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace EStore.Api.Endpoints;

public static class DealEndpoints
{
    public static void MapDealEndpoints(this WebApplication app)
    {
        var catalog = app.MapGroup("/api/deals").WithTags("Deals");
        catalog.MapGet("", (AppDbContext db, TimeProvider clock, Guid? vendorId, int page = 1, int pageSize = 20) =>
            Page(db, Live(db, clock.GetUtcNow()), vendorId, page, pageSize, publicListing: true)).Produces<DealPage>();
        catalog.MapGet("/{id:guid}", async (AppDbContext db, TimeProvider clock, Guid id) =>
        {
            var deal = await Live(db, clock.GetUtcNow()).SingleOrDefaultAsync(d => d.Id == id);
            return deal is null ? Results.NotFound() : Results.Ok((await PublicViews(db, [deal]))[0]);
        }).Produces<DealView>();

        var owner = app.MapGroup("/api/vendor-portal/deals").WithTags("VendorDeals");
        owner.MapGet("", (HttpContext http, AppDbContext db, VendorAuthService auth, int page = 1, int pageSize = 20) =>
            WithVendor(http, db, auth, id => Page(db, Query(db), id, page, pageSize, publicListing: false))).Produces<DealPage>();
        owner.MapGet("/{id:guid}", (HttpContext http, AppDbContext db, VendorAuthService auth, Guid id) =>
            WithVendor(http, db, auth, async vendorId =>
            {
                var deal = await Query(db).SingleOrDefaultAsync(d => d.Id == id && d.VendorId == vendorId);
                return deal is null ? Results.NotFound() : Results.Ok(View(deal));
            })).Produces<DealView>();
        owner.MapPost("", (HttpContext http, AppDbContext db, VendorAuthService auth, DealWrite dto) =>
            WithVendor(http, db, auth, id => Save(db, id, dto))).Produces<DealView>(201);
        owner.MapPut("/{id:guid}", (HttpContext http, AppDbContext db, VendorAuthService auth, Guid id, DealWrite dto) =>
            WithVendor(http, db, auth, vendorId => Save(db, vendorId, dto, id))).Produces<DealView>();
        owner.MapDelete("/{id:guid}", (HttpContext http, AppDbContext db, VendorAuthService auth, Guid id) =>
            WithVendor(http, db, auth, async vendorId =>
            {
                var count = await db.VendorDeals.Where(d => d.Id == id && d.VendorId == vendorId)
                    .ExecuteUpdateAsync(set => set.SetProperty(d => d.Published, false));
                return count == 0 ? Results.NotFound() : Results.NoContent();
            }));
    }

    private static IQueryable<VendorDeal> Query(AppDbContext db) => db.VendorDeals.AsNoTracking().Include(d => d.Vendor);

    private static IQueryable<VendorDeal> Live(AppDbContext db, DateTimeOffset now) =>
        Query(db).Where(d => d.Published && d.StartsAt <= now && d.EndsAt > now && d.Vendor!.Active && d.Vendor.Verified);

    private static async Task<IResult> WithVendor(HttpContext http, AppDbContext db, VendorAuthService auth,
        Func<Guid, Task<IResult>> action)
    {
        var vendor = await VendorAuthEndpoints.ResolveVendorAsync(http, db, auth);
        return vendor is null ? Results.Unauthorized() : await action(vendor.Id);
    }

    private static async Task<IResult> Page(AppDbContext db, IQueryable<VendorDeal> query,
        Guid? vendorId, int page, int pageSize, bool publicListing)
    {
        if (page is < 1 or > 10000 || pageSize is < 1 or > 100) return Results.BadRequest();
        if (vendorId.HasValue) query = query.Where(d => d.VendorId == vendorId);
        var rows = await query.OrderByDescending(d => d.StartsAt).ThenBy(d => d.Id)
            .Skip((page - 1) * pageSize).Take(pageSize + 1).ToListAsync();
        var visible = rows.Take(pageSize).ToArray();
        var items = publicListing ? await PublicViews(db, visible) : visible.Select(View).ToArray();
        return Results.Ok(new DealPage(items, page, pageSize, rows.Count > pageSize));
    }

    private static DealView View(VendorDeal d) => new(d.Id, d.VendorId, d.Vendor!.DisplayName,
        d.Title, d.Description, d.ImageUrl, d.StartsAt, d.EndsAt, d.Published,
        JsonSerializer.Deserialize<Guid[]>(d.ProductIdsJson)!, JsonSerializer.Deserialize<Guid[]>(d.ServiceIdsJson)!);

    private static async Task<DealView[]> PublicViews(AppDbContext db, VendorDeal[] rows)
    {
        var views = rows.Select(View).ToArray();
        var productIds = views.SelectMany(x => x.ProductIds).Distinct().ToArray();
        var serviceIds = views.SelectMany(x => x.ServiceIds).Distinct().ToArray();
        var products = productIds.Length == 0 ? [] : await db.Products
            .Where(p => p.Active && productIds.Contains(p.Id)).Select(p => new { p.Id, p.VendorId }).ToListAsync();
        var services = serviceIds.Length == 0 ? [] : await db.ServiceOfferings
            .Where(s => s.Active && serviceIds.Contains(s.Id)).Select(s => new { s.Id, s.VendorId }).ToListAsync();
        var productOwners = products.ToDictionary(p => p.Id, p => p.VendorId);
        var serviceOwners = services.ToDictionary(s => s.Id, s => s.VendorId);
        return views.Select(v => v with
        {
            ProductIds = v.ProductIds.Where(id => productOwners.GetValueOrDefault(id) == v.VendorId).ToArray(),
            ServiceIds = v.ServiceIds.Where(id => serviceOwners.GetValueOrDefault(id) == v.VendorId).ToArray()
        }).ToArray();
    }

    private static async Task<IResult> Save(AppDbContext db, Guid vendorId, DealWrite dto, Guid? id = null)
    {
        var deal = id.HasValue ? await db.VendorDeals.SingleOrDefaultAsync(d => d.Id == id && d.VendorId == vendorId)
            : new VendorDeal { TenantId = db.CurrentTenantId!, VendorId = vendorId };
        if (deal is null) return Results.NotFound();
        if (string.IsNullOrWhiteSpace(dto.Title) || dto.Title.Trim().Length > 160 || dto.Description?.Length > 4000 ||
            dto.StartsAt == default || dto.EndsAt <= dto.StartsAt ||
            dto.ImageUrl?.Length > 2048 || (!string.IsNullOrWhiteSpace(dto.ImageUrl) &&
                !CategoryFormService.IsHttpsImageUrl(dto.ImageUrl.Trim())))
            return Results.BadRequest(new { error = "Provide a title, valid dates with end after start, and an HTTPS image URL." });
        if (dto.ProductIds?.Length > 40 || dto.ServiceIds?.Length > 40)
            return Results.BadRequest(new { error = "A deal may link no more than 40 products and 40 services." });
        var products = dto.ProductIds?.Distinct().ToArray() ?? [];
        var services = dto.ServiceIds?.Distinct().ToArray() ?? [];
        if ((products.Length > 0 && await db.Products.CountAsync(p =>
                p.VendorId == vendorId && p.Active && products.Contains(p.Id)) != products.Length) ||
            (services.Length > 0 && await db.ServiceOfferings.CountAsync(s =>
                s.VendorId == vendorId && s.Active && services.Contains(s.Id)) != services.Length))
            return Results.BadRequest(new { error = "All linked listings must be active and owned by this vendor." });

        deal.Title = dto.Title.Trim();
        deal.Description = dto.Description?.Trim();
        deal.ImageUrl = ProductCatalogService.NormalizeImageUrl(dto.ImageUrl);
        deal.StartsAt = dto.StartsAt.ToUniversalTime();
        deal.EndsAt = dto.EndsAt.ToUniversalTime();
        deal.Published = dto.Published;
        deal.ProductIdsJson = JsonSerializer.Serialize(products);
        deal.ServiceIdsJson = JsonSerializer.Serialize(services);
        if (!id.HasValue) db.VendorDeals.Add(deal);
        await db.SaveChangesAsync();
        var view = View(await Query(db).SingleAsync(d => d.Id == deal.Id));
        return id.HasValue ? Results.Ok(view) : Results.Created($"/api/vendor-portal/deals/{deal.Id}", view);
    }
}

public sealed record DealWrite(string Title, DateTimeOffset StartsAt, DateTimeOffset EndsAt, string? Description = null,
    string? ImageUrl = null, bool Published = false, Guid[]? ProductIds = null, Guid[]? ServiceIds = null);
public sealed record DealView(Guid Id, Guid VendorId, string VendorName, string Title, string? Description, string? ImageUrl,
    DateTimeOffset StartsAt, DateTimeOffset EndsAt, bool Published, Guid[] ProductIds, Guid[] ServiceIds);
public sealed record DealPage(IReadOnlyList<DealView> Items, int Page, int PageSize, bool HasMore);

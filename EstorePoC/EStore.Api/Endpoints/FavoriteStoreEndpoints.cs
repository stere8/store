using EStore.Api.Data;
using EStore.Api.Models;
using EStore.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace EStore.Api.Endpoints;

public static class FavoriteStoreEndpoints
{
    public static void MapFavoriteStoreEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/me/favorite-stores").WithTags("FavoriteStores")
            .RequireAuthorization(AuthenticationSetup.Customer);
        group.MapGet("", List).Produces<FavoriteStorePage>();
        group.MapPut("/{storeId:guid}", Add).Produces(204);
        group.MapDelete("/{storeId:guid}", Remove).Produces(204);
    }

    private static async Task<Guid?> CustomerId(HttpContext http, AppDbContext db)
    {
        http.Response.Headers.CacheControl = "no-store";
        var subject = await StoreIdentity.CustomerSubjectAsync(http);
        if (subject is null) return null;
        return await db.Customers.AsNoTracking().Where(c => c.Username == subject && !c.IsArchived)
            .Select(c => (Guid?)c.Id).SingleOrDefaultAsync();
    }

    private static async Task<IResult> List(HttpContext http, AppDbContext db, int page = 1, int pageSize = 25)
    {
        var customerId = await CustomerId(http, db);
        if (customerId is null) return Results.Unauthorized();
        if (page is < 1 or > 10000 || pageSize is < 1 or > 100) return Results.BadRequest();
        var visible = StoreEndpoints.Directory(db).Where(s => s.Active);
        var items = await db.FavoriteStores.AsNoTracking().Where(f => f.CustomerId == customerId)
            .Join(visible, f => f.StoreId, s => s.Id, (f, s) => new { f.SavedAt, f.StoreId, Store = s })
            .OrderByDescending(f => f.SavedAt).ThenBy(f => f.StoreId)
            .Skip((page - 1) * pageSize).Take(pageSize + 1).ToListAsync();
        return Results.Ok(new FavoriteStorePage(items.Take(pageSize).Select(f => new FavoriteStoreView(f.SavedAt, f.Store))
            .ToArray(), page, pageSize, items.Count > pageSize));
    }

    private static async Task<IResult> Add(HttpContext http, AppDbContext db, TimeProvider clock, Guid storeId)
    {
        var customerId = await CustomerId(http, db);
        if (customerId is null) return Results.Unauthorized();
        if (!await StoreEndpoints.Directory(db).AnyAsync(s => s.Id == storeId && s.Active))
            return Results.NotFound();
        if (await db.FavoriteStores.AnyAsync(f => f.CustomerId == customerId && f.StoreId == storeId))
            return Results.NoContent();
        db.FavoriteStores.Add(new FavoriteStore
        {
            TenantId = db.CurrentTenantId!, CustomerId = customerId.Value, StoreId = storeId, SavedAt = clock.GetUtcNow()
        });
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException ex) when (DatabaseErrors.IsUniqueViolation(ex))
        {
            // A concurrent save already added this customer's favorite.
        }
        return Results.NoContent();
    }

    private static async Task<IResult> Remove(HttpContext http, AppDbContext db, Guid storeId)
    {
        var customerId = await CustomerId(http, db);
        if (customerId is null) return Results.Unauthorized();
        await db.FavoriteStores.Where(f => f.CustomerId == customerId && f.StoreId == storeId).ExecuteDeleteAsync();
        return Results.NoContent();
    }
}

public sealed record FavoriteStoreView(DateTimeOffset SavedAt, StoreView Store);
public sealed record FavoriteStorePage(IReadOnlyList<FavoriteStoreView> Items, int Page, int PageSize, bool HasMore);

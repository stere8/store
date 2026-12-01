using EStore.Api.Data;
using EStore.Api.Models;
using EStore.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace EStore.Api.Endpoints;

public static class DiscountEndpoints
{
    public static void MapDiscountEndpoints(this WebApplication app)
    {
        var owner = app.MapGroup("/api/vendor-portal/discounts").WithTags("VendorDiscounts");
        owner.MapGet("", (HttpContext http, AppDbContext db, VendorAuthService auth, int page = 1, int pageSize = 25) =>
            WithVendor(http, db, auth, async vendorId =>
            {
                if (page is < 1 or > 10000 || pageSize is < 1 or > 100) return Results.BadRequest();
                var rows = await db.VendorDiscounts.AsNoTracking().Where(d => d.VendorId == vendorId)
                    .OrderByDescending(d => d.StartsAt).ThenBy(d => d.Id).Skip((page - 1) * pageSize)
                    .Take(pageSize + 1).ToListAsync();
                return Results.Ok(new DiscountPage(rows.Take(pageSize).Select(View).ToArray(), page, pageSize, rows.Count > pageSize));
            })).Produces<DiscountPage>();
        owner.MapGet("/{id:guid}", (HttpContext http, AppDbContext db, VendorAuthService auth, Guid id) =>
            WithVendor(http, db, auth, async vendorId =>
            {
                var rule = await db.VendorDiscounts.AsNoTracking().SingleOrDefaultAsync(d => d.Id == id && d.VendorId == vendorId);
                return rule is null ? Results.NotFound() : Results.Ok(View(rule));
            })).Produces<DiscountView>();
        owner.MapPost("", (HttpContext http, AppDbContext db, VendorAuthService auth, DiscountWrite dto) =>
            WithVendor(http, db, auth, vendorId => Save(db, vendorId, dto))).Produces<DiscountView>(201);
        owner.MapPut("/{id:guid}", (HttpContext http, AppDbContext db, VendorAuthService auth, Guid id, DiscountWrite dto) =>
            WithVendor(http, db, auth, vendorId => Save(db, vendorId, dto, id))).Produces<DiscountView>();
        owner.MapDelete("/{id:guid}", (HttpContext http, AppDbContext db, VendorAuthService auth, Guid id) =>
            WithVendor(http, db, auth, async vendorId =>
            {
                var count = await db.VendorDiscounts.Where(d => d.Id == id && d.VendorId == vendorId)
                    .ExecuteUpdateAsync(set => set.SetProperty(d => d.Active, false));
                return count == 0 ? Results.NotFound() : Results.NoContent();
            }));
    }

    private static async Task<IResult> WithVendor(HttpContext http, AppDbContext db, VendorAuthService auth,
        Func<Guid, Task<IResult>> action)
    {
        var vendor = await VendorAuthEndpoints.ResolveVendorAsync(http, db, auth);
        return vendor is null ? Results.Unauthorized() : await action(vendor.Id);
    }

    private static async Task<IResult> Save(AppDbContext db, Guid vendorId, DiscountWrite dto, Guid? id = null)
    {
        var rule = id.HasValue ? await db.VendorDiscounts.SingleOrDefaultAsync(d => d.Id == id && d.VendorId == vendorId)
            : new VendorDiscount { TenantId = db.CurrentTenantId!, VendorId = vendorId };
        if (rule is null) return Results.NotFound();
        if (dto.Target is not (DiscountTarget.Product or DiscountTarget.Service) || dto.TargetId == Guid.Empty ||
            dto.Type is not (DiscountType.Percentage or DiscountType.FixedAmount) ||
            dto.StartsAt == default || dto.EndsAt <= dto.StartsAt)
            return Results.BadRequest(new { error = "Provide target, targetId, type and valid start/end dates." });
        if (dto.Value <= 0 || (dto.Type == DiscountType.Percentage
                ? dto.Value > 100 || decimal.Round(dto.Value, 2) != dto.Value
                : ServiceFeeCalculator.Validate(dto.Value).Count > 0))
            return Results.BadRequest(new { error = "Use a percentage above 0 and up to 100 (two decimals), or a positive whole RWF amount." });
        var owned = dto.Target == DiscountTarget.Product
            ? await db.Products.AnyAsync(p => p.Id == dto.TargetId && p.VendorId == vendorId && p.Active)
            : await db.ServiceOfferings.AnyAsync(s => s.Id == dto.TargetId && s.VendorId == vendorId && s.Active);
        if (!owned) return Results.BadRequest(new { error = "The target must be an active listing owned by this vendor." });
        rule.TargetId = dto.TargetId;
        rule.Target = dto.Target.Value;
        rule.Type = dto.Type.Value;
        rule.Value = dto.Value;
        rule.StartsAt = dto.StartsAt.ToUniversalTime();
        rule.EndsAt = dto.EndsAt.ToUniversalTime();
        if (dto.Active.HasValue) rule.Active = dto.Active.Value;
        if (!id.HasValue) db.VendorDiscounts.Add(rule);
        await db.SaveChangesAsync();
        return id.HasValue ? Results.Ok(View(rule)) : Results.Created($"/api/vendor-portal/discounts/{rule.Id}", View(rule));
    }

    private static DiscountView View(VendorDiscount d) =>
        new(d.Id, d.Target, d.TargetId, d.Type, d.Value, d.StartsAt, d.EndsAt, d.Active);
}

public sealed record DiscountWrite(DiscountTarget? Target, Guid TargetId, DiscountType? Type, decimal Value,
    DateTimeOffset StartsAt, DateTimeOffset EndsAt, bool? Active = null);
public sealed record DiscountView(Guid Id, DiscountTarget Target, Guid TargetId, DiscountType Type, decimal Value,
    DateTimeOffset StartsAt, DateTimeOffset EndsAt, bool Active);
public sealed record DiscountPage(IReadOnlyList<DiscountView> Items, int Page, int PageSize, bool HasMore);

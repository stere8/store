using EStore.Api.Data;
using EStore.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace EStore.Api.Services;

public sealed class DiscountPricing(AppDbContext db, TimeProvider clock)
{
    public Task<Dictionary<Guid, DiscountedPrice>> ForProducts(IEnumerable<Product> products, DateTimeOffset? at = null) =>
        Calculate(DiscountTarget.Product, products.Select(p => new Listing(p.Id, p.VendorId, p.Price)), at);

    public Task<Dictionary<Guid, DiscountedPrice>> ForServices(IEnumerable<ServiceOffering> services, DateTimeOffset? at = null) =>
        Calculate(DiscountTarget.Service, services.Select(s => new Listing(s.Id, s.VendorId, s.Price)), at);

    public static decimal Effective(Dictionary<Guid, DiscountedPrice> discounts, Guid id, decimal basePrice) =>
        discounts.TryGetValue(id, out var quote) ? quote.Price : basePrice;

    public async Task<ShoppingCart> RefreshCartView(ShoppingCart cart)
    {
        if (!cart.IsActive) return cart;
        var products = cart.Items.Select(i => i.Product).OfType<Product>();
        var discounts = await ForProducts(products);
        foreach (var item in cart.Items)
        {
            if (item.Product is not { Active: true } product) continue;
            item.UnitPrice = Effective(discounts, product.Id, product.Price);
            item.LineTotal = item.UnitPrice * item.Quantity;
        }
        return cart;
    }

    private async Task<Dictionary<Guid, DiscountedPrice>> Calculate(DiscountTarget target,
        IEnumerable<Listing> source, DateTimeOffset? at)
    {
        var eligible = source.Where(x => x.Price > 0 && x.Price <= ServiceFeeCalculator.MaxAmount &&
            x.Price == decimal.Truncate(x.Price)).DistinctBy(x => x.Id).ToDictionary(x => x.Id);
        if (eligible.Count == 0) return [];
        var ids = eligible.Keys.ToArray();
        var now = at ?? clock.GetUtcNow();
        var rules = await db.VendorDiscounts.AsNoTracking().Where(d =>
            d.Target == target && d.Active && d.StartsAt <= now && d.EndsAt > now && ids.Contains(d.TargetId) &&
            d.Vendor!.Active && d.Vendor.Verified).ToListAsync();
        var results = new Dictionary<Guid, DiscountedPrice>();
        foreach (var rule in rules.OrderBy(r => r.Id))
        {
            var listing = eligible[rule.TargetId];
            if (listing.VendorId != rule.VendorId) continue;
            var amount = rule.Type == DiscountType.Percentage
                ? decimal.Round(listing.Price * rule.Value / 100m, 0, MidpointRounding.AwayFromZero)
                : rule.Value;
            amount = Math.Min(amount, listing.Price);
            if (amount <= 0) continue;
            var price = listing.Price - amount;
            if (results.TryGetValue(listing.Id, out var current) && current.Price <= price) continue;
            results[listing.Id] = new DiscountedPrice(rule.Id, listing.Price, price, amount, rule.EndsAt);
        }
        return results;
    }

    private sealed record Listing(Guid Id, Guid VendorId, decimal Price);
}

public sealed record DiscountedPrice(Guid DiscountId, decimal OriginalPrice, decimal Price,
    decimal DiscountAmount, DateTimeOffset EndsAt);

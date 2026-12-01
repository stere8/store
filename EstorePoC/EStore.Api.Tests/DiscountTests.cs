using System.Net;
using System.Net.Http.Json;
using EStore.Api.Data;
using EStore.Api.Models;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EStore.Api.Tests;

public sealed partial class StoreFeatureTests
{
    [PostgresFact]
    public async Task DiscountsApplyAtSaleAndBookingWithoutChangingBaseOrHistoricalPrices()
    {
        using var fixture = new Fixture();
        using var owner = await fixture.Owner();
        using var other = await fixture.Owner();
        var (customer, customerId) = await fixture.Customer("discount", "+250788000811");
        using var customerSession = customer;
        using var scope = fixture.Scope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var category = new Category { Id = Guid.NewGuid(), TenantId = Fixture.Tenant, Name = "Discount fixture", Active = true };
        var product = new Product
        {
            TenantId = Fixture.Tenant, VendorId = owner.VendorId, Name = "Discount fixture",
            Price = 10000, StockQuantity = 8, CategoryId = category.Id
        };
        db.Categories.Add(category);
        db.Products.Add(product);
        await db.SaveChangesAsync();

        const string discounts = "/api/vendor-portal/discounts";
        var now = DateTimeOffset.UtcNow;
        var discount = new
        {
            target = "Product", targetId = product.Id, type = "Percentage", value = 20,
            startsAt = now.AddHours(-1), endsAt = now.AddHours(1)
        };
        Assert.Equal(HttpStatusCode.BadRequest, (await other.Http.PostAsJsonAsync(discounts, discount)).StatusCode);
        var offer = await Read(await owner.Http.PostAsJsonAsync(discounts, discount), HttpStatusCode.Created);
        var offerId = offer.GetProperty("id").GetGuid();
        await Read(await owner.Http.PostAsJsonAsync(discounts, new
        {
            discount.target, discount.targetId, type = "FixedAmount", value = 500,
            discount.startsAt, discount.endsAt
        }), HttpStatusCode.Created);
        var catalog = await Read(await customer.GetAsync($"/api/products/{product.Id}"), HttpStatusCode.OK);
        Assert.Equal(8000, catalog.GetProperty("price").GetDecimal());
        Assert.Equal(10000, catalog.GetProperty("discount").GetProperty("originalPrice").GetDecimal());
        var cart = await Read(await customer.PostAsJsonAsync("/api/carts/ensure", new { customerId }), HttpStatusCode.OK);
        var cartId = cart.GetProperty("id").GetGuid();
        var populated = await Read(await customer.PostAsJsonAsync($"/api/carts/{cartId}/items", new { productId = product.Id, quantity = 2 }), HttpStatusCode.OK);
        Assert.Equal(16000, populated.GetProperty("items")[0].GetProperty("lineTotal").GetDecimal());
        var quote = await Read(await customer.GetAsync($"/api/carts/{cartId}/service-fee"), HttpStatusCode.OK);
        Assert.Equal(16000, quote.GetProperty("subtotal").GetDecimal());
        Assert.Equal(160, quote.GetProperty("serviceFeeAmount").GetDecimal());
        var reservation = await Read(await customer.PostAsJsonAsync("/api/reservations", new
        {
            vendorId = owner.VendorId, customerName = "Test shopper discount", customerPhone = "+250788000811",
            items = new[] { new { productId = product.Id, quantity = 2 } }
        }), HttpStatusCode.Created);
        Assert.Equal(16000, reservation.GetProperty("totalAmount").GetDecimal());
        Assert.Equal(HttpStatusCode.NoContent, (await owner.Http.DeleteAsync($"{discounts}/{offerId}")).StatusCode);
        var current = await Read(await customer.GetAsync($"/api/carts/{cartId}"), HttpStatusCode.OK);
        Assert.Equal(19000, current.GetProperty("items")[0].GetProperty("lineTotal").GetDecimal());
        await db.Entry(product).ReloadAsync();
        Assert.Equal(10000, product.Price);
        var reservationId = reservation.GetProperty("id").GetGuid();
        var stored = await db.Reservations.FindAsync(reservationId);
        Assert.Equal(16000, stored!.TotalAmount);

        var service = await Read(await owner.Http.PostAsJsonAsync("/api/vendor-portal/services", new
        {
            name = "Discounted appointment", categoryId = category.Id, price = 5000, durationMinutes = 30
        }), HttpStatusCode.Created);
        var serviceId = service.GetProperty("id").GetGuid();
        await Read(await owner.Http.PostAsJsonAsync(discounts, new
        {
            target = "Service", targetId = serviceId, type = "FixedAmount", value = 1000,
            startsAt = now.AddHours(-1), endsAt = now.AddHours(1)
        }), HttpStatusCode.Created);
        var day = DateOnly.FromDateTime(now.UtcDateTime).AddDays(3);
        await Read(await owner.Http.PutAsJsonAsync("/api/vendor-portal/service-schedule", new
        {
            timeZone = "Africa/Kigali",
            windows = new[] { new { dayOfWeek = (int)day.DayOfWeek, startTime = "09:00", endTime = "14:00" } }
        }), HttpStatusCode.OK);
        var offerDetail = await Read(await customer.GetAsync($"/api/services/{serviceId}"), HttpStatusCode.OK);
        Assert.Equal(4000, offerDetail.GetProperty("price").GetDecimal());
        var booking = await Read(await customer.PostAsJsonAsync("/api/service-bookings", new
        {
            serviceId, startsAt = day.ToString("yyyy-MM-dd") + "T09:00:00+02:00", clientBookingId = Guid.NewGuid()
        }), HttpStatusCode.Created);
        Assert.Equal(4000, booking.GetProperty("price").GetDecimal());
    }
}

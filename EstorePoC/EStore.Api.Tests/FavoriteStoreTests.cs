using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace EStore.Api.Tests;

public sealed partial class StoreFeatureTests
{
    [PostgresFact]
    public async Task StoreFavoritesArePrivateAndResilientToRetriesAndStoreDeactivation()
    {
        using var fixture = new Fixture();
        using var owner = await fixture.Owner();
        using var anonymous = fixture.Client();
        var (first, _) = await fixture.Customer("first-favorite", "+250788000821");
        var (second, _) = await fixture.Customer("second-favorite", "+250788000822");
        using var firstSession = first;
        using var secondSession = second;
        const string favorites = "/api/me/favorite-stores";
        var store = await Read(await owner.Http.PostAsJsonAsync("/api/vendor-portal/stores",
            new { name = "North storefront" }), HttpStatusCode.Created);
        var storeId = store.GetProperty("id").GetGuid();
        var path = $"{favorites}/{storeId}";
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PutAsync(path, null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await first.PutAsync(path, null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await first.PutAsync(path, null)).StatusCode);
        var list = await Read(await first.GetAsync(favorites), HttpStatusCode.OK);
        Assert.Equal(storeId, Assert.Single(list.GetProperty("items").EnumerateArray())
            .GetProperty("store").GetProperty("id").GetGuid());
        var otherList = await Read(await second.GetAsync(favorites), HttpStatusCode.OK);
        Assert.Empty(otherList.GetProperty("items").EnumerateArray());
        Assert.Equal(HttpStatusCode.NoContent, (await owner.Http.DeleteAsync($"/api/vendor-portal/stores/{storeId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await second.PutAsync(path, null)).StatusCode);
        var hidden = await Read(await first.GetAsync(favorites), HttpStatusCode.OK);
        Assert.Empty(hidden.GetProperty("items").EnumerateArray());
        Assert.Equal(HttpStatusCode.NoContent, (await first.DeleteAsync(path)).StatusCode);
        await Read(await owner.Http.PutAsJsonAsync($"/api/vendor-portal/stores/{storeId}",
            new { name = "North storefront", active = true }), HttpStatusCode.OK);
        var removed = await Read(await first.GetAsync(favorites), HttpStatusCode.OK);
        Assert.Empty(removed.GetProperty("items").EnumerateArray());
    }
}

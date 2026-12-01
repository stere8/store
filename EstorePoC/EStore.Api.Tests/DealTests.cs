using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace EStore.Api.Tests;

public sealed partial class StoreFeatureTests
{
    [PostgresFact]
    public async Task DealsAppearOnlyWhenPublishedAndInTheirSchedule()
    {
        using var fixture = new Fixture();
        using var owner = await fixture.Owner();
        using var other = await fixture.Owner();
        using var shopper = fixture.Client();
        var now = DateTimeOffset.UtcNow;
        const string route = "/api/vendor-portal/deals";
        var draft = await Read(await owner.Http.PostAsJsonAsync(route, new
        {
            title = "Weekend offer", startsAt = now.AddHours(-1), endsAt = now.AddHours(1)
        }), HttpStatusCode.Created);
        var id = draft.GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NotFound, (await shopper.GetAsync($"/api/deals/{id}")).StatusCode);
        var update = new { title = "Weekend offer", startsAt = now.AddHours(-1), endsAt = now.AddHours(1), published = true };
        Assert.Equal(HttpStatusCode.NotFound, (await other.Http.PutAsJsonAsync($"{route}/{id}", update)).StatusCode);
        await Read(await owner.Http.PutAsJsonAsync($"{route}/{id}", update), HttpStatusCode.OK);
        Assert.Equal(HttpStatusCode.OK, (await shopper.GetAsync($"/api/deals/{id}")).StatusCode);
        await Read(await owner.Http.PutAsJsonAsync($"{route}/{id}", new
        {
            title = "Future offer", startsAt = now.AddDays(1), endsAt = now.AddDays(2), published = true
        }), HttpStatusCode.OK);
        Assert.Equal(HttpStatusCode.NotFound, (await shopper.GetAsync($"/api/deals/{id}")).StatusCode);
    }
}

using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace EStore.Api.Tests;

public sealed partial class StoreFeatureTests
{
    [PostgresFact]
    public async Task StaffHasSeparateStoreAccessAndRevocationInvalidatesSession()
    {
        using var fixture = new Fixture();
        using var owner = await fixture.Owner();
        using var staff = fixture.Client();
        var store = await Read(await owner.Http.PostAsJsonAsync("/api/vendor-portal/stores",
            new { name = "North storefront" }), HttpStatusCode.Created);
        var storeId = store.GetProperty("id").GetGuid();
        var management = $"/api/vendor-portal/stores/{storeId}/staff";
        const string email = "staff@example.invalid";
        const string password = "staff-only-test-password";
        var account = await Read(await owner.Http.PostAsJsonAsync(management,
            new { name = "North associate", email, password, canEditProfile = true }), HttpStatusCode.Created);
        var accountId = account.GetProperty("id").GetGuid();
        Assert.False(account.TryGetProperty("passwordHash", out _));
        var login = await Read(await staff.PostAsJsonAsync("/api/store-staff/login", new { email, password }), HttpStatusCode.OK);
        staff.DefaultRequestHeaders.Authorization = new("Bearer", login.GetProperty("accessToken").GetString());
        var me = await Read(await staff.GetAsync("/api/store-staff/me"), HttpStatusCode.OK);
        Assert.Equal(storeId, me.GetProperty("store").GetProperty("id").GetGuid());
        Assert.Equal(HttpStatusCode.Unauthorized, (await staff.GetAsync(management)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await staff.GetAsync("/api/vendor-portal/products")).StatusCode);
        await Read(await staff.PatchAsJsonAsync("/api/store-staff/store/profile", new { description = "North only" }), HttpStatusCode.OK);
        var primary = await Read(await staff.GetAsync($"/api/stores/{owner.VendorId}"), HttpStatusCode.OK);
        Assert.Null(primary.GetProperty("description").GetString());
        Assert.Equal(HttpStatusCode.NoContent, (await owner.Http.DeleteAsync($"{management}/{accountId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await staff.GetAsync("/api/store-staff/me")).StatusCode);
    }
}

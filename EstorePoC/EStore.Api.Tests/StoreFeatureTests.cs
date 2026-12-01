using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using EStore.Api.Data;
using EStore.Api.Models;
using EStore.Api.Services;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace EStore.Api.Tests;

public sealed partial class StoreFeatureTests
{
    [PostgresFact]
    public async Task StoreDirectoryPreservesPrimaryAndIsolatesAdditionalLocations()
    {
        using var fixture = new Fixture();
        using var owner = await fixture.Owner();
        using var other = await fixture.Owner();
        using var shopper = fixture.Client();
        using var otherTenant = fixture.Client("chic-complex");
        var vendorId = owner.VendorId;
        var result = await Read(await owner.Http.PostAsJsonAsync("/api/vendor-portal/stores",
            new { name = "North storefront", floor = "1", unit = "A14" }), HttpStatusCode.Created);
        var storeId = result.GetProperty("id").GetGuid();
        var list = await Read(await shopper.GetAsync($"/api/stores?vendorId={vendorId}"), HttpStatusCode.OK);
        Assert.Equal(2, list.GetProperty("items").GetArrayLength());
        Assert.Contains(list.GetProperty("items").EnumerateArray(),
            item => item.GetProperty("id").GetGuid() == vendorId && item.GetProperty("isPrimary").GetBoolean());
        Assert.Equal("A14", (await Read(await shopper.GetAsync($"/api/stores/{storeId}"), HttpStatusCode.OK))
            .GetProperty("unit").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await otherTenant.GetAsync($"/api/stores/{storeId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.Http.DeleteAsync($"/api/vendor-portal/stores/{storeId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.Http.DeleteAsync($"/api/vendor-portal/stores/{storeId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await shopper.GetAsync($"/api/stores/{storeId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await shopper.GetAsync($"/api/stores/{vendorId}")).StatusCode);
    }

    private static async Task<JsonElement> Read(HttpResponseMessage response, HttpStatusCode expected)
    {
        using (response)
        {
            var body = await response.Content.ReadAsStringAsync();
            Assert.True(response.StatusCode == expected, $"Expected {expected}, got {response.StatusCode}: {body}");
            return JsonSerializer.Deserialize<JsonElement>(body);
        }
    }

    private sealed class Fixture : IDisposable
    {
        internal const string Tenant = "kigali-city-mall";
        private readonly RSA rsa = RSA.Create(2048);
        private readonly Dictionary<string, string?> previous;
        private readonly WebApplicationFactory<Program> app = new();

        public Fixture()
        {
            var source = new Uri(Environment.GetEnvironmentVariable("ESTORE_TEST_DATABASE_URL")!);
            var settings = new Dictionary<string, string?>
            {
                ["DATABASE_URL"] = new UriBuilder(source) { Path = "/estore_features_" + Guid.NewGuid().ToString("N") }.Uri.ToString(),
                ["SEED_DEMO_DATA"] = "false",
                ["CLERK_JWT_ISSUER"] = "https://marketplace-feature-tests.invalid",
                ["CLERK_JWT_KEY"] = rsa.ExportSubjectPublicKeyInfoPem(),
                ["CLERK_AUTHORIZED_PARTIES"] = "http://localhost:3000"
            };
            previous = settings.Keys.ToDictionary(key => key, Environment.GetEnvironmentVariable);
            foreach (var (key, value) in settings) Environment.SetEnvironmentVariable(key, value);
        }

        public HttpClient Client(string tenant = Tenant)
        {
            var client = app.CreateClient();
            client.DefaultRequestHeaders.Add("X-Tenant-Id", tenant);
            return client;
        }

        public IServiceScope Scope() => app.Services.CreateScope();

        public async Task<(HttpClient Http, Guid Id)> Customer(string suffix, string phone)
        {
            var client = Client();
            var subject = "user_test_" + suffix;
            var token = new JwtSecurityToken("https://marketplace-feature-tests.invalid", null,
                [new Claim("sub", subject), new Claim("azp", "http://localhost:3000")],
                DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(10),
                new SigningCredentials(new RsaSecurityKey(rsa), SecurityAlgorithms.RsaSha256));
            client.DefaultRequestHeaders.Authorization = new("Bearer", new JwtSecurityTokenHandler().WriteToken(token));
            var profile = await Read(await client.PostAsJsonAsync("/api/customers", new
            {
                username = subject, fullName = "Test shopper " + suffix, phoneNumber = phone,
                email = suffix + "@example.invalid"
            }), HttpStatusCode.Created);
            return (client, profile.GetProperty("id").GetGuid());
        }

        public async Task<OwnerClient> Owner()
        {
            var http = Client();
            using var scope = Scope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var auth = scope.ServiceProvider.GetRequiredService<VendorAuthService>();
            var vendor = new Vendor
            {
                Id = Guid.NewGuid(), TenantId = Tenant, DisplayName = "Test business",
                LegalName = "Test Business Ltd", ContactPhone = "+250700000000",
                AccountEmail = $"{Guid.NewGuid():N}@example.invalid", Verified = true
            };
            db.Vendors.Add(vendor);
            await db.SaveChangesAsync();
            http.DefaultRequestHeaders.Add("X-Vendor-Access-Token", auth.CreateAccessToken(vendor.Id, Tenant, vendor.AccountEmail));
            return new OwnerClient(http, vendor.Id);
        }

        public void Dispose()
        {
            app.Dispose();
            rsa.Dispose();
            foreach (var (key, value) in previous) Environment.SetEnvironmentVariable(key, value);
        }
    }

    private sealed record OwnerClient(HttpClient Http, Guid VendorId) : IDisposable
    {
        public void Dispose() => Http.Dispose();
    }
}

using EStore.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace EStore.Api.Data;

public partial class AppDbContext
{
    public DbSet<VendorStore> VendorStores => Set<VendorStore>();

    private void ConfigureStoreModels(ModelBuilder model)
    {
        model.Entity<VendorStore>(e =>
        {
            e.HasOne(s => s.Vendor).WithMany().HasForeignKey(s => s.VendorId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(s => s.Location).WithMany().HasForeignKey(s => s.LocationId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(s => new { s.TenantId, s.VendorId, s.Active });
            e.HasQueryFilter(s => CurrentTenantId == null || s.TenantId == CurrentTenantId);
        });
    }
}

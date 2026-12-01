using EStore.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace EStore.Api.Data;

public partial class AppDbContext
{
    public DbSet<VendorDeal> VendorDeals => Set<VendorDeal>();

    private void ConfigureDeals(ModelBuilder model)
    {
        model.Entity<VendorDeal>(e =>
        {
            e.HasOne(x => x.Vendor).WithMany().HasForeignKey(x => x.VendorId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.TenantId, x.VendorId, x.StartsAt });
            e.HasIndex(x => new { x.TenantId, x.Published, x.EndsAt });
            e.HasQueryFilter(x => CurrentTenantId == null || x.TenantId == CurrentTenantId);
        });
    }
}

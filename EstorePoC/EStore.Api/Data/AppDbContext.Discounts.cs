using EStore.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace EStore.Api.Data;

public partial class AppDbContext
{
    public DbSet<VendorDiscount> VendorDiscounts => Set<VendorDiscount>();

    private void ConfigureDiscounts(ModelBuilder model)
    {
        model.Entity<VendorDiscount>(e =>
        {
            e.HasOne(x => x.Vendor).WithMany().HasForeignKey(x => x.VendorId).OnDelete(DeleteBehavior.Restrict);
            e.Property(x => x.Target).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.Type).HasConversion<string>().HasMaxLength(16);
            e.Property(x => x.Value).HasPrecision(18, 2);
            e.HasIndex(x => new { x.TenantId, x.Target, x.TargetId, x.Active });
            e.HasIndex(x => new { x.TenantId, x.VendorId, x.EndsAt });
            e.HasQueryFilter(x => CurrentTenantId == null || x.TenantId == CurrentTenantId);
        });
    }
}

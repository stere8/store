using EStore.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace EStore.Api.Data;

public partial class AppDbContext
{
    public DbSet<StoreStaff> StoreStaffAccounts => Set<StoreStaff>();

    private void ConfigureStoreStaff(ModelBuilder model)
    {
        model.Entity<StoreStaff>(e =>
        {
            e.HasOne(s => s.Vendor).WithMany().HasForeignKey(s => s.VendorId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(s => new { s.TenantId, s.Email }).IsUnique();
            e.HasIndex(s => new { s.TenantId, s.VendorId, s.StoreId });
            e.HasQueryFilter(s => CurrentTenantId == null || s.TenantId == CurrentTenantId);
        });
    }
}

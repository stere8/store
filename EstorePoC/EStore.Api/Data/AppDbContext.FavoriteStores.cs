using EStore.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace EStore.Api.Data;

public partial class AppDbContext
{
    public DbSet<FavoriteStore> FavoriteStores => Set<FavoriteStore>();

    private void ConfigureFavoriteStores(ModelBuilder model)
    {
        model.Entity<FavoriteStore>(e =>
        {
            e.HasKey(x => new { x.TenantId, x.CustomerId, x.StoreId });
            e.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.TenantId, x.CustomerId, x.SavedAt });
            e.HasQueryFilter(x => CurrentTenantId == null || x.TenantId == CurrentTenantId);
        });
    }
}

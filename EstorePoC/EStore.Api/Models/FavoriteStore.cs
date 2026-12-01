using System.ComponentModel.DataAnnotations;

namespace EStore.Api.Models;

public sealed class FavoriteStore
{
    [MaxLength(80)] public string TenantId { get; set; } = null!;
    public Guid CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public Guid StoreId { get; set; }
    public DateTimeOffset SavedAt { get; set; }
}

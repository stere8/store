using System.ComponentModel.DataAnnotations;

namespace EStore.Api.Models;

public sealed class VendorDeal
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(80)] public string TenantId { get; set; } = null!;
    public Guid VendorId { get; set; }
    public Vendor? Vendor { get; set; }
    [MaxLength(160)] public string Title { get; set; } = null!;
    [MaxLength(4000)] public string? Description { get; set; }
    [MaxLength(2048)] public string? ImageUrl { get; set; }
    [MaxLength(2000)] public string ProductIdsJson { get; set; } = "[]";
    [MaxLength(2000)] public string ServiceIdsJson { get; set; } = "[]";
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    public bool Published { get; set; }
}

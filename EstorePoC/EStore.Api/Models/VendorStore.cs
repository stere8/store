using System.ComponentModel.DataAnnotations;

namespace EStore.Api.Models;

public sealed class VendorStore
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(80)] public string TenantId { get; set; } = null!;
    public Guid VendorId { get; set; }
    public Vendor? Vendor { get; set; }
    public Guid? LocationId { get; set; }
    public Location? Location { get; set; }
    [MaxLength(160)] public string Name { get; set; } = null!;
    [MaxLength(10000)] public string? Description { get; set; }
    [MaxLength(2048)] public string? LogoUrl { get; set; }
    [MaxLength(80)] public string? Floor { get; set; }
    [MaxLength(80)] public string? Unit { get; set; }
    public bool Active { get; set; } = true;
}

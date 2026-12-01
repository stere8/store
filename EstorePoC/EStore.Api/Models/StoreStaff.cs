using System.ComponentModel.DataAnnotations;

namespace EStore.Api.Models;

public sealed class StoreStaff
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(80)] public string TenantId { get; set; } = null!;
    public Guid VendorId { get; set; }
    public Vendor? Vendor { get; set; }
    // A primary store uses the vendor ID. Other IDs identify additional stores.
    public Guid StoreId { get; set; }
    [MaxLength(160)] public string Name { get; set; } = null!;
    [MaxLength(160)] public string Email { get; set; } = null!;
    [MaxLength(256)] public string PasswordHash { get; set; } = null!;
    [MaxLength(128)] public string PasswordSalt { get; set; } = null!;
    public Guid SessionVersion { get; set; } = Guid.NewGuid();
    public bool CanEditProfile { get; set; }
    public bool Active { get; set; } = true;
}

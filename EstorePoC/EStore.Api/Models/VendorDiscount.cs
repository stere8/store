using System.ComponentModel.DataAnnotations;

namespace EStore.Api.Models;

public enum DiscountTarget { Product, Service }
public enum DiscountType { Percentage, FixedAmount }

public sealed class VendorDiscount
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(80)] public string TenantId { get; set; } = null!;
    public Guid VendorId { get; set; }
    public Vendor? Vendor { get; set; }
    public Guid TargetId { get; set; }
    public DiscountTarget Target { get; set; }
    public DiscountType Type { get; set; }
    public decimal Value { get; set; }
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    public bool Active { get; set; } = true;
}

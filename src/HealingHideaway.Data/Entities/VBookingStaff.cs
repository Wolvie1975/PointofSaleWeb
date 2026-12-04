using System;
using System.Collections.Generic;

namespace HealingHideaway.Data.Entities;

public partial class VBookingStaff
{
    public Guid BookingId { get; set; }

    public DateTimeOffset StartsAt { get; set; }

    public DateTimeOffset? EndsAt { get; set; }

    public short Minutes { get; set; }

    public int ServiceId { get; set; }

    public string ServiceName { get; set; } = null!;

    public long PriceCents { get; set; }

    public string Status { get; set; } = null!;

    public string Source { get; set; } = null!;

    public DateTimeOffset CreatedAt { get; set; }

    public Guid ClientId { get; set; }

    public string FullName { get; set; } = null!;

    public string? PhoneDigits { get; set; }

    public string? Email { get; set; }

    public long? PaidCents { get; set; }

    public long? TipCents { get; set; }

    public long? TotalCents { get; set; }

    public string? Method { get; set; }

    public DateTimeOffset? PaidAt { get; set; }

    public string PaymentState { get; set; } = null!;
}

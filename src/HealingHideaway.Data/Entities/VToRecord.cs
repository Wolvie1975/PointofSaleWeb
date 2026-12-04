using System;
using System.Collections.Generic;

namespace HealingHideaway.Data.Entities;

public partial class VToRecord
{
    public Guid BookingId { get; set; }

    public DateTimeOffset StartsAt { get; set; }

    public DateTimeOffset? EndsAt { get; set; }

    public short Minutes { get; set; }

    public string ServiceName { get; set; } = null!;

    public long PriceCents { get; set; }

    public Guid ClientId { get; set; }

    public string FullName { get; set; } = null!;

    public string? PhoneDigits { get; set; }

    public string? Email { get; set; }
}

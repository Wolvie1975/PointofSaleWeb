using System;
using System.Collections.Generic;

namespace HealingHideaway.Data.Entities;

public partial class Booking
{
    public Guid BookingId { get; set; }

    public Guid ClientId { get; set; }

    public int ServiceId { get; set; }

    public string ServiceName { get; set; } = null!;

    public short Minutes { get; set; }

    public long PriceCents { get; set; }

    public DateTimeOffset StartsAt { get; set; }

    public DateTimeOffset? EndsAt { get; set; }

    public string Status { get; set; } = null!;

    public string Source { get; set; } = null!;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? CancelledAt { get; set; }

    public virtual AppointmentToken? AppointmentToken { get; set; }

    public virtual Client Client { get; set; } = null!;

    public virtual Payment? Payment { get; set; }

    public virtual Service Service { get; set; } = null!;
}

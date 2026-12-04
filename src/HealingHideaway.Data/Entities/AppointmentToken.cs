using System;
using System.Collections.Generic;

namespace HealingHideaway.Data.Entities;

public partial class AppointmentToken
{
    public byte[] TokenHash { get; set; } = null!;

    public Guid BookingId { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public virtual Booking Booking { get; set; } = null!;
}

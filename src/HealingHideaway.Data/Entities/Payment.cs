using System;
using System.Collections.Generic;

namespace HealingHideaway.Data.Entities;

public partial class Payment
{
    public Guid BookingId { get; set; }

    public long PaidCents { get; set; }

    public long TipCents { get; set; }

    public string Method { get; set; } = null!;

    public string? ProcessorRef { get; set; }

    public DateTimeOffset PaidAt { get; set; }

    public Guid? RecordedBy { get; set; }

    public virtual Booking Booking { get; set; } = null!;

    public virtual StaffUser? RecordedByNavigation { get; set; }
}

using System;
using System.Collections.Generic;

namespace HealingHideaway.Data.Entities;

public partial class VPaymentHistory
{
    public Guid BookingId { get; set; }

    public long PaidCents { get; set; }

    public long TipCents { get; set; }

    public string Method { get; set; } = null!;

    public string? ProcessorRef { get; set; }

    public Guid? RecordedBy { get; set; }

    public DateTimeOffset? ChangedAt { get; set; }

    public DateTimeOffset? ReplacedAt { get; set; }
}

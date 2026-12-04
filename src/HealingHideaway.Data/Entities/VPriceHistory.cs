using System;
using System.Collections.Generic;

namespace HealingHideaway.Data.Entities;

public partial class VPriceHistory
{
    public int ServiceId { get; set; }

    public short Minutes { get; set; }

    public long? PriceCents { get; set; }

    public Guid? UpdatedBy { get; set; }

    public DateTimeOffset? ChangedAt { get; set; }

    public DateTimeOffset? ReplacedAt { get; set; }
}

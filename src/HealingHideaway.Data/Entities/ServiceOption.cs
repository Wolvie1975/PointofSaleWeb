using System;
using System.Collections.Generic;

namespace HealingHideaway.Data.Entities;

public partial class ServiceOption
{
    public int ServiceId { get; set; }

    public short Minutes { get; set; }

    public long? PriceCents { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public Guid? UpdatedBy { get; set; }

    public virtual Service Service { get; set; } = null!;

    public virtual StaffUser? UpdatedByNavigation { get; set; }
}

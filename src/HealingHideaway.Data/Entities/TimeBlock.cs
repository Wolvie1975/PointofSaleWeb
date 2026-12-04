using System;
using System.Collections.Generic;

namespace HealingHideaway.Data.Entities;

public partial class TimeBlock
{
    public Guid BlockId { get; set; }

    public DateTimeOffset StartsAt { get; set; }

    public DateTimeOffset EndsAt { get; set; }

    public bool AllDay { get; set; }

    public string Reason { get; set; } = null!;

    public string? Note { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public Guid? CreatedBy { get; set; }

    public virtual StaffUser? CreatedByNavigation { get; set; }
}

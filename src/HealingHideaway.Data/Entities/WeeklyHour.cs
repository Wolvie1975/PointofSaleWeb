using System;
using System.Collections.Generic;

namespace HealingHideaway.Data.Entities;

public partial class WeeklyHour
{
    public byte IsoWeekday { get; set; }

    public TimeOnly OpensAt { get; set; }

    public TimeOnly ClosesAt { get; set; }

    public TimeOnly? LunchStart { get; set; }

    public TimeOnly? LunchEnd { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public Guid? UpdatedBy { get; set; }

    public virtual StaffUser? UpdatedByNavigation { get; set; }
}

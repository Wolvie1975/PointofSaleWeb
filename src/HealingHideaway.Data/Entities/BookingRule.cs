using System;
using System.Collections.Generic;

namespace HealingHideaway.Data.Entities;

public partial class BookingRule
{
    public byte RulesId { get; set; }

    public short BufferMinutes { get; set; }

    public short StepMinutes { get; set; }

    public int MinNoticeMinutes { get; set; }

    public short? MaxAdvanceDays { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public Guid? UpdatedBy { get; set; }

    public virtual StaffUser? UpdatedByNavigation { get; set; }
}

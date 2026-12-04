using System;
using System.Collections.Generic;

namespace HealingHideaway.Data.Entities;

public partial class BusinessInfo
{
    public byte InfoId { get; set; }

    public string BusinessName { get; set; } = null!;

    public string TherapistName { get; set; } = null!;

    public string? PhoneDigits { get; set; }

    public bool CanText { get; set; }

    public string? Email { get; set; }

    public string? Street { get; set; }

    public string? Unit { get; set; }

    public string? City { get; set; }

    public string? StateCode { get; set; }

    public string? Zip { get; set; }

    public string? GettingHere { get; set; }

    public string? CancellationPolicy { get; set; }

    public string? BeforeVisit { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public Guid? UpdatedBy { get; set; }

    public virtual StaffUser? UpdatedByNavigation { get; set; }
}

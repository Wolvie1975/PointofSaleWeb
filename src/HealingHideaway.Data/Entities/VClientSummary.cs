using System;
using System.Collections.Generic;

namespace HealingHideaway.Data.Entities;

public partial class VClientSummary
{
    public Guid ClientId { get; set; }

    public string FullName { get; set; } = null!;

    public string? PhoneDigits { get; set; }

    public string? Email { get; set; }

    public int? BookingCount { get; set; }

    public int? UnpaidCount { get; set; }

    public int? NoteCount { get; set; }

    public DateTimeOffset? NextVisit { get; set; }
}

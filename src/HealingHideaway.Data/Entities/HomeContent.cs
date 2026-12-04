using System;
using System.Collections.Generic;

namespace HealingHideaway.Data.Entities;

public partial class HomeContent
{
    public byte ContentId { get; set; }

    public string Eyebrow { get; set; } = null!;

    public string Heading { get; set; } = null!;

    public string Intro { get; set; } = null!;

    public string? Bio { get; set; }

    public string? Credentials { get; set; }

    public Guid? PhotoImageId { get; set; }

    public string? PhotoAlt { get; set; }

    public Guid? ShareImageId { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public Guid? UpdatedBy { get; set; }

    public virtual Image? PhotoImage { get; set; }

    public virtual Image? ShareImage { get; set; }

    public virtual StaffUser? UpdatedByNavigation { get; set; }
}

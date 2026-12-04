using System;
using System.Collections.Generic;

namespace HealingHideaway.Data.Entities;

public partial class SeoPage
{
    public string Page { get; set; } = null!;

    public string Title { get; set; } = null!;

    public string Description { get; set; } = null!;

    public DateTimeOffset UpdatedAt { get; set; }

    public Guid? UpdatedBy { get; set; }

    public virtual StaffUser? UpdatedByNavigation { get; set; }
}

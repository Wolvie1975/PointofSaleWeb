using System;
using System.Collections.Generic;

namespace HealingHideaway.Data.Entities;

public partial class VServiceMenu
{
    public int ServiceId { get; set; }

    public string Name { get; set; } = null!;

    public string Description { get; set; } = null!;

    public int SortOrder { get; set; }

    public short Minutes { get; set; }

    public long? PriceCents { get; set; }
}

using System;
using System.Collections.Generic;

namespace HealingHideaway.Data.Entities;

public partial class Service
{
    public int ServiceId { get; set; }

    public string Name { get; set; } = null!;

    public string Description { get; set; } = null!;

    public bool IsVisible { get; set; }

    public int SortOrder { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public Guid? UpdatedBy { get; set; }

    public virtual ICollection<Booking> Bookings { get; set; } = new List<Booking>();

    public virtual ICollection<ServiceOption> ServiceOptions { get; set; } = new List<ServiceOption>();

    public virtual StaffUser? UpdatedByNavigation { get; set; }
}

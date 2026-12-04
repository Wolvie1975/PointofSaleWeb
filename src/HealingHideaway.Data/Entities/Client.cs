using System;
using System.Collections.Generic;

namespace HealingHideaway.Data.Entities;

public partial class Client
{
    public Guid ClientId { get; set; }

    public string FullName { get; set; } = null!;

    public string? PhoneDigits { get; set; }

    public string? Email { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public virtual ICollection<Booking> Bookings { get; set; } = new List<Booking>();

    public virtual ICollection<ClientNote> ClientNotes { get; set; } = new List<ClientNote>();
}

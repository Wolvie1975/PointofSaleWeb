using System;
using System.Collections.Generic;

namespace HealingHideaway.Data.Entities;

public partial class StaffSession
{
    public byte[] SessionHash { get; set; } = null!;

    public Guid StaffUserId { get; set; }

    public string Channel { get; set; } = null!;

    public string CsrfToken { get; set; } = null!;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset LastSeenAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public virtual StaffUser StaffUser { get; set; } = null!;
}

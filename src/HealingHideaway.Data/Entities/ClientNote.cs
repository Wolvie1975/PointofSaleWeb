using System;
using System.Collections.Generic;

namespace HealingHideaway.Data.Entities;

public partial class ClientNote
{
    public Guid NoteId { get; set; }

    public Guid ClientId { get; set; }

    public string Body { get; set; } = null!;

    public DateTimeOffset CreatedAt { get; set; }

    public Guid? CreatedBy { get; set; }

    public DateTimeOffset? EditedAt { get; set; }

    public virtual Client Client { get; set; } = null!;

    public virtual StaffUser? CreatedByNavigation { get; set; }
}

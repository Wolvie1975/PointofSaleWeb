using System;
using System.Collections.Generic;

namespace HealingHideaway.Data.Entities;

public partial class Image
{
    public Guid ImageId { get; set; }

    public string Purpose { get; set; } = null!;

    public short SourceWidth { get; set; }

    public short SourceHeight { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public Guid? CreatedBy { get; set; }

    public virtual StaffUser? CreatedByNavigation { get; set; }

    public virtual ICollection<HomeContent> HomeContentPhotoImages { get; set; } = new List<HomeContent>();

    public virtual ICollection<HomeContent> HomeContentShareImages { get; set; } = new List<HomeContent>();

    public virtual ICollection<ImageVariant> ImageVariants { get; set; } = new List<ImageVariant>();
}

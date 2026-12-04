using System;
using System.Collections.Generic;

namespace HealingHideaway.Data.Entities;

public partial class ImageVariant
{
    public Guid ImageId { get; set; }

    public short Width { get; set; }

    public short Height { get; set; }

    public byte[] Webp { get; set; } = null!;

    public virtual Image Image { get; set; } = null!;
}

using System;
using System.Collections.Generic;

namespace HealingHideaway.Data.Entities;

public partial class SiteSetting
{
    public byte SettingsId { get; set; }

    public string? GoogleTagId { get; set; }

    public string? GoogleAdsId { get; set; }

    public string? SiteVerification { get; set; }

    public bool AskConsent { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public Guid? UpdatedBy { get; set; }

    public virtual StaffUser? UpdatedByNavigation { get; set; }
}

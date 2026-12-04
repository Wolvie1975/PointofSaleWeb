using System;
using System.Collections.Generic;

namespace HealingHideaway.Data.Entities;

public partial class StaffUser
{
    public Guid StaffUserId { get; set; }

    public string Email { get; set; } = null!;

    public string DisplayName { get; set; } = null!;

    public string PasswordHash { get; set; } = null!;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? DisabledAt { get; set; }

    public virtual ICollection<BookingRule> BookingRules { get; set; } = new List<BookingRule>();

    public virtual ICollection<BusinessInfo> BusinessInfos { get; set; } = new List<BusinessInfo>();

    public virtual ICollection<ClientNote> ClientNotes { get; set; } = new List<ClientNote>();

    public virtual ICollection<HomeContent> HomeContents { get; set; } = new List<HomeContent>();

    public virtual ICollection<Image> Images { get; set; } = new List<Image>();

    public virtual ICollection<Payment> Payments { get; set; } = new List<Payment>();

    public virtual ICollection<SeoPage> SeoPages { get; set; } = new List<SeoPage>();

    public virtual ICollection<ServiceOption> ServiceOptions { get; set; } = new List<ServiceOption>();

    public virtual ICollection<Service> Services { get; set; } = new List<Service>();

    public virtual ICollection<SiteSetting> SiteSettings { get; set; } = new List<SiteSetting>();

    public virtual ICollection<StaffSession> StaffSessions { get; set; } = new List<StaffSession>();

    public virtual ICollection<TimeBlock> TimeBlocks { get; set; } = new List<TimeBlock>();

    public virtual ICollection<WeeklyHour> WeeklyHours { get; set; } = new List<WeeklyHour>();
}

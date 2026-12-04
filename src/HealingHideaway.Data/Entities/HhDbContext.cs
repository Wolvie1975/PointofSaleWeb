using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;

namespace HealingHideaway.Data.Entities;

public partial class HhDbContext : DbContext
{
    public HhDbContext(DbContextOptions<HhDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<AppointmentToken> AppointmentTokens { get; set; }

    public virtual DbSet<Booking> Bookings { get; set; }

    public virtual DbSet<BookingRule> BookingRules { get; set; }

    public virtual DbSet<BusinessInfo> BusinessInfos { get; set; }

    public virtual DbSet<Client> Clients { get; set; }

    public virtual DbSet<ClientNote> ClientNotes { get; set; }

    public virtual DbSet<HomeContent> HomeContents { get; set; }

    public virtual DbSet<Image> Images { get; set; }

    public virtual DbSet<ImageVariant> ImageVariants { get; set; }

    public virtual DbSet<Payment> Payments { get; set; }

    public virtual DbSet<SeoPage> SeoPages { get; set; }

    public virtual DbSet<Service> Services { get; set; }

    public virtual DbSet<ServiceOption> ServiceOptions { get; set; }

    public virtual DbSet<SiteSetting> SiteSettings { get; set; }

    public virtual DbSet<StaffSession> StaffSessions { get; set; }

    public virtual DbSet<StaffUser> StaffUsers { get; set; }

    public virtual DbSet<TimeBlock> TimeBlocks { get; set; }

    public virtual DbSet<VBookingStaff> VBookingStaffs { get; set; }

    public virtual DbSet<VClientSummary> VClientSummaries { get; set; }

    public virtual DbSet<VPaymentHistory> VPaymentHistories { get; set; }

    public virtual DbSet<VPriceHistory> VPriceHistories { get; set; }

    public virtual DbSet<VServiceMenu> VServiceMenus { get; set; }

    public virtual DbSet<VToRecord> VToRecords { get; set; }

    public virtual DbSet<WeeklyHour> WeeklyHours { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AppointmentToken>(entity =>
        {
            entity.HasKey(e => e.TokenHash).HasName("pk_appointment_token");

            entity.ToTable("appointment_token", "hh");

            entity.HasIndex(e => e.BookingId, "uq_appointment_token_booking").IsUnique();

            entity.Property(e => e.TokenHash)
                .HasMaxLength(32)
                .IsFixedLength()
                .HasColumnName("token_hash");
            entity.Property(e => e.BookingId).HasColumnName("booking_id");
            entity.Property(e => e.ExpiresAt)
                .HasPrecision(0)
                .HasColumnName("expires_at");

            entity.HasOne(d => d.Booking).WithOne(p => p.AppointmentToken)
                .HasForeignKey<AppointmentToken>(d => d.BookingId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_appointment_token_booking");
        });

        modelBuilder.Entity<Booking>(entity =>
        {
            entity.HasKey(e => e.BookingId).HasName("pk_booking");

            entity.ToTable("booking", "hh");

            entity.HasIndex(e => new { e.ClientId, e.StartsAt }, "ix_booking_client").IsDescending(false, true);

            entity.HasIndex(e => e.StartsAt, "ix_booking_starts");

            entity.Property(e => e.BookingId)
                .HasDefaultValueSql("(newsequentialid())", "df_booking_id")
                .HasColumnName("booking_id");
            entity.Property(e => e.CancelledAt)
                .HasPrecision(0)
                .HasColumnName("cancelled_at");
            entity.Property(e => e.ClientId).HasColumnName("client_id");
            entity.Property(e => e.CreatedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("((sysdatetimeoffset() AT TIME ZONE 'Central Standard Time'))", "df_booking_created")
                .HasColumnName("created_at");
            entity.Property(e => e.EndsAt)
                .HasPrecision(0)
                .HasComputedColumnSql("(dateadd(minute,[minutes],[starts_at]))", true)
                .HasColumnName("ends_at");
            entity.Property(e => e.Minutes).HasColumnName("minutes");
            entity.Property(e => e.PriceCents).HasColumnName("price_cents");
            entity.Property(e => e.ServiceId).HasColumnName("service_id");
            entity.Property(e => e.ServiceName)
                .HasMaxLength(40)
                .HasColumnName("service_name");
            entity.Property(e => e.Source)
                .HasMaxLength(5)
                .IsUnicode(false)
                .HasColumnName("source");
            entity.Property(e => e.StartsAt)
                .HasPrecision(0)
                .HasColumnName("starts_at");
            entity.Property(e => e.Status)
                .HasMaxLength(9)
                .IsUnicode(false)
                .HasDefaultValue("Booked", "df_booking_status")
                .HasColumnName("status");

            entity.HasOne(d => d.Client).WithMany(p => p.Bookings)
                .HasForeignKey(d => d.ClientId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_booking_client");

            entity.HasOne(d => d.Service).WithMany(p => p.Bookings)
                .HasForeignKey(d => d.ServiceId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_booking_service");
        });

        modelBuilder.Entity<BookingRule>(entity =>
        {
            entity.HasKey(e => e.RulesId).HasName("pk_booking_rules");

            entity
                .ToTable("booking_rules", "hh")
                .ToTable(tb => tb.IsTemporal(ttb =>
                    {
                        ttb.UseHistoryTable("booking_rules", "hh_history");
                        ttb
                            .HasPeriodStart("valid_from")
                            .HasColumnName("valid_from");
                        ttb
                            .HasPeriodEnd("valid_to")
                            .HasColumnName("valid_to");
                    }));

            entity.Property(e => e.RulesId)
                .HasDefaultValue((byte)1, "df_booking_rules_id")
                .HasColumnName("rules_id");
            entity.Property(e => e.BufferMinutes).HasColumnName("buffer_minutes");
            entity.Property(e => e.MaxAdvanceDays).HasColumnName("max_advance_days");
            entity.Property(e => e.MinNoticeMinutes).HasColumnName("min_notice_minutes");
            entity.Property(e => e.StepMinutes).HasColumnName("step_minutes");
            entity.Property(e => e.UpdatedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("((sysdatetimeoffset() AT TIME ZONE 'Central Standard Time'))", "df_booking_rules_updated")
                .HasColumnName("updated_at");
            entity.Property(e => e.UpdatedBy).HasColumnName("updated_by");

            entity.HasOne(d => d.UpdatedByNavigation).WithMany(p => p.BookingRules)
                .HasForeignKey(d => d.UpdatedBy)
                .HasConstraintName("fk_booking_rules_updated_by");
        });

        modelBuilder.Entity<BusinessInfo>(entity =>
        {
            entity.HasKey(e => e.InfoId).HasName("pk_business_info");

            entity
                .ToTable("business_info", "hh")
                .ToTable(tb => tb.IsTemporal(ttb =>
                    {
                        ttb.UseHistoryTable("business_info", "hh_history");
                        ttb
                            .HasPeriodStart("valid_from")
                            .HasColumnName("valid_from");
                        ttb
                            .HasPeriodEnd("valid_to")
                            .HasColumnName("valid_to");
                    }));

            entity.Property(e => e.InfoId)
                .HasDefaultValue((byte)1, "df_business_info_id")
                .HasColumnName("info_id");
            entity.Property(e => e.BeforeVisit)
                .HasMaxLength(300)
                .HasColumnName("before_visit");
            entity.Property(e => e.BusinessName)
                .HasMaxLength(60)
                .HasColumnName("business_name");
            entity.Property(e => e.CanText)
                .HasDefaultValue(true, "df_business_info_text")
                .HasColumnName("can_text");
            entity.Property(e => e.CancellationPolicy)
                .HasMaxLength(600)
                .HasColumnName("cancellation_policy");
            entity.Property(e => e.City)
                .HasMaxLength(60)
                .HasColumnName("city");
            entity.Property(e => e.Email)
                .HasMaxLength(254)
                .HasColumnName("email");
            entity.Property(e => e.GettingHere)
                .HasMaxLength(300)
                .HasColumnName("getting_here");
            entity.Property(e => e.PhoneDigits)
                .HasMaxLength(15)
                .IsUnicode(false)
                .HasColumnName("phone_digits");
            entity.Property(e => e.StateCode)
                .HasMaxLength(2)
                .IsUnicode(false)
                .IsFixedLength()
                .HasColumnName("state_code");
            entity.Property(e => e.Street)
                .HasMaxLength(100)
                .HasColumnName("street");
            entity.Property(e => e.TherapistName)
                .HasMaxLength(40)
                .HasColumnName("therapist_name");
            entity.Property(e => e.Unit)
                .HasMaxLength(30)
                .HasColumnName("unit");
            entity.Property(e => e.UpdatedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("((sysdatetimeoffset() AT TIME ZONE 'Central Standard Time'))", "df_business_info_updated")
                .HasColumnName("updated_at");
            entity.Property(e => e.UpdatedBy).HasColumnName("updated_by");
            entity.Property(e => e.Zip)
                .HasMaxLength(10)
                .IsUnicode(false)
                .HasColumnName("zip");

            entity.HasOne(d => d.UpdatedByNavigation).WithMany(p => p.BusinessInfos)
                .HasForeignKey(d => d.UpdatedBy)
                .HasConstraintName("fk_business_info_updated_by");
        });

        modelBuilder.Entity<Client>(entity =>
        {
            entity.HasKey(e => e.ClientId).HasName("pk_client");

            entity.ToTable("client", "hh");

            entity.HasIndex(e => e.FullName, "ix_client_name");

            entity.HasIndex(e => e.Email, "ux_client_email")
                .IsUnique()
                .HasFilter("([email] IS NOT NULL)");

            entity.HasIndex(e => e.PhoneDigits, "ux_client_phone")
                .IsUnique()
                .HasFilter("([phone_digits] IS NOT NULL)");

            entity.Property(e => e.ClientId)
                .HasDefaultValueSql("(newsequentialid())", "df_client_id")
                .HasColumnName("client_id");
            entity.Property(e => e.CreatedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("((sysdatetimeoffset() AT TIME ZONE 'Central Standard Time'))", "df_client_created")
                .HasColumnName("created_at");
            entity.Property(e => e.Email)
                .HasMaxLength(254)
                .HasColumnName("email");
            entity.Property(e => e.FullName)
                .HasMaxLength(100)
                .HasColumnName("full_name");
            entity.Property(e => e.PhoneDigits)
                .HasMaxLength(15)
                .IsUnicode(false)
                .HasColumnName("phone_digits");
            entity.Property(e => e.UpdatedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("((sysdatetimeoffset() AT TIME ZONE 'Central Standard Time'))", "df_client_updated")
                .HasColumnName("updated_at");
        });

        modelBuilder.Entity<ClientNote>(entity =>
        {
            entity.HasKey(e => e.NoteId).HasName("pk_client_note");

            entity.ToTable("client_note", "hh");

            entity.HasIndex(e => new { e.ClientId, e.CreatedAt }, "ix_client_note_client").IsDescending(false, true);

            entity.Property(e => e.NoteId)
                .HasDefaultValueSql("(newsequentialid())", "df_client_note_id")
                .HasColumnName("note_id");
            entity.Property(e => e.Body)
                .HasMaxLength(2000)
                .HasColumnName("body");
            entity.Property(e => e.ClientId).HasColumnName("client_id");
            entity.Property(e => e.CreatedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("((sysdatetimeoffset() AT TIME ZONE 'Central Standard Time'))", "df_client_note_created")
                .HasColumnName("created_at");
            entity.Property(e => e.CreatedBy).HasColumnName("created_by");
            entity.Property(e => e.EditedAt)
                .HasPrecision(0)
                .HasColumnName("edited_at");

            entity.HasOne(d => d.Client).WithMany(p => p.ClientNotes)
                .HasForeignKey(d => d.ClientId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_client_note_client");

            entity.HasOne(d => d.CreatedByNavigation).WithMany(p => p.ClientNotes)
                .HasForeignKey(d => d.CreatedBy)
                .HasConstraintName("fk_client_note_created_by");
        });

        modelBuilder.Entity<HomeContent>(entity =>
        {
            entity.HasKey(e => e.ContentId).HasName("pk_home_content");

            entity
                .ToTable("home_content", "hh")
                .ToTable(tb => tb.IsTemporal(ttb =>
                    {
                        ttb.UseHistoryTable("home_content", "hh_history");
                        ttb
                            .HasPeriodStart("valid_from")
                            .HasColumnName("valid_from");
                        ttb
                            .HasPeriodEnd("valid_to")
                            .HasColumnName("valid_to");
                    }));

            entity.Property(e => e.ContentId)
                .HasDefaultValue((byte)1, "df_home_content_id")
                .HasColumnName("content_id");
            entity.Property(e => e.Bio)
                .HasMaxLength(600)
                .HasColumnName("bio");
            entity.Property(e => e.Credentials)
                .HasMaxLength(120)
                .HasColumnName("credentials");
            entity.Property(e => e.Eyebrow)
                .HasMaxLength(60)
                .HasColumnName("eyebrow");
            entity.Property(e => e.Heading)
                .HasMaxLength(60)
                .HasColumnName("heading");
            entity.Property(e => e.Intro)
                .HasMaxLength(240)
                .HasColumnName("intro");
            entity.Property(e => e.PhotoAlt)
                .HasMaxLength(200)
                .HasColumnName("photo_alt");
            entity.Property(e => e.PhotoImageId).HasColumnName("photo_image_id");
            entity.Property(e => e.ShareImageId).HasColumnName("share_image_id");
            entity.Property(e => e.UpdatedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("((sysdatetimeoffset() AT TIME ZONE 'Central Standard Time'))", "df_home_content_updated")
                .HasColumnName("updated_at");
            entity.Property(e => e.UpdatedBy).HasColumnName("updated_by");

            entity.HasOne(d => d.PhotoImage).WithMany(p => p.HomeContentPhotoImages)
                .HasForeignKey(d => d.PhotoImageId)
                .HasConstraintName("fk_home_content_photo");

            entity.HasOne(d => d.ShareImage).WithMany(p => p.HomeContentShareImages)
                .HasForeignKey(d => d.ShareImageId)
                .HasConstraintName("fk_home_content_share");

            entity.HasOne(d => d.UpdatedByNavigation).WithMany(p => p.HomeContents)
                .HasForeignKey(d => d.UpdatedBy)
                .HasConstraintName("fk_home_content_updated_by");
        });

        modelBuilder.Entity<Image>(entity =>
        {
            entity.HasKey(e => e.ImageId).HasName("pk_image");

            entity.ToTable("image", "hh");

            entity.Property(e => e.ImageId)
                .HasDefaultValueSql("(newsequentialid())", "df_image_id")
                .HasColumnName("image_id");
            entity.Property(e => e.CreatedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("((sysdatetimeoffset() AT TIME ZONE 'Central Standard Time'))", "df_image_created")
                .HasColumnName("created_at");
            entity.Property(e => e.CreatedBy).HasColumnName("created_by");
            entity.Property(e => e.Purpose)
                .HasMaxLength(8)
                .IsUnicode(false)
                .HasColumnName("purpose");
            entity.Property(e => e.SourceHeight).HasColumnName("source_height");
            entity.Property(e => e.SourceWidth).HasColumnName("source_width");

            entity.HasOne(d => d.CreatedByNavigation).WithMany(p => p.Images)
                .HasForeignKey(d => d.CreatedBy)
                .HasConstraintName("fk_image_created_by");
        });

        modelBuilder.Entity<ImageVariant>(entity =>
        {
            entity.HasKey(e => new { e.ImageId, e.Width }).HasName("pk_image_variant");

            entity.ToTable("image_variant", "hh");

            entity.Property(e => e.ImageId).HasColumnName("image_id");
            entity.Property(e => e.Width).HasColumnName("width");
            entity.Property(e => e.Height).HasColumnName("height");
            entity.Property(e => e.Webp).HasColumnName("webp");

            entity.HasOne(d => d.Image).WithMany(p => p.ImageVariants)
                .HasForeignKey(d => d.ImageId)
                .HasConstraintName("fk_image_variant_image");
        });

        modelBuilder.Entity<Payment>(entity =>
        {
            entity.HasKey(e => e.BookingId).HasName("pk_payment");

            entity
                .ToTable("payment", "hh")
                .ToTable(tb => tb.IsTemporal(ttb =>
                    {
                        ttb.UseHistoryTable("payment", "hh_history");
                        ttb
                            .HasPeriodStart("valid_from")
                            .HasColumnName("valid_from");
                        ttb
                            .HasPeriodEnd("valid_to")
                            .HasColumnName("valid_to");
                    }));

            entity.Property(e => e.BookingId)
                .ValueGeneratedNever()
                .HasColumnName("booking_id");
            entity.Property(e => e.Method)
                .HasMaxLength(6)
                .IsUnicode(false)
                .HasDefaultValue("Manual", "df_payment_method")
                .HasColumnName("method");
            entity.Property(e => e.PaidAt)
                .HasPrecision(0)
                .HasDefaultValueSql("((sysdatetimeoffset() AT TIME ZONE 'Central Standard Time'))", "df_payment_paid")
                .HasColumnName("paid_at");
            entity.Property(e => e.PaidCents).HasColumnName("paid_cents");
            entity.Property(e => e.ProcessorRef)
                .HasMaxLength(100)
                .HasColumnName("processor_ref");
            entity.Property(e => e.RecordedBy).HasColumnName("recorded_by");
            entity.Property(e => e.TipCents).HasColumnName("tip_cents");

            entity.HasOne(d => d.Booking).WithOne(p => p.Payment)
                .HasForeignKey<Payment>(d => d.BookingId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_payment_booking");

            entity.HasOne(d => d.RecordedByNavigation).WithMany(p => p.Payments)
                .HasForeignKey(d => d.RecordedBy)
                .HasConstraintName("fk_payment_recorded_by");
        });

        modelBuilder.Entity<SeoPage>(entity =>
        {
            entity.HasKey(e => e.Page).HasName("pk_seo_page");

            entity
                .ToTable("seo_page", "hh")
                .ToTable(tb => tb.IsTemporal(ttb =>
                    {
                        ttb.UseHistoryTable("seo_page", "hh_history");
                        ttb
                            .HasPeriodStart("valid_from")
                            .HasColumnName("valid_from");
                        ttb
                            .HasPeriodEnd("valid_to")
                            .HasColumnName("valid_to");
                    }));

            entity.Property(e => e.Page)
                .HasMaxLength(4)
                .IsUnicode(false)
                .HasColumnName("page");
            entity.Property(e => e.Description)
                .HasMaxLength(160)
                .HasColumnName("description");
            entity.Property(e => e.Title)
                .HasMaxLength(60)
                .HasColumnName("title");
            entity.Property(e => e.UpdatedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("((sysdatetimeoffset() AT TIME ZONE 'Central Standard Time'))", "df_seo_page_updated")
                .HasColumnName("updated_at");
            entity.Property(e => e.UpdatedBy).HasColumnName("updated_by");

            entity.HasOne(d => d.UpdatedByNavigation).WithMany(p => p.SeoPages)
                .HasForeignKey(d => d.UpdatedBy)
                .HasConstraintName("fk_seo_page_updated_by");
        });

        modelBuilder.Entity<Service>(entity =>
        {
            entity.HasKey(e => e.ServiceId).HasName("pk_service");

            entity
                .ToTable("service", "hh")
                .ToTable(tb => tb.IsTemporal(ttb =>
                    {
                        ttb.UseHistoryTable("service", "hh_history");
                        ttb
                            .HasPeriodStart("valid_from")
                            .HasColumnName("valid_from");
                        ttb
                            .HasPeriodEnd("valid_to")
                            .HasColumnName("valid_to");
                    }));

            entity.HasIndex(e => e.Name, "uq_service_name").IsUnique();

            entity.Property(e => e.ServiceId).HasColumnName("service_id");
            entity.Property(e => e.Description)
                .HasMaxLength(120)
                .HasDefaultValue("", "df_service_description")
                .HasColumnName("description");
            entity.Property(e => e.IsVisible)
                .HasDefaultValue(true, "df_service_visible")
                .HasColumnName("is_visible");
            entity.Property(e => e.Name)
                .HasMaxLength(40)
                .HasColumnName("name");
            entity.Property(e => e.SortOrder).HasColumnName("sort_order");
            entity.Property(e => e.UpdatedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("((sysdatetimeoffset() AT TIME ZONE 'Central Standard Time'))", "df_service_updated")
                .HasColumnName("updated_at");
            entity.Property(e => e.UpdatedBy).HasColumnName("updated_by");

            entity.HasOne(d => d.UpdatedByNavigation).WithMany(p => p.Services)
                .HasForeignKey(d => d.UpdatedBy)
                .HasConstraintName("fk_service_updated_by");
        });

        modelBuilder.Entity<ServiceOption>(entity =>
        {
            entity.HasKey(e => new { e.ServiceId, e.Minutes }).HasName("pk_service_option");

            entity
                .ToTable("service_option", "hh")
                .ToTable(tb => tb.IsTemporal(ttb =>
                    {
                        ttb.UseHistoryTable("service_option", "hh_history");
                        ttb
                            .HasPeriodStart("valid_from")
                            .HasColumnName("valid_from");
                        ttb
                            .HasPeriodEnd("valid_to")
                            .HasColumnName("valid_to");
                    }));

            entity.Property(e => e.ServiceId).HasColumnName("service_id");
            entity.Property(e => e.Minutes).HasColumnName("minutes");
            entity.Property(e => e.PriceCents).HasColumnName("price_cents");
            entity.Property(e => e.UpdatedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("((sysdatetimeoffset() AT TIME ZONE 'Central Standard Time'))", "df_service_option_updated")
                .HasColumnName("updated_at");
            entity.Property(e => e.UpdatedBy).HasColumnName("updated_by");

            entity.HasOne(d => d.Service).WithMany(p => p.ServiceOptions)
                .HasForeignKey(d => d.ServiceId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_service_option_service");

            entity.HasOne(d => d.UpdatedByNavigation).WithMany(p => p.ServiceOptions)
                .HasForeignKey(d => d.UpdatedBy)
                .HasConstraintName("fk_service_option_updated_by");
        });

        modelBuilder.Entity<SiteSetting>(entity =>
        {
            entity.HasKey(e => e.SettingsId).HasName("pk_site_settings");

            entity
                .ToTable("site_settings", "hh")
                .ToTable(tb => tb.IsTemporal(ttb =>
                    {
                        ttb.UseHistoryTable("site_settings", "hh_history");
                        ttb
                            .HasPeriodStart("valid_from")
                            .HasColumnName("valid_from");
                        ttb
                            .HasPeriodEnd("valid_to")
                            .HasColumnName("valid_to");
                    }));

            entity.Property(e => e.SettingsId)
                .HasDefaultValue((byte)1, "df_site_settings_id")
                .HasColumnName("settings_id");
            entity.Property(e => e.AskConsent)
                .HasDefaultValue(true, "df_site_settings_consent")
                .HasColumnName("ask_consent");
            entity.Property(e => e.GoogleAdsId)
                .HasMaxLength(18)
                .IsUnicode(false)
                .HasColumnName("google_ads_id");
            entity.Property(e => e.GoogleTagId)
                .HasMaxLength(22)
                .IsUnicode(false)
                .HasColumnName("google_tag_id");
            entity.Property(e => e.SiteVerification)
                .HasMaxLength(100)
                .IsUnicode(false)
                .HasColumnName("site_verification");
            entity.Property(e => e.UpdatedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("((sysdatetimeoffset() AT TIME ZONE 'Central Standard Time'))", "df_site_settings_updated")
                .HasColumnName("updated_at");
            entity.Property(e => e.UpdatedBy).HasColumnName("updated_by");

            entity.HasOne(d => d.UpdatedByNavigation).WithMany(p => p.SiteSettings)
                .HasForeignKey(d => d.UpdatedBy)
                .HasConstraintName("fk_site_settings_updated_by");
        });

        modelBuilder.Entity<StaffSession>(entity =>
        {
            entity.HasKey(e => e.SessionHash).HasName("pk_staff_session");

            entity.ToTable("staff_session", "hh");

            entity.HasIndex(e => e.ExpiresAt, "ix_staff_session_expires");

            entity.Property(e => e.SessionHash)
                .HasMaxLength(32)
                .IsFixedLength()
                .HasColumnName("session_hash");
            entity.Property(e => e.Channel)
                .HasMaxLength(5)
                .IsUnicode(false)
                .HasColumnName("channel");
            entity.Property(e => e.CreatedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("((sysdatetimeoffset() AT TIME ZONE 'Central Standard Time'))", "df_staff_session_created")
                .HasColumnName("created_at");
            entity.Property(e => e.CsrfToken)
                .HasMaxLength(43)
                .IsUnicode(false)
                .IsFixedLength()
                .HasColumnName("csrf_token");
            entity.Property(e => e.ExpiresAt)
                .HasPrecision(0)
                .HasColumnName("expires_at");
            entity.Property(e => e.LastSeenAt)
                .HasPrecision(0)
                .HasDefaultValueSql("((sysdatetimeoffset() AT TIME ZONE 'Central Standard Time'))", "df_staff_session_seen")
                .HasColumnName("last_seen_at");
            entity.Property(e => e.StaffUserId).HasColumnName("staff_user_id");

            entity.HasOne(d => d.StaffUser).WithMany(p => p.StaffSessions)
                .HasForeignKey(d => d.StaffUserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("fk_staff_session_user");
        });

        modelBuilder.Entity<StaffUser>(entity =>
        {
            entity.HasKey(e => e.StaffUserId).HasName("pk_staff_user");

            entity.ToTable("staff_user", "hh");

            entity.HasIndex(e => e.Email, "uq_staff_user_email").IsUnique();

            entity.Property(e => e.StaffUserId)
                .HasDefaultValueSql("(newsequentialid())", "df_staff_user_id")
                .HasColumnName("staff_user_id");
            entity.Property(e => e.CreatedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("((sysdatetimeoffset() AT TIME ZONE 'Central Standard Time'))", "df_staff_user_created")
                .HasColumnName("created_at");
            entity.Property(e => e.DisabledAt)
                .HasPrecision(0)
                .HasColumnName("disabled_at");
            entity.Property(e => e.DisplayName)
                .HasMaxLength(60)
                .HasColumnName("display_name");
            entity.Property(e => e.Email)
                .HasMaxLength(254)
                .HasColumnName("email");
            entity.Property(e => e.PasswordHash)
                .HasMaxLength(255)
                .IsUnicode(false)
                .HasColumnName("password_hash");
        });

        modelBuilder.Entity<TimeBlock>(entity =>
        {
            entity.HasKey(e => e.BlockId).HasName("pk_time_block");

            entity.ToTable("time_block", "hh");

            entity.HasIndex(e => new { e.StartsAt, e.EndsAt }, "ix_time_block_range");

            entity.Property(e => e.BlockId)
                .HasDefaultValueSql("(newsequentialid())", "df_time_block_id")
                .HasColumnName("block_id");
            entity.Property(e => e.AllDay).HasColumnName("all_day");
            entity.Property(e => e.CreatedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("((sysdatetimeoffset() AT TIME ZONE 'Central Standard Time'))", "df_time_block_created")
                .HasColumnName("created_at");
            entity.Property(e => e.CreatedBy).HasColumnName("created_by");
            entity.Property(e => e.EndsAt)
                .HasPrecision(0)
                .HasColumnName("ends_at");
            entity.Property(e => e.Note)
                .HasMaxLength(100)
                .HasColumnName("note");
            entity.Property(e => e.Reason)
                .HasMaxLength(8)
                .IsUnicode(false)
                .HasColumnName("reason");
            entity.Property(e => e.StartsAt)
                .HasPrecision(0)
                .HasColumnName("starts_at");

            entity.HasOne(d => d.CreatedByNavigation).WithMany(p => p.TimeBlocks)
                .HasForeignKey(d => d.CreatedBy)
                .HasConstraintName("fk_time_block_created_by");
        });

        modelBuilder.Entity<VBookingStaff>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("v_booking_staff", "hh");

            entity.Property(e => e.BookingId).HasColumnName("booking_id");
            entity.Property(e => e.ClientId).HasColumnName("client_id");
            entity.Property(e => e.CreatedAt)
                .HasPrecision(0)
                .HasColumnName("created_at");
            entity.Property(e => e.Email)
                .HasMaxLength(254)
                .HasColumnName("email");
            entity.Property(e => e.EndsAt)
                .HasPrecision(0)
                .HasColumnName("ends_at");
            entity.Property(e => e.FullName)
                .HasMaxLength(100)
                .HasColumnName("full_name");
            entity.Property(e => e.Method)
                .HasMaxLength(6)
                .IsUnicode(false)
                .HasColumnName("method");
            entity.Property(e => e.Minutes).HasColumnName("minutes");
            entity.Property(e => e.PaidAt)
                .HasPrecision(0)
                .HasColumnName("paid_at");
            entity.Property(e => e.PaidCents).HasColumnName("paid_cents");
            entity.Property(e => e.PaymentState)
                .HasMaxLength(9)
                .IsUnicode(false)
                .HasColumnName("payment_state");
            entity.Property(e => e.PhoneDigits)
                .HasMaxLength(15)
                .IsUnicode(false)
                .HasColumnName("phone_digits");
            entity.Property(e => e.PriceCents).HasColumnName("price_cents");
            entity.Property(e => e.ServiceId).HasColumnName("service_id");
            entity.Property(e => e.ServiceName)
                .HasMaxLength(40)
                .HasColumnName("service_name");
            entity.Property(e => e.Source)
                .HasMaxLength(5)
                .IsUnicode(false)
                .HasColumnName("source");
            entity.Property(e => e.StartsAt)
                .HasPrecision(0)
                .HasColumnName("starts_at");
            entity.Property(e => e.Status)
                .HasMaxLength(9)
                .IsUnicode(false)
                .HasColumnName("status");
            entity.Property(e => e.TipCents).HasColumnName("tip_cents");
            entity.Property(e => e.TotalCents).HasColumnName("total_cents");
        });

        modelBuilder.Entity<VClientSummary>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("v_client_summary", "hh");

            entity.Property(e => e.BookingCount).HasColumnName("booking_count");
            entity.Property(e => e.ClientId).HasColumnName("client_id");
            entity.Property(e => e.Email)
                .HasMaxLength(254)
                .HasColumnName("email");
            entity.Property(e => e.FullName)
                .HasMaxLength(100)
                .HasColumnName("full_name");
            entity.Property(e => e.NextVisit)
                .HasPrecision(0)
                .HasColumnName("next_visit");
            entity.Property(e => e.NoteCount).HasColumnName("note_count");
            entity.Property(e => e.PhoneDigits)
                .HasMaxLength(15)
                .IsUnicode(false)
                .HasColumnName("phone_digits");
            entity.Property(e => e.UnpaidCount).HasColumnName("unpaid_count");
        });

        modelBuilder.Entity<VPaymentHistory>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("v_payment_history", "hh");

            entity.Property(e => e.BookingId).HasColumnName("booking_id");
            entity.Property(e => e.ChangedAt)
                .HasPrecision(3)
                .HasColumnName("changed_at");
            entity.Property(e => e.Method)
                .HasMaxLength(6)
                .IsUnicode(false)
                .HasColumnName("method");
            entity.Property(e => e.PaidCents).HasColumnName("paid_cents");
            entity.Property(e => e.ProcessorRef)
                .HasMaxLength(100)
                .HasColumnName("processor_ref");
            entity.Property(e => e.RecordedBy).HasColumnName("recorded_by");
            entity.Property(e => e.ReplacedAt)
                .HasPrecision(3)
                .HasColumnName("replaced_at");
            entity.Property(e => e.TipCents).HasColumnName("tip_cents");
        });

        modelBuilder.Entity<VPriceHistory>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("v_price_history", "hh");

            entity.Property(e => e.ChangedAt)
                .HasPrecision(3)
                .HasColumnName("changed_at");
            entity.Property(e => e.Minutes).HasColumnName("minutes");
            entity.Property(e => e.PriceCents).HasColumnName("price_cents");
            entity.Property(e => e.ReplacedAt)
                .HasPrecision(3)
                .HasColumnName("replaced_at");
            entity.Property(e => e.ServiceId).HasColumnName("service_id");
            entity.Property(e => e.UpdatedBy).HasColumnName("updated_by");
        });

        modelBuilder.Entity<VServiceMenu>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("v_service_menu", "hh");

            entity.Property(e => e.Description)
                .HasMaxLength(120)
                .HasColumnName("description");
            entity.Property(e => e.Minutes).HasColumnName("minutes");
            entity.Property(e => e.Name)
                .HasMaxLength(40)
                .HasColumnName("name");
            entity.Property(e => e.PriceCents).HasColumnName("price_cents");
            entity.Property(e => e.ServiceId).HasColumnName("service_id");
            entity.Property(e => e.SortOrder).HasColumnName("sort_order");
        });

        modelBuilder.Entity<VToRecord>(entity =>
        {
            entity
                .HasNoKey()
                .ToView("v_to_record", "hh");

            entity.Property(e => e.BookingId).HasColumnName("booking_id");
            entity.Property(e => e.ClientId).HasColumnName("client_id");
            entity.Property(e => e.Email)
                .HasMaxLength(254)
                .HasColumnName("email");
            entity.Property(e => e.EndsAt)
                .HasPrecision(0)
                .HasColumnName("ends_at");
            entity.Property(e => e.FullName)
                .HasMaxLength(100)
                .HasColumnName("full_name");
            entity.Property(e => e.Minutes).HasColumnName("minutes");
            entity.Property(e => e.PhoneDigits)
                .HasMaxLength(15)
                .IsUnicode(false)
                .HasColumnName("phone_digits");
            entity.Property(e => e.PriceCents).HasColumnName("price_cents");
            entity.Property(e => e.ServiceName)
                .HasMaxLength(40)
                .HasColumnName("service_name");
            entity.Property(e => e.StartsAt)
                .HasPrecision(0)
                .HasColumnName("starts_at");
        });

        modelBuilder.Entity<WeeklyHour>(entity =>
        {
            entity.HasKey(e => e.IsoWeekday).HasName("pk_weekly_hours");

            entity
                .ToTable("weekly_hours", "hh")
                .ToTable(tb => tb.IsTemporal(ttb =>
                    {
                        ttb.UseHistoryTable("weekly_hours", "hh_history");
                        ttb
                            .HasPeriodStart("valid_from")
                            .HasColumnName("valid_from");
                        ttb
                            .HasPeriodEnd("valid_to")
                            .HasColumnName("valid_to");
                    }));

            entity.Property(e => e.IsoWeekday).HasColumnName("iso_weekday");
            entity.Property(e => e.ClosesAt)
                .HasPrecision(0)
                .HasColumnName("closes_at");
            entity.Property(e => e.LunchEnd)
                .HasPrecision(0)
                .HasColumnName("lunch_end");
            entity.Property(e => e.LunchStart)
                .HasPrecision(0)
                .HasColumnName("lunch_start");
            entity.Property(e => e.OpensAt)
                .HasPrecision(0)
                .HasColumnName("opens_at");
            entity.Property(e => e.UpdatedAt)
                .HasPrecision(0)
                .HasDefaultValueSql("((sysdatetimeoffset() AT TIME ZONE 'Central Standard Time'))", "df_weekly_hours_updated")
                .HasColumnName("updated_at");
            entity.Property(e => e.UpdatedBy).HasColumnName("updated_by");

            entity.HasOne(d => d.UpdatedByNavigation).WithMany(p => p.WeeklyHours)
                .HasForeignKey(d => d.UpdatedBy)
                .HasConstraintName("fk_weekly_hours_updated_by");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}

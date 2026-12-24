using System;
using Microsoft.EntityFrameworkCore;
using Volo.Abp.AuditLogging.EntityFrameworkCore;
using Volo.Abp.BackgroundJobs.EntityFrameworkCore;
using Volo.Abp.BlobStoring.Database.EntityFrameworkCore;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.Modeling;
using Volo.Abp.FeatureManagement.EntityFrameworkCore;
using Volo.Abp.Identity;
using Volo.Abp.Identity.EntityFrameworkCore;
using Volo.Abp.PermissionManagement.EntityFrameworkCore;
using Volo.Abp.SettingManagement.EntityFrameworkCore;
using Volo.Abp.OpenIddict.EntityFrameworkCore;
using Volo.Abp.TenantManagement;
using Volo.Abp.TenantManagement.EntityFrameworkCore;
using BookingHotel.Identity;
using BookingHotel.Approvals;
using BookingHotel.Hotels;
using BookingHotel.PublicHotels;
using BookingHotel.Organization;
using BookingHotel.Rooms;
using BookingHotel.Bookings;
using BookingHotel.Guests;
using BookingHotel.Complaints;
using BookingHotel.Reviews;
using BookingHotel.Payments;
using BookingHotel.Notifications;
using BookingHotel.Folios;
using BookingHotel.Promotions;

namespace BookingHotel.EntityFrameworkCore;

[ReplaceDbContext(typeof(IIdentityDbContext))]
[ReplaceDbContext(typeof(ITenantManagementDbContext))]
[ConnectionStringName("Default")]
public class BookingHotelDbContext :
    AbpDbContext<BookingHotelDbContext>,
    ITenantManagementDbContext,
    IIdentityDbContext
{
    /* Add DbSet properties for your Aggregate Roots / Entities here. */
    public DbSet<Hotel> Hotels { get; set; }
    public DbSet<HotelImage> HotelImages { get; set; }
    public DbSet<HotelSuspensionRecord> HotelSuspensionRecords { get; set; }
    public DbSet<TenantOrganizationProfile> TenantOrganizationProfiles { get; set; }
    public DbSet<UserHotelAssignment> UserHotelAssignments { get; set; }
    public DbSet<OperationalApprovalTicket> OperationalApprovalTickets { get; set; }

    // Phân hệ Quản lý cơ sở buồng phòng & Đặt phòng (RM-008 & RM-010)
    public DbSet<RoomType> RoomTypes { get; set; }
    public DbSet<Room> Rooms { get; set; }
    public DbSet<RoomClosure> RoomClosures { get; set; }
    public DbSet<AffectedBookingResolution> AffectedBookingResolutions { get; set; }
    public DbSet<RatePlan> RatePlans { get; set; }
    public DbSet<HotelRatePlan> HotelRatePlans { get; set; }
    public DbSet<DailyRateOverride> DailyRateOverrides { get; set; }
    public DbSet<RoomPriceOverride> RoomPriceOverrides { get; set; }
    public DbSet<PricingAuditLog> PricingAuditLogs { get; set; }
    public DbSet<Booking> Bookings { get; set; }
    public DbSet<BookingRoomGuest> BookingRoomGuests { get; set; }
    public DbSet<BookingStayExtension> BookingStayExtensions { get; set; }
    public DbSet<BookingRoomAddition> BookingRoomAdditions { get; set; }
    public DbSet<StayOperationAuditLog> StayOperationAuditLogs { get; set; }
    public DbSet<PaymentTransaction> PaymentTransactions { get; set; }
    public DbSet<RoomAssignment> RoomAssignments { get; set; }
    public DbSet<InternalGuestNote> InternalGuestNotes { get; set; }
    public DbSet<Complaint> Complaints { get; set; }
    public DbSet<Review> Reviews { get; set; }
    public DbSet<ReviewReport> ReviewReports { get; set; }
    public DbSet<CustomerFavoriteHotel> CustomerFavoriteHotels { get; set; }
    public DbSet<CustomerNotification> CustomerNotifications { get; set; }
    public DbSet<CustomerEmailLog> CustomerEmailLogs { get; set; }
    public DbSet<StaffNotification> StaffNotifications { get; set; }
    public DbSet<StaffNotificationReadState> StaffNotificationReadStates { get; set; }
    public DbSet<HotelExtraService> HotelExtraServices { get; set; }
    public DbSet<Folio> Folios { get; set; }
    public DbSet<FolioLineItem> FolioLineItems { get; set; }
    public DbSet<UserRefreshToken> UserRefreshTokens { get; set; }
    public DbSet<Promotion> Promotions { get; set; }
    public DbSet<PlatformPromotion> PlatformPromotions { get; set; }
    public DbSet<CustomerClaimedPromotion> CustomerClaimedPromotions { get; set; }
    public DbSet<RoomInventoryHold> RoomInventoryHolds { get; set; }


    #region Entities from the modules

    /* Notice: We only implemented IIdentityProDbContext and ISaasDbContext
     * and replaced them for this DbContext. This allows you to perform JOIN
     * queries for the entities of these modules over the repositories easily. You
     * typically don't need that for other modules. But, if you need, you can
     * implement the DbContext interface of the needed module and use ReplaceDbContext
     * attribute just like IIdentityProDbContext and ISaasDbContext.
     *
     * More info: Replacing a DbContext of a module ensures that the related module
     * uses this DbContext on runtime. Otherwise, it will use its own DbContext class.
     */

    // Identity
    public DbSet<IdentityUser> Users { get; set; }
    public DbSet<IdentityRole> Roles { get; set; }
    public DbSet<IdentityClaimType> ClaimTypes { get; set; }
    public DbSet<OrganizationUnit> OrganizationUnits { get; set; }
    public DbSet<IdentitySecurityLog> SecurityLogs { get; set; }
    public DbSet<IdentityLinkUser> LinkUsers { get; set; }
    public DbSet<IdentityUserDelegation> UserDelegations { get; set; }
    public DbSet<IdentitySession> Sessions { get; set; }

    // Tenant Management
    public DbSet<Tenant> Tenants { get; set; }
    public DbSet<TenantConnectionString> TenantConnectionStrings { get; set; }

    #endregion

    public BookingHotelDbContext(DbContextOptions<BookingHotelDbContext> options)
        : base(options)
    {

    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        /* Include modules to your migration db context */

        builder.ConfigurePermissionManagement();
        builder.ConfigureSettingManagement();
        builder.ConfigureBackgroundJobs();
        builder.ConfigureAuditLogging();
        builder.ConfigureFeatureManagement();
        builder.ConfigureIdentity();
        builder.ConfigureOpenIddict();
        builder.ConfigureTenantManagement();
        builder.ConfigureBlobStoring();

        /* Configure your own tables/entities inside here */

        builder.Entity<UserHotelAssignment>(b =>
        {
            b.ToTable(BookingHotelConsts.DbTablePrefix + "UserHotelAssignments", BookingHotelConsts.DbSchema);
            b.ConfigureByConvention();

            b.Property(x => x.UserId).IsRequired();
            b.Property(x => x.HotelId).IsRequired();
            b.Property(x => x.AssignedDate).IsRequired();
            b.Property(x => x.IsPrimary).IsRequired().HasDefaultValue(true);
            b.Property(x => x.IsActive).IsRequired().HasDefaultValue(true);
            b.Property(x => x.UnassignedAt);

            b.Ignore(x => x.AssignedAt);

            b.HasIndex(x => new { x.TenantId, x.UserId, x.HotelId, x.IsActive });
            b.HasIndex(x => new { x.TenantId, x.UserId, x.IsActive });
            b.HasIndex(x => new { x.TenantId, x.HotelId, x.IsActive });
        });

        builder.Entity<OperationalApprovalTicket>(b =>
        {
            b.ToTable(BookingHotelConsts.DbTablePrefix + "OperationalApprovalTickets", BookingHotelConsts.DbSchema);
            b.ConfigureByConvention();

            b.Property(x => x.HotelId).IsRequired();
            b.Property(x => x.TicketType).IsRequired();
            b.Property(x => x.Status).IsRequired().HasDefaultValue(ApprovalTicketStatus.Pending);
            b.Property(x => x.RequestedByStaffId).IsRequired();
            b.Property(x => x.RequestedByStaffName).IsRequired().HasMaxLength(256);
            b.Property(x => x.Reason).IsRequired().HasMaxLength(1000);
            b.Property(x => x.RoomNumber).HasMaxLength(32);
            b.Property(x => x.Amount).HasPrecision(18, 2);
            b.Property(x => x.DiscountPercent).HasPrecision(5, 2);
            b.Property(x => x.ReviewedByManagerName).HasMaxLength(256);
            b.Property(x => x.RejectionReason).HasMaxLength(1000);

            b.HasIndex(x => new { x.TenantId, x.HotelId, x.Status });
            b.HasIndex(x => new { x.TenantId, x.RequestedByStaffId, x.Status });
            b.HasIndex(x => x.BookingId);
        });

        builder.Entity<Hotel>(b =>
        {
            b.ToTable(BookingHotelConsts.DbTablePrefix + "Hotels", BookingHotelConsts.DbSchema);
            b.ConfigureByConvention();

            b.Property(x => x.Name).IsRequired().HasMaxLength(256);
            b.Property(x => x.Code).IsRequired().HasMaxLength(32);
            b.Property(x => x.Address).IsRequired().HasMaxLength(512);
            b.Property(x => x.City).IsRequired().HasMaxLength(128);
            b.Property(x => x.Phone).HasColumnName("PhoneNumber").IsRequired().HasMaxLength(32);
            b.Property(x => x.Email).IsRequired().HasMaxLength(256);
            b.Property(x => x.StarRating).IsRequired().HasDefaultValue(5);
            b.Property(x => x.RoomCount).HasColumnName("TotalRooms").IsRequired().HasDefaultValue(50);
            b.Property(x => x.ManagerName).HasMaxLength(256);
            b.Property(x => x.Status).IsRequired().HasDefaultValue(HotelStatus.Operating);
            b.Property(x => x.StandardCheckInTime).IsRequired().HasDefaultValue(new TimeSpan(14, 0, 0));
            b.Property(x => x.StandardCheckOutTime).IsRequired().HasDefaultValue(new TimeSpan(12, 0, 0));
            b.Property(x => x.TurnoverBufferMinutes).IsRequired().HasDefaultValue(60);
            b.Property(x => x.TimeZoneId).IsRequired().HasMaxLength(64).HasDefaultValue("Asia/Ho_Chi_Minh");
            b.Property(x => x.BookingCutoffDays).IsRequired().HasDefaultValue(14);
            b.Property(x => x.AllowEarlyCheckIn).IsRequired().HasDefaultValue(true);
            b.Property(x => x.EarliestAllowedCheckInTime).IsRequired().HasDefaultValue(new TimeSpan(6, 0, 0));
            b.Property(x => x.EarlyCheckInTiersJson).HasMaxLength(4000);
            b.Property(x => x.CheckOutGraceMinutes).IsRequired().HasDefaultValue(15);
            b.Property(x => x.CheckOutAlertLeadMinutes).IsRequired().HasDefaultValue(60);
            b.Property(x => x.AllowLateCheckOut).IsRequired().HasDefaultValue(true);
            b.Property(x => x.LatestAllowedCheckOutTime).IsRequired().HasDefaultValue(new TimeSpan(21, 0, 0));
            b.Property(x => x.LateCheckOutTiersJson).HasMaxLength(4000);
            b.Property(x => x.EarlyCheckOutPenaltyType).IsRequired().HasDefaultValue(EarlyCheckOutPenaltyType.Free);
            b.Property(x => x.EarlyCheckOutPenaltyValue).HasPrecision(18, 2).HasDefaultValue(0m);
            b.Property(x => x.AutoNoShowEnabled).IsRequired().HasDefaultValue(true);
            b.Property(x => x.NoShowCutoffTime).IsRequired().HasDefaultValue(new TimeSpan(23, 59, 0));
            b.Property(x => x.NoShowCutoffNextDay).IsRequired().HasDefaultValue(false);

            b.HasMany(x => x.SuspensionRecords)
                .WithOne()
                .HasForeignKey(x => x.HotelId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            b.HasMany(x => x.Images)
                .WithOne()
                .HasForeignKey(x => x.HotelId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            b.HasIndex(x => new { x.TenantId, x.Code }).IsUnique().HasFilter("[IsDeleted] = 0");
            b.HasIndex(x => new { x.TenantId, x.Status });
        });

        builder.Entity<HotelImage>(b =>
        {
            b.ToTable(BookingHotelConsts.DbTablePrefix + "HotelImages", BookingHotelConsts.DbSchema);
            b.ConfigureByConvention();

            b.Property(x => x.HotelId).IsRequired();
            b.Property(x => x.Url).IsRequired().HasMaxLength(1024);
            b.Property(x => x.PublicId).IsRequired().HasMaxLength(512);
            b.Property(x => x.Caption).HasMaxLength(500);
            b.Property(x => x.IsPrimary).IsRequired().HasDefaultValue(false);
            b.Property(x => x.SortOrder).IsRequired().HasDefaultValue(0);

            b.HasIndex(x => new { x.TenantId, x.HotelId, x.SortOrder });
            b.HasIndex(x => new { x.TenantId, x.HotelId, x.IsPrimary });
        });

        builder.Entity<HotelSuspensionRecord>(b =>
        {
            b.ToTable(BookingHotelConsts.DbTablePrefix + "HotelSuspensionRecords", BookingHotelConsts.DbSchema);
            b.ConfigureByConvention();

            b.Property(x => x.HotelId).IsRequired();
            b.Property(x => x.SuspensionType).IsRequired();
            b.Property(x => x.StartDate).IsRequired();
            b.Property(x => x.EndDate);
            b.Property(x => x.Reason).HasMaxLength(1000);
            b.Property(x => x.AffectedBookingsCount).IsRequired().HasDefaultValue(0);

            b.HasIndex(x => new { x.TenantId, x.HotelId });
            b.HasIndex(x => new { x.TenantId, x.SuspensionType });
        });

        builder.Entity<TenantOrganizationProfile>(b =>
        {
            b.ToTable(BookingHotelConsts.DbTablePrefix + "TenantOrganizationProfiles", BookingHotelConsts.DbSchema);
            b.ConfigureByConvention();

            b.Property(x => x.OrganizationName).IsRequired().HasMaxLength(256);
            b.Property(x => x.LogoUrl).HasMaxLength(1024);
            b.Property(x => x.HeadquarterAddress).HasMaxLength(512);
            b.Property(x => x.Hotline).HasMaxLength(32);
            b.Property(x => x.ContactEmail).HasMaxLength(256);
            b.Property(x => x.WebsiteUrl).HasMaxLength(512);
            b.Property(x => x.DefaultCheckInTime).IsRequired().HasDefaultValue(new TimeSpan(14, 0, 0));
            b.Property(x => x.DefaultCheckOutTime).IsRequired().HasDefaultValue(new TimeSpan(12, 0, 0));
            b.Property(x => x.CancellationPolicyJson).HasMaxLength(4000);

            b.HasIndex(x => x.TenantId).IsUnique();
        });

        /* Cấu hình các bảng Phân hệ Quản lý buồng phòng & Đặt phòng (RM-008) */

        builder.Entity<RoomType>(b =>
        {
            b.ToTable(BookingHotelConsts.DbTablePrefix + "RoomTypes", BookingHotelConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.HotelId).IsRequired();
            b.Property(x => x.Name).IsRequired().HasMaxLength(128);
            b.Property(x => x.Description).HasMaxLength(2048);
            b.Property(x => x.BasePrice).HasPrecision(18, 2);
            b.Property(x => x.AmenitiesJson).HasMaxLength(4000);
            b.HasIndex(x => new { x.TenantId, x.HotelId, x.Name });
        });

        builder.Entity<Room>(b =>
        {
            b.ToTable(BookingHotelConsts.DbTablePrefix + "Rooms", BookingHotelConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.HotelId).IsRequired();
            b.Property(x => x.RoomTypeId).IsRequired();
            b.Property(x => x.RoomNumber).IsRequired().HasMaxLength(32);
            b.Property(x => x.Building).HasMaxLength(64);
            b.Property(x => x.Description).HasMaxLength(2048);
            b.Property(x => x.IsActive).IsRequired().HasDefaultValue(true);
            b.Property(x => x.OccupancyStatus).IsRequired().HasDefaultValue(RoomOccupancyStatus.Vacant);
            b.Property(x => x.MaintenanceReason).HasMaxLength(1000);
            b.Property(x => x.OutOfServiceReason).HasMaxLength(1000);
            b.HasIndex(x => new { x.TenantId, x.HotelId, x.RoomNumber }).IsUnique().HasFilter("[IsDeleted] = 0");
            b.HasIndex(x => new { x.TenantId, x.HotelId, x.OperationalStatus });
            b.HasIndex(x => new { x.TenantId, x.HotelId, x.OccupancyStatus });
            b.HasIndex(x => new { x.TenantId, x.HotelId, x.Floor });
        });

        builder.Entity<RoomClosure>(b =>
        {
            b.ToTable(BookingHotelConsts.DbTablePrefix + "RoomClosures", BookingHotelConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.HotelId).IsRequired();
            b.Property(x => x.RoomId).IsRequired();
            b.Property(x => x.ClosureType).IsRequired();
            b.Property(x => x.Reason).IsRequired().HasMaxLength(500);
            b.Property(x => x.IncidentDescription).HasMaxLength(2000);
            b.Property(x => x.StartDate).IsRequired();
            b.Property(x => x.Status).IsRequired().HasDefaultValue(RoomClosureStatus.Active);
            b.HasIndex(x => new { x.TenantId, x.HotelId, x.Status });
            b.HasIndex(x => new { x.TenantId, x.RoomId, x.Status, x.StartDate, x.EndDate });
        });

        builder.Entity<AffectedBookingResolution>(b =>
        {
            b.ToTable(BookingHotelConsts.DbTablePrefix + "AffectedBookingResolutions", BookingHotelConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.RoomClosureId).IsRequired();
            b.Property(x => x.BookingId).IsRequired();
            b.Property(x => x.Notes).HasMaxLength(1000);
            b.HasIndex(x => new { x.TenantId, x.RoomClosureId });
            b.HasIndex(x => new { x.TenantId, x.BookingId });
        });

        builder.Entity<RatePlan>(b =>
        {
            b.ToTable(BookingHotelConsts.DbTablePrefix + "RatePlans", BookingHotelConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Name).IsRequired().HasMaxLength(128);
            b.Property(x => x.Code).IsRequired().HasMaxLength(32);
            b.Property(x => x.Description).HasMaxLength(2048);
            b.Property(x => x.DefaultPriceAdjustmentPercent).HasPrecision(5, 2);
            b.HasIndex(x => new { x.TenantId, x.Code }).IsUnique().HasFilter("[IsDeleted] = 0");
        });

        builder.Entity<HotelRatePlan>(b =>
        {
            b.ToTable(BookingHotelConsts.DbTablePrefix + "HotelRatePlans", BookingHotelConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.HotelId).IsRequired();
            b.Property(x => x.RoomTypeId).IsRequired();
            b.Property(x => x.RatePlanId).IsRequired();
            b.Property(x => x.CustomBasePrice).HasPrecision(18, 2);
            b.Property(x => x.PriceMultiplier).HasPrecision(5, 2);
            b.Property(x => x.MinNights);
            b.Property(x => x.MaxNights);
            b.HasIndex(x => new { x.TenantId, x.HotelId, x.RoomTypeId, x.RatePlanId }).IsUnique().HasFilter("[IsDeleted] = 0");
        });

        builder.Entity<DailyRateOverride>(b =>
        {
            b.ToTable(BookingHotelConsts.DbTablePrefix + "DailyRateOverrides", BookingHotelConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.HotelId).IsRequired();
            b.Property(x => x.RoomTypeId).IsRequired();
            b.Property(x => x.Date).IsRequired();
            b.Property(x => x.OverridePrice).HasPrecision(18, 2);
            b.HasIndex(x => new { x.TenantId, x.HotelId, x.RoomTypeId, x.Date }).IsUnique().HasFilter("[IsDeleted] = 0");
        });

        builder.Entity<RoomPriceOverride>(b =>
        {
            b.ToTable(BookingHotelConsts.DbTablePrefix + "RoomPriceOverrides", BookingHotelConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.HotelId).IsRequired();
            b.Property(x => x.RoomTypeId).IsRequired();
            b.Property(x => x.RatePlanId).IsRequired();
            b.Property(x => x.StartDate).IsRequired();
            b.Property(x => x.EndDate).IsRequired();
            b.Property(x => x.AdjustmentType).IsRequired();
            b.Property(x => x.AdjustmentValue).HasPrecision(18, 2);
            b.Property(x => x.CalculatedEffectivePrice).HasPrecision(18, 2);
            b.Property(x => x.IsClosedToArrival).IsRequired().HasDefaultValue(false);
            b.Property(x => x.IsClosedToDeparture).IsRequired().HasDefaultValue(false);
            b.Property(x => x.CreatorName).IsRequired().HasMaxLength(256);

            b.HasIndex(x => new { x.TenantId, x.HotelId, x.RoomTypeId, x.RatePlanId, x.StartDate, x.EndDate })
                .HasDatabaseName("IX_RoomPriceOverrides_Scope_Dates")
                .HasFilter("[IsDeleted] = 0");
            b.HasIndex(x => new { x.TenantId, x.HotelId, x.RoomTypeId })
                .HasDatabaseName("IX_RoomPriceOverrides_Hotel_RoomType")
                .HasFilter("[IsDeleted] = 0");
        });

        builder.Entity<PricingAuditLog>(b =>
        {
            b.ToTable(BookingHotelConsts.DbTablePrefix + "PricingAuditLogs", BookingHotelConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.HotelId).IsRequired();
            b.Property(x => x.RoomTypeId).IsRequired();
            b.Property(x => x.RoomTypeName).IsRequired().HasMaxLength(128);
            b.Property(x => x.RatePlanId).IsRequired();
            b.Property(x => x.RatePlanCode).IsRequired().HasMaxLength(32);
            b.Property(x => x.RatePlanName).IsRequired().HasMaxLength(128);
            b.Property(x => x.ActionType).IsRequired();
            b.Property(x => x.ActorId).IsRequired();
            b.Property(x => x.ActorName).IsRequired().HasMaxLength(256);
            b.Property(x => x.ActionTime).IsRequired();
            b.Property(x => x.BeforeValueJson).HasMaxLength(4000);
            b.Property(x => x.AfterValueJson).HasMaxLength(4000);
            b.Property(x => x.SummaryNote).HasMaxLength(500);

            b.HasIndex(x => new { x.TenantId, x.HotelId, x.ActionTime })
                .HasDatabaseName("IX_PricingAuditLogs_Hotel_Time");
            b.HasIndex(x => new { x.TenantId, x.HotelId, x.RoomTypeId, x.RatePlanId, x.ActionTime })
                .HasDatabaseName("IX_PricingAuditLogs_Scope_Time");
            b.HasIndex(x => new { x.TenantId, x.HotelId, x.ActionType, x.ActionTime })
                .HasDatabaseName("IX_PricingAuditLogs_Hotel_Action_Time");
        });

        builder.Entity<Booking>(b =>
        {
            b.ToTable(BookingHotelConsts.DbTablePrefix + "Bookings", BookingHotelConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.HotelId).IsRequired();
            b.Property(x => x.RatePlanCode).HasMaxLength(32).HasDefaultValue(string.Empty);
            b.Property(x => x.RatePlanName).HasMaxLength(128).HasDefaultValue(string.Empty);
            b.Property(x => x.RoomsCount).IsRequired().HasDefaultValue(1);
            b.Property(x => x.AdultsCount).IsRequired().HasDefaultValue(2);
            b.Property(x => x.ChildrenCount).IsRequired().HasDefaultValue(0);
            b.Property(x => x.BookingCode).IsRequired().HasMaxLength(32);
            b.Property(x => x.GuestFullName).IsRequired().HasMaxLength(128);
            b.Property(x => x.GuestPhone).IsRequired().HasMaxLength(32);
            b.Property(x => x.GuestEmail).HasMaxLength(128);
            b.Property(x => x.BookerCountry).HasMaxLength(128);
            b.Property(x => x.IsBookingForSomeoneElse).IsRequired().HasDefaultValue(false);
            b.Property(x => x.GuestIdentityNumberMasked).HasMaxLength(32);
            b.Property(x => x.IsIdentityVerified).IsRequired().HasDefaultValue(false);
            b.Property(x => x.TotalAmount).HasPrecision(18, 2);
            b.Property(x => x.DepositAmount).HasPrecision(18, 2);
            b.Property(x => x.ExpectedPaymentAmount).HasPrecision(18, 2).HasDefaultValue(0m);
            b.Property(x => x.PaymentPolicy).IsRequired().HasDefaultValue(BookingPaymentPolicy.PayAtHotel);
            b.Property(x => x.PenaltyAmount).HasPrecision(18, 2);
            b.Property(x => x.ContractNotes).HasMaxLength(2000);
            b.Property(x => x.WaivePenaltyReason).HasMaxLength(1000);
            b.Property(x => x.SpecialRequests).HasMaxLength(2000);
            b.Property(x => x.FrontdeskNotes).HasMaxLength(2000);
            b.Property(x => x.CancellationReason).HasMaxLength(1000);
            b.Property(x => x.RejectionReason).HasMaxLength(1000);
            b.Property(x => x.IdempotencyKey).HasMaxLength(64);
            b.Property(x => x.PricingSnapshotJson);
            b.Property(x => x.OutstandingCheckoutReason).HasMaxLength(1000);
            b.Property(x => x.OutstandingCheckoutApprovedByUserName).HasMaxLength(256);
            b.Property(x => x.OutstandingAmountAtCheckout).HasPrecision(18, 2);
            b.Property(x => x.IsEarlyCheckIn).IsRequired().HasDefaultValue(false);
            b.Property(x => x.EarlyCheckInMinutes).IsRequired().HasDefaultValue(0);
            b.Property(x => x.EarlyCheckInFee).HasPrecision(18, 2).HasDefaultValue(0m);
            b.Property(x => x.EarlyCheckInOriginalFee).HasPrecision(18, 2).HasDefaultValue(0m);
            b.Property(x => x.EarlyCheckInWaived).IsRequired().HasDefaultValue(false);
            b.Property(x => x.EarlyCheckInWaivedReason).HasMaxLength(1000);
            b.Property(x => x.EarlyCheckInWaivedByUserName).HasMaxLength(256);
            b.HasIndex(x => x.EarlyCheckInApprovalTicketId)
                .HasDatabaseName("IX_AppBookings_EarlyCheckInApprovalTicketId")
                .HasFilter("[EarlyCheckInApprovalTicketId] IS NOT NULL");

            b.Property(x => x.IsEarlyCheckOut).IsRequired().HasDefaultValue(false);
            b.Property(x => x.EarlyCheckOutReleasedNights).IsRequired().HasDefaultValue(0);
            b.Property(x => x.EarlyCheckOutPenaltyAmount).HasPrecision(18, 2).HasDefaultValue(0m);
            b.Property(x => x.EarlyCheckOutOriginalPenaltyAmount).HasPrecision(18, 2).HasDefaultValue(0m);
            b.Property(x => x.EarlyCheckOutPenaltyWaived).IsRequired().HasDefaultValue(false);
            b.Property(x => x.EarlyCheckOutPenaltyWaivedReason).HasMaxLength(500);
            b.Property(x => x.EarlyCheckOutPenaltyWaivedByUserName).HasMaxLength(256);
            b.Property(x => x.EarlyCheckOutRefundDueAmount).HasPrecision(18, 2).HasDefaultValue(0m);
            b.Property(x => x.EarlyCheckOutRefundStatus).IsRequired().HasDefaultValue(BookingRefundStatus.None);
            b.Property(x => x.EarlyCheckOutRefundedByUserName).HasMaxLength(256);
            b.Property(x => x.EarlyCheckOutRefundMethod).HasMaxLength(128);
            b.Property(x => x.EarlyCheckOutRefundNotes).HasMaxLength(500);
            b.Property(x => x.CancellationRefundDueAmount).HasPrecision(18, 2).HasDefaultValue(0m);
            b.Property(x => x.CancellationRefundStatus).IsRequired().HasDefaultValue(BookingRefundStatus.None);
            b.Property(x => x.CancellationRefundedByUserName).HasMaxLength(256);
            b.Property(x => x.CancellationRefundMethod).HasMaxLength(128);
            b.Property(x => x.CancellationRefundNotes).HasMaxLength(500);
            b.Property(x => x.IsLateCheckOut).IsRequired().HasDefaultValue(false);
            b.Property(x => x.LateCheckOutMinutes).IsRequired().HasDefaultValue(0);
            b.Property(x => x.LateCheckOutFee).HasPrecision(18, 2).HasDefaultValue(0m);
            b.Property(x => x.LateCheckOutOriginalFee).HasPrecision(18, 2).HasDefaultValue(0m);
            b.Property(x => x.LateCheckOutWaived).IsRequired().HasDefaultValue(false);
            b.Property(x => x.LateCheckOutWaivedReason).HasMaxLength(500);
            b.Property(x => x.LateCheckOutWaivedByUserName).HasMaxLength(256);
            b.Property(x => x.NoShowReason).HasMaxLength(500);
            b.Property(x => x.IsAutoNoShow).IsRequired().HasDefaultValue(false);
            b.Property(x => x.IsLateArrivalGuaranteed).IsRequired().HasDefaultValue(false);
            b.Property(x => x.LateArrivalNotes).HasMaxLength(500);
            b.Property(x => x.PromotionCode).HasMaxLength(PromotionConsts.MaxCodeLength);
            b.Property(x => x.OriginalTotalAmount).HasPrecision(18, 2).HasDefaultValue(0m);
            b.Property(x => x.DiscountAmount).HasPrecision(18, 2).HasDefaultValue(0m);
            b.Property(x => x.PlatformPromotionCode).HasMaxLength(PromotionConsts.MaxCodeLength);
            b.Property(x => x.PlatformDiscountAmount).HasPrecision(18, 2).HasDefaultValue(0m);
            b.HasIndex(x => new { x.PromotionId, x.GuestId })
                .HasDatabaseName("IX_AppBookings_Promotion_Guest")
                .HasFilter("[PromotionId] IS NOT NULL AND [IsDeleted] = 0");
            b.HasIndex(x => new { x.PlatformPromotionId, x.GuestId })
                .HasDatabaseName("IX_AppBookings_PlatformPromotion_Guest")
                .HasFilter("[PlatformPromotionId] IS NOT NULL AND [IsDeleted] = 0");
            b.HasIndex(x => new { x.HotelId, x.BookingStatus, x.CheckInDate })
                .HasDatabaseName("IX_AppBookings_Hotel_Status_CheckInDate");
            b.HasIndex(x => x.EarlyCheckOutApprovalTicketId)
                .HasDatabaseName("IX_AppBookings_EarlyCheckOutApprovalTicketId")
                .HasFilter("[EarlyCheckOutApprovalTicketId] IS NOT NULL");
            b.HasIndex(x => x.LateCheckOutApprovalTicketId)
                .HasDatabaseName("IX_AppBookings_LateCheckOutApprovalTicketId")
                .HasFilter("[LateCheckOutApprovalTicketId] IS NOT NULL");
            b.HasIndex(x => x.ParentBookingId)
                .HasDatabaseName("IX_AppBookings_ParentBookingId")
                .HasFilter("[ParentBookingId] IS NOT NULL");

            b.HasMany(x => x.RoomGuests)
                .WithOne()
                .HasForeignKey(x => x.BookingId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            b.HasIndex(x => new { x.TenantId, x.BookingCode }).IsUnique().HasFilter("[IsDeleted] = 0");
            b.HasIndex(x => new { x.TenantId, x.HotelId, x.BookingStatus });
            b.HasIndex(x => new { x.TenantId, x.HotelId, x.CheckInDate, x.CheckOutDate });
            b.HasIndex(x => new { x.TenantId, x.HotelId, x.RoomTypeId })
                .HasDatabaseName("IX_AppBookings_Tenant_Hotel_RoomType");
            b.HasIndex(x => new { x.GuestId, x.CreationTime })
                .HasDatabaseName("IX_AppBookings_GuestId_CreationTime");
            b.HasIndex(x => new { x.GuestId, x.IdempotencyKey })
                .IsUnique()
                .HasDatabaseName("UX_AppBookings_Guest_IdempotencyKey")
                .HasFilter("[IdempotencyKey] IS NOT NULL AND [IsDeleted] = 0");
        });

        builder.Entity<BookingRoomGuest>(b =>
        {
            b.ToTable(BookingHotelConsts.DbTablePrefix + "BookingRoomGuests", BookingHotelConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.BookingId).IsRequired();
            b.Property(x => x.RoomIndex).IsRequired();
            b.Property(x => x.GuestFullName).IsRequired().HasMaxLength(128);
            b.Property(x => x.GuestNationality).HasMaxLength(128);
            b.Property(x => x.GuestContactInfo).HasMaxLength(128);
            b.Property(x => x.IsSameAsBooker).IsRequired().HasDefaultValue(true);

            b.HasIndex(x => new { x.BookingId, x.RoomIndex })
                .IsUnique()
                .HasDatabaseName("IX_AppBookingRoomGuests_Booking_RoomIndex")
                .HasFilter("[IsDeleted] = 0");
        });

        builder.Entity<BookingStayExtension>(b =>
        {
            b.ToTable(BookingHotelConsts.DbTablePrefix + "BookingStayExtensions", BookingHotelConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.HotelId).IsRequired();
            b.Property(x => x.BookingId).IsRequired();
            b.Property(x => x.PreviousCheckOutDate).IsRequired();
            b.Property(x => x.NewCheckOutDate).IsRequired();
            b.Property(x => x.AddedNights).IsRequired();
            b.Property(x => x.RoomsCount).IsRequired().HasDefaultValue(1);
            b.Property(x => x.RatePlanCodeSnapshot).IsRequired().HasMaxLength(32);
            b.Property(x => x.RatePlanNameSnapshot).IsRequired().HasMaxLength(128);
            b.Property(x => x.IsAlternativeRatePlan).IsRequired().HasDefaultValue(false);
            b.Property(x => x.DailyBreakdownJson).IsRequired();
            b.Property(x => x.PreviousTotalAmount).HasPrecision(18, 2);
            b.Property(x => x.AdditionalAmount).HasPrecision(18, 2);
            b.Property(x => x.NewTotalAmount).HasPrecision(18, 2);
            b.Property(x => x.Notes).HasMaxLength(1000);
            b.Property(x => x.ProcessedByUserName).HasMaxLength(256);

            b.HasOne<Booking>()
                .WithMany()
                .HasForeignKey(x => x.BookingId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            b.HasIndex(x => new { x.TenantId, x.BookingId, x.CreationTime })
                .HasDatabaseName("IX_AppBookingStayExtensions_BookingId_CreationTime");
            b.HasIndex(x => new { x.TenantId, x.HotelId, x.CreationTime })
                .HasDatabaseName("IX_AppBookingStayExtensions_HotelId_CreationTime");
        });

        builder.Entity<BookingRoomAddition>(b =>
        {
            b.ToTable(BookingHotelConsts.DbTablePrefix + "BookingRoomAdditions", BookingHotelConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.HotelId).IsRequired();
            b.Property(x => x.ParentBookingId).IsRequired();
            b.Property(x => x.LinkedBookingCode).HasMaxLength(64);
            b.Property(x => x.Mode).IsRequired();
            b.Property(x => x.RoomTypeId).IsRequired();
            b.Property(x => x.RoomTypeNameSnapshot).IsRequired().HasMaxLength(256);
            b.Property(x => x.RatePlanCodeSnapshot).IsRequired().HasMaxLength(32);
            b.Property(x => x.RatePlanNameSnapshot).HasMaxLength(256);
            b.Property(x => x.CheckInDate).IsRequired();
            b.Property(x => x.CheckOutDate).IsRequired();
            b.Property(x => x.Nights).IsRequired();
            b.Property(x => x.AddedRoomsCount).IsRequired().HasDefaultValue(1);
            b.Property(x => x.AssignedRoomNumbersSnapshot).HasMaxLength(500);
            b.Property(x => x.DailyBreakdownJson).IsRequired().HasDefaultValue("[]");
            b.Property(x => x.AdditionalAmount).HasPrecision(18, 2);
            b.Property(x => x.Notes).HasMaxLength(1000);
            b.Property(x => x.ProcessedByUserName).HasMaxLength(256);

            b.HasIndex(x => new { x.HotelId, x.ParentBookingId })
                .HasDatabaseName("IX_AppBookingRoomAdditions_HotelId_ParentBookingId");
            b.HasIndex(x => x.LinkedBookingId)
                .HasDatabaseName("IX_AppBookingRoomAdditions_LinkedBookingId")
                .HasFilter("[LinkedBookingId] IS NOT NULL");
        });

        builder.Entity<StayOperationAuditLog>(b =>
        {
            b.ToTable(BookingHotelConsts.DbTablePrefix + "StayOperationAuditLogs", BookingHotelConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.HotelId).IsRequired();
            b.Property(x => x.BookingId).IsRequired();
            b.Property(x => x.BookingCode).IsRequired().HasMaxLength(32);
            b.Property(x => x.ActionType).IsRequired();
            b.Property(x => x.ActorUserId).IsRequired();
            b.Property(x => x.ActorUserName).IsRequired().HasMaxLength(256);
            b.Property(x => x.ActionTime).IsRequired();
            b.Property(x => x.BeforeValueJson).HasMaxLength(4000);
            b.Property(x => x.AfterValueJson).HasMaxLength(4000);
            b.Property(x => x.Reason).HasMaxLength(1000);

            b.HasOne<Booking>()
                .WithMany()
                .HasForeignKey(x => x.BookingId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            b.HasIndex(x => new { x.TenantId, x.BookingId, x.ActionTime })
                .HasDatabaseName("IX_AppStayOperationAuditLogs_BookingId_ActionTime");
            b.HasIndex(x => new { x.TenantId, x.HotelId, x.ActionTime })
                .HasDatabaseName("IX_AppStayOperationAuditLogs_HotelId_ActionTime");
            b.HasIndex(x => new { x.TenantId, x.HotelId, x.ActionType, x.ActionTime })
                .HasDatabaseName("IX_AppStayOperationAuditLogs_HotelId_ActionType_ActionTime");
        });

        builder.Entity<PaymentTransaction>(b =>
        {
            b.ToTable(BookingHotelConsts.DbTablePrefix + "PaymentTransactions", BookingHotelConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.BookingId).IsRequired();
            b.Property(x => x.HotelId).IsRequired();
            b.Property(x => x.TransactionCode).IsRequired().HasMaxLength(64);
            b.Property(x => x.Channel).IsRequired();
            b.Property(x => x.Method).IsRequired();
            b.Property(x => x.Amount).HasPrecision(18, 2);
            b.Property(x => x.Currency).IsRequired().HasMaxLength(10).HasDefaultValue("VND");
            b.Property(x => x.Status).IsRequired();
            b.Property(x => x.GatewayTransactionNo).HasMaxLength(128);
            b.Property(x => x.GatewayResponseCode).HasMaxLength(32);
            b.Property(x => x.GatewayBankCode).HasMaxLength(64);
            b.Property(x => x.ReferenceCode).HasMaxLength(128);
            b.Property(x => x.Notes).HasMaxLength(1000);
            b.Property(x => x.ProcessedByUserName).HasMaxLength(256);

            b.HasOne<Booking>()
                .WithMany()
                .HasForeignKey(x => x.BookingId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);

            b.HasIndex(x => x.TransactionCode)
                .IsUnique()
                .HasDatabaseName("IX_AppPaymentTransactions_TransactionCode")
                .HasFilter("[IsDeleted] = 0");
            b.HasIndex(x => new { x.BookingId, x.Status })
                .HasDatabaseName("IX_AppPaymentTransactions_BookingId_Status");
            b.HasIndex(x => new { x.HotelId, x.CreationTime })
                .HasDatabaseName("IX_AppPaymentTransactions_HotelId_CreationTime");
        });

        builder.Entity<RoomAssignment>(b =>
        {
            b.ToTable(BookingHotelConsts.DbTablePrefix + "RoomAssignments", BookingHotelConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.ConcurrencyStamp).IsConcurrencyToken().HasMaxLength(40);
            b.Property(x => x.BookingId).IsRequired();
            b.Property(x => x.RoomId).IsRequired();
            b.Property(x => x.RoomTypeId).IsRequired();
            b.Property(x => x.PlannedCheckInDateTime).IsRequired();
            b.Property(x => x.PlannedCheckOutDateTime).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.RoomId, x.FromDate, x.ToDate, x.IsActive });
            b.HasIndex(x => new { x.TenantId, x.RoomId, x.IsActive, x.PlannedCheckInDateTime, x.PlannedCheckOutDateTime })
                .HasDatabaseName("IX_AppRoomAssignments_Tenant_Room_Active_PlannedWindow");
            b.HasIndex(x => x.BookingId);
        });

        builder.Entity<InternalGuestNote>(b =>
        {
            b.ToTable(BookingHotelConsts.DbTablePrefix + "InternalGuestNotes", BookingHotelConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.HotelId).IsRequired();
            b.Property(x => x.GuestId).IsRequired();
            b.Property(x => x.NoteText).IsRequired().HasMaxLength(2000);
            b.Property(x => x.Category).IsRequired().HasMaxLength(64);
            b.HasIndex(x => new { x.TenantId, x.HotelId, x.GuestId });
        });

        builder.Entity<Complaint>(b =>
        {
            b.ToTable(BookingHotelConsts.DbTablePrefix + "Complaints", BookingHotelConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.HotelId).IsRequired();
            b.Property(x => x.Title).IsRequired().HasMaxLength(256);
            b.Property(x => x.Description).IsRequired().HasMaxLength(4000);
            b.Property(x => x.Priority).IsRequired().HasMaxLength(32);
            b.Property(x => x.ResolutionNotes).HasMaxLength(4000);
            b.HasIndex(x => new { x.TenantId, x.HotelId, x.Status });
            b.HasIndex(x => new { x.TenantId, x.HotelId, x.SlaDeadline });
        });

        builder.Entity<Review>(b =>
        {
            b.ToTable(BookingHotelConsts.DbTablePrefix + "Reviews", BookingHotelConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.HotelId).IsRequired();
            b.Property(x => x.GuestId).IsRequired();
            b.Property(x => x.BookingId).IsRequired();
            b.Property(x => x.Comment).IsRequired().HasMaxLength(4000);
            b.Property(x => x.PhotoUrlsJson).HasMaxLength(2000);
            b.Property(x => x.OfficialReply).HasMaxLength(4000);
            b.Property(x => x.IsAnonymous).IsRequired().HasDefaultValue(false);
            b.Property(x => x.IsHidden).IsRequired().HasDefaultValue(false);
            b.Property(x => x.HiddenReason).HasMaxLength(500);
            b.Property(x => x.EditCount).IsRequired().HasDefaultValue(0);
            b.Property(x => x.ReportCount).IsRequired().HasDefaultValue(0);
            b.Property(x => x.LastReportReason).HasMaxLength(500);
            b.HasIndex(x => new { x.TenantId, x.HotelId, x.OverallScore });
            b.HasIndex(x => new { x.HotelId, x.IsHidden, x.CreationTime })
                .HasDatabaseName("IX_AppReviews_Hotel_Visible_Created");
            b.HasIndex(x => x.BookingId).IsUnique().HasFilter("[IsDeleted] = 0");
        });

        builder.Entity<ReviewReport>(b =>
        {
            b.ToTable(BookingHotelConsts.DbTablePrefix + "ReviewReports", BookingHotelConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.ReviewId).IsRequired();
            b.Property(x => x.HotelId).IsRequired();
            b.Property(x => x.ReporterUserId).IsRequired();
            b.Property(x => x.Reason).IsRequired().HasMaxLength(500);
            b.HasIndex(x => new { x.ReviewId, x.ReporterUserId })
                .IsUnique()
                .HasDatabaseName("UX_AppReviewReports_Review_Reporter");
            b.HasIndex(x => new { x.HotelId, x.CreationTime })
                .HasDatabaseName("IX_AppReviewReports_Hotel_Created");
        });

        builder.Entity<CustomerFavoriteHotel>(b =>
        {
            b.ToTable(BookingHotelConsts.DbTablePrefix + "CustomerFavoriteHotels", BookingHotelConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.UserId).IsRequired();
            b.Property(x => x.HotelId).IsRequired();
            b.HasIndex(x => new { x.UserId, x.HotelId })
                .IsUnique()
                .HasDatabaseName("UX_AppCustomerFavoriteHotels_UserId_HotelId");
            b.HasIndex(x => x.UserId)
                .HasDatabaseName("IX_AppCustomerFavoriteHotels_UserId");
        });

        builder.Entity<CustomerNotification>(b =>
        {
            b.ToTable(BookingHotelConsts.DbTablePrefix + "CustomerNotifications", BookingHotelConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.CustomerUserId).IsRequired();
            b.Property(x => x.BookingCode).HasMaxLength(CustomerNotification.MaxBookingCodeLength);
            b.Property(x => x.TitleKey).IsRequired().HasMaxLength(CustomerNotification.MaxLocalizationKeyLength);
            b.Property(x => x.MessageKey).IsRequired().HasMaxLength(CustomerNotification.MaxLocalizationKeyLength);
            b.Property(x => x.ParametersJson).IsRequired().HasMaxLength(CustomerNotification.MaxParametersJsonLength).HasDefaultValue("{}");
            b.Property(x => x.DeduplicationKey).HasMaxLength(CustomerNotification.MaxDeduplicationKeyLength);
            b.Property(x => x.IsRead).IsRequired().HasDefaultValue(false);

            b.HasIndex(x => new { x.CustomerUserId, x.IsRead, x.CreationTime })
                .HasDatabaseName("IX_AppCustomerNotifications_User_Read_Created");
            b.HasIndex(x => new { x.CustomerUserId, x.Category, x.CreationTime })
                .HasDatabaseName("IX_AppCustomerNotifications_User_Cat_Created");
            b.HasIndex(x => new { x.CustomerUserId, x.DeduplicationKey })
                .IsUnique()
                .HasFilter("[DeduplicationKey] IS NOT NULL")
                .HasDatabaseName("UX_AppCustomerNotifications_User_DedupKey");
        });

        builder.Entity<CustomerEmailLog>(b =>
        {
            b.ToTable(BookingHotelConsts.DbTablePrefix + "CustomerEmailLogs", BookingHotelConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.RecipientEmail).IsRequired().HasMaxLength(CustomerEmailLog.MaxRecipientEmailLength);
            b.Property(x => x.BookingCode).HasMaxLength(CustomerEmailLog.MaxBookingCodeLength);
            b.Property(x => x.Language).IsRequired().HasMaxLength(CustomerEmailLog.MaxLanguageLength).HasDefaultValue("vi");
            b.Property(x => x.Subject).IsRequired().HasMaxLength(CustomerEmailLog.MaxSubjectLength);
            b.Property(x => x.HtmlBody).IsRequired();
            b.Property(x => x.DeduplicationKey).HasMaxLength(CustomerEmailLog.MaxDeduplicationKeyLength);
            b.Property(x => x.Status).IsRequired();
            b.Property(x => x.RetryCount).IsRequired().HasDefaultValue(0);
            b.Property(x => x.LastError).HasMaxLength(CustomerEmailLog.MaxLastErrorLength);

            b.HasIndex(x => new { x.Status, x.NextAttemptAt })
                .HasDatabaseName("IX_AppCustomerEmailLogs_Status_NextAttempt");
            b.HasIndex(x => new { x.BookingId, x.CreationTime })
                .HasDatabaseName("IX_AppCustomerEmailLogs_Booking_Created");
            b.HasIndex(x => x.DeduplicationKey)
                .IsUnique()
                .HasFilter("[DeduplicationKey] IS NOT NULL")
                .HasDatabaseName("UX_AppCustomerEmailLogs_DedupKey");
        });

        builder.Entity<HotelExtraService>(b =>
        {
            b.ToTable(BookingHotelConsts.DbTablePrefix + "HotelExtraServices", BookingHotelConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.HotelId).IsRequired();
            b.Property(x => x.NameVi).IsRequired().HasMaxLength(HotelExtraService.MaxNameLength);
            b.Property(x => x.NameEn).IsRequired().HasMaxLength(HotelExtraService.MaxNameLength);
            b.Property(x => x.UnitVi).IsRequired().HasMaxLength(HotelExtraService.MaxUnitLength);
            b.Property(x => x.UnitEn).IsRequired().HasMaxLength(HotelExtraService.MaxUnitLength);
            b.Property(x => x.UnitPrice).HasColumnType("decimal(18,2)").IsRequired();
            b.Property(x => x.Description).HasMaxLength(HotelExtraService.MaxDescriptionLength);
            b.Property(x => x.IsActive).IsRequired().HasDefaultValue(true);
            b.HasIndex(x => new { x.TenantId, x.HotelId, x.IsActive, x.Category })
                .HasDatabaseName("IX_AppHotelExtraServices_Tenant_Hotel_Active");
        });

        builder.Entity<Folio>(b =>
        {
            b.ToTable(BookingHotelConsts.DbTablePrefix + "Folios", BookingHotelConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.HotelId).IsRequired();
            b.Property(x => x.BookingId).IsRequired();
            b.Property(x => x.FolioNumber).IsRequired().HasMaxLength(Folio.MaxFolioNumberLength);
            b.Property(x => x.RoomChargesTotal).HasColumnType("decimal(18,2)");
            b.Property(x => x.ServiceChargesTotal).HasColumnType("decimal(18,2)");
            b.Property(x => x.FeeChargesTotal).HasColumnType("decimal(18,2)");
            b.Property(x => x.AdjustmentTotal).HasColumnType("decimal(18,2)");
            b.Property(x => x.GrandTotal).HasColumnType("decimal(18,2)");
            b.HasIndex(x => x.BookingId)
                .IsUnique()
                .HasFilter("[IsDeleted] = 0")
                .HasDatabaseName("UX_AppFolios_BookingId");
            b.HasIndex(x => new { x.TenantId, x.HotelId, x.Status, x.CreationTime })
                .HasDatabaseName("IX_AppFolios_Tenant_Hotel_Status");
            b.HasIndex(x => x.FolioNumber)
                .HasDatabaseName("IX_AppFolios_FolioNumber");
        });

        builder.Entity<FolioLineItem>(b =>
        {
            b.ToTable(BookingHotelConsts.DbTablePrefix + "FolioLineItems", BookingHotelConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.HotelId).IsRequired();
            b.Property(x => x.FolioId).IsRequired();
            b.Property(x => x.DescriptionVi).IsRequired().HasMaxLength(FolioLineItem.MaxDescriptionLength);
            b.Property(x => x.DescriptionEn).IsRequired().HasMaxLength(FolioLineItem.MaxDescriptionLength);
            b.Property(x => x.UnitPrice).HasColumnType("decimal(18,2)");
            b.Property(x => x.Amount).HasColumnType("decimal(18,2)");
            b.Property(x => x.InternalNotes).HasMaxLength(FolioLineItem.MaxNotesLength);
            b.Property(x => x.VoidReason).HasMaxLength(FolioLineItem.MaxNotesLength);
            b.Property(x => x.IsVoided).IsRequired().HasDefaultValue(false);
            b.HasIndex(x => new { x.FolioId, x.IsVoided, x.CreationTime })
                .HasDatabaseName("IX_AppFolioLineItems_Folio_Created");
            b.HasIndex(x => new { x.TenantId, x.HotelId, x.ItemType, x.IsVoided, x.ServiceDate })
                .HasDatabaseName("IX_AppFolioLineItems_Hotel_ServiceDate");
        });

        builder.Entity<UserRefreshToken>(b =>
        {
            b.ToTable(BookingHotelConsts.DbTablePrefix + "UserRefreshTokens", BookingHotelConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.UserId).IsRequired();
            b.Property(x => x.TokenFamilyId).IsRequired();
            b.Property(x => x.TokenHash).IsRequired().HasMaxLength(UserRefreshToken.MaxTokenHashLength);
            b.Property(x => x.IsRememberMe).IsRequired().HasDefaultValue(false);
            b.Property(x => x.CreatedAt).IsRequired();
            b.Property(x => x.ExpiresAt).IsRequired();
            b.Property(x => x.RevokedReason).HasMaxLength(UserRefreshToken.MaxRevokedReasonLength);
            b.Property(x => x.ReplacedByTokenHash).HasMaxLength(UserRefreshToken.MaxTokenHashLength);
            b.Property(x => x.CreatedByIp).HasMaxLength(UserRefreshToken.MaxIpAddressLength);
            b.Property(x => x.UserAgent).HasMaxLength(UserRefreshToken.MaxUserAgentLength);

            b.HasIndex(x => x.TokenHash)
                .IsUnique()
                .HasDatabaseName("IX_AppUserRefreshTokens_TokenHash");
            b.HasIndex(x => x.TokenFamilyId)
                .HasDatabaseName("IX_AppUserRefreshTokens_TokenFamilyId");
            b.HasIndex(x => new { x.UserId, x.RevokedAt, x.ExpiresAt })
                .HasDatabaseName("IX_AppUserRefreshTokens_UserId_RevokedAt_ExpiresAt");
        });

        builder.Entity<StaffNotification>(b =>
        {
            b.ToTable(BookingHotelConsts.DbTablePrefix + "StaffNotifications", BookingHotelConsts.DbSchema);
            b.ConfigureByConvention();

            b.Property(x => x.TargetRole).IsRequired();
            b.Property(x => x.Category).IsRequired();
            b.Property(x => x.EventType).IsRequired();
            b.Property(x => x.Severity).IsRequired();
            b.Property(x => x.TitleKey).IsRequired().HasMaxLength(StaffNotification.MaxLocalizationKeyLength);
            b.Property(x => x.MessageKey).IsRequired().HasMaxLength(StaffNotification.MaxLocalizationKeyLength);
            b.Property(x => x.ParametersJson).IsRequired().HasMaxLength(StaffNotification.MaxParametersJsonLength);
            b.Property(x => x.ActionUrl).HasMaxLength(StaffNotification.MaxActionUrlLength);
            b.Property(x => x.DeduplicationKey).HasMaxLength(StaffNotification.MaxDeduplicationKeyLength);

            b.HasIndex(x => new { x.TargetRole, x.TenantId, x.HotelId, x.CreationTime })
                .HasDatabaseName("IX_AppStaffNotifications_Scope_CreationTime");
            b.HasIndex(x => x.DeduplicationKey)
                .IsUnique()
                .HasFilter("[DeduplicationKey] IS NOT NULL")
                .HasDatabaseName("UX_AppStaffNotifications_DeduplicationKey");
        });

        builder.Entity<StaffNotificationReadState>(b =>
        {
            b.ToTable(BookingHotelConsts.DbTablePrefix + "StaffNotificationReadStates", BookingHotelConsts.DbSchema);
            b.ConfigureByConvention();

            b.Property(x => x.NotificationId).IsRequired();
            b.Property(x => x.UserId).IsRequired();
            b.Property(x => x.ReadAt).IsRequired();

            b.HasIndex(x => new { x.NotificationId, x.UserId })
                .IsUnique()
                .HasDatabaseName("UX_AppStaffNotificationReadStates_Notification_User");
            b.HasIndex(x => new { x.UserId, x.NotificationId })
                .HasDatabaseName("IX_AppStaffNotificationReadStates_User_Notification");
        });

        builder.Entity<Promotion>(b =>
        {
            b.ToTable(BookingHotelConsts.DbTablePrefix + "Promotions", BookingHotelConsts.DbSchema);
            b.ConfigureByConvention();

            b.Property(x => x.HotelId).IsRequired();
            b.Property(x => x.Code).IsRequired().HasMaxLength(PromotionConsts.MaxCodeLength);
            b.Property(x => x.Name).IsRequired().HasMaxLength(PromotionConsts.MaxNameLength);
            b.Property(x => x.Description).HasMaxLength(PromotionConsts.MaxDescriptionLength);
            b.Property(x => x.DiscountType).IsRequired();
            b.Property(x => x.DiscountValue).HasPrecision(18, 2).IsRequired();
            b.Property(x => x.MaxDiscountAmount).HasPrecision(18, 2);
            b.Property(x => x.StartDate).IsRequired();
            b.Property(x => x.EndDate).IsRequired();
            b.Property(x => x.MinOrderAmount).HasPrecision(18, 2);
            b.Property(x => x.UsedCount).IsRequired().HasDefaultValue(0);
            b.Property(x => x.ScopeType).IsRequired().HasDefaultValue(PromotionScopeType.AllRooms);
            b.Property(x => x.TargetIdsJson).HasMaxLength(PromotionConsts.MaxTargetIdsJsonLength);
            b.Property(x => x.IsActive).IsRequired().HasDefaultValue(true);

            b.HasOne<Hotel>()
                .WithMany()
                .HasForeignKey(x => x.HotelId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Restrict);

            b.HasIndex(x => new { x.HotelId, x.Code })
                .IsUnique()
                .HasFilter("[IsDeleted] = 0")
                .HasDatabaseName("UX_AppPromotions_Hotel_Code");

            b.HasIndex(x => new { x.TenantId, x.HotelId, x.IsActive, x.StartDate, x.EndDate })
                .HasDatabaseName("IX_AppPromotions_Tenant_Hotel_Active_Dates");
        });

        // RM-040: Platform Promotions (Host-only, AllPlatform — tách bạch AppPromotions)
        builder.Entity<PlatformPromotion>(b =>
        {
            b.ToTable(BookingHotelConsts.DbTablePrefix + "PlatformPromotions", BookingHotelConsts.DbSchema);
            b.ConfigureByConvention();

            b.Property(x => x.Code).IsRequired().HasMaxLength(PromotionConsts.MaxCodeLength);
            b.Property(x => x.Name).IsRequired().HasMaxLength(PromotionConsts.MaxNameLength);
            b.Property(x => x.Description).HasMaxLength(PromotionConsts.MaxDescriptionLength);
            b.Property(x => x.DiscountType).IsRequired();
            b.Property(x => x.DiscountValue).HasPrecision(18, 2).IsRequired();
            b.Property(x => x.MaxDiscountAmount).HasPrecision(18, 2);
            b.Property(x => x.StartDate).IsRequired();
            b.Property(x => x.EndDate).IsRequired();
            b.Property(x => x.MinOrderAmount).HasPrecision(18, 2);
            b.Property(x => x.UsedCount).IsRequired().HasDefaultValue(0);
            b.Property(x => x.IsActive).IsRequired().HasDefaultValue(true);

            b.HasIndex(x => x.Code)
                .IsUnique()
                .HasFilter("[IsDeleted] = 0")
                .HasDatabaseName("UX_AppPlatformPromotions_Code");

            b.HasIndex(x => new { x.IsActive, x.StartDate, x.EndDate })
                .HasDatabaseName("IX_AppPlatformPromotions_Active_Dates");
        });

        // RM-041: Customer Claimed Platform Promotions (Host-level Voucher Wallet)
        builder.Entity<CustomerClaimedPromotion>(b =>
        {
            b.ToTable(BookingHotelConsts.DbTablePrefix + "CustomerClaimedPromotions", BookingHotelConsts.DbSchema);
            b.ConfigureByConvention();

            b.Property(x => x.UserId).IsRequired();
            b.Property(x => x.PlatformPromotionId).IsRequired();

            b.HasOne<PlatformPromotion>()
                .WithMany()
                .HasForeignKey(x => x.PlatformPromotionId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Restrict);

            b.HasIndex(x => new { x.UserId, x.PlatformPromotionId })
                .IsUnique()
                .HasDatabaseName("UX_AppCustomerClaimedPromotions_User_Promo");

            b.HasIndex(x => new { x.UserId, x.CreationTime })
                .HasDatabaseName("IX_AppCustomerClaimedPromotions_User");
        });

        // RM-042: Room Inventory Holds (Soft Hold 10 phút chống đặt trùng đồng thời)
        builder.Entity<RoomInventoryHold>(b =>
        {
            b.ToTable(BookingHotelConsts.DbTablePrefix + "RoomInventoryHolds", BookingHotelConsts.DbSchema);
            b.ConfigureByConvention();

            b.Property(x => x.HotelId).IsRequired();
            b.Property(x => x.RoomTypeId).IsRequired();
            b.Property(x => x.UserId).IsRequired();
            b.Property(x => x.CheckInDate).IsRequired();
            b.Property(x => x.CheckOutDate).IsRequired();
            b.Property(x => x.RoomsCount).IsRequired().HasDefaultValue(1);
            b.Property(x => x.Status).IsRequired();
            b.Property(x => x.ExpiresAtUtc).IsRequired();
            b.Property(x => x.ReleaseReason).HasMaxLength(RoomInventoryHoldConsts.MaxReleaseReasonLength);

            b.HasIndex(x => new { x.HotelId, x.RoomTypeId, x.Status, x.ExpiresAtUtc })
                .HasDatabaseName("IX_AppRoomInventoryHolds_Inventory");

            b.HasIndex(x => new { x.UserId, x.Status, x.ExpiresAtUtc })
                .HasDatabaseName("IX_AppRoomInventoryHolds_User_Status");

            b.HasIndex(x => new { x.Status, x.ExpiresAtUtc })
                .HasDatabaseName("IX_AppRoomInventoryHolds_Status_ExpiresAtUtc");
        });
    }
}

using System;
using System.Threading.Tasks;
using BookingHotel.Bookings;
using BookingHotel.Hotels;
using BookingHotel.Organization;
using BookingHotel.Organization.Dtos;
using BookingHotel.TenantDashboard;
using BookingHotel.TenantDashboard.Dtos;
using BookingHotel.TenantRates;
using BookingHotel.TenantReports;
using BookingHotel.TenantReports.Dtos;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Modularity;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Timing;
using Xunit;

namespace BookingHotel.Tenant;

public abstract class TenantServicesTests<TStartupModule> : BookingHotelApplicationTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    protected ITenantRatePlanAppService RatePlanAppService { get; }
    protected ITenantOrganizationAppService OrganizationAppService { get; }
    protected ITenantDashboardAppService DashboardAppService { get; }
    protected ITenantReportAppService ReportAppService { get; }
    protected IRepository<Hotel, Guid> HotelRepository { get; }
    protected IRepository<Booking, Guid> BookingRepository { get; }
    protected ICurrentTenant CurrentTenant { get; }
    protected IClock Clock { get; }

    protected TenantServicesTests()
    {
        RatePlanAppService = GetRequiredService<ITenantRatePlanAppService>();
        OrganizationAppService = GetRequiredService<ITenantOrganizationAppService>();
        DashboardAppService = GetRequiredService<ITenantDashboardAppService>();
        ReportAppService = GetRequiredService<ITenantReportAppService>();
        HotelRepository = GetRequiredService<IRepository<Hotel, Guid>>();
        BookingRepository = GetRequiredService<IRepository<Booking, Guid>>();
        CurrentTenant = GetRequiredService<ICurrentTenant>();
        Clock = GetRequiredService<IClock>();
    }

    [Fact]
    public async Task Should_Crud_Tenant_RatePlan_And_Reject_Duplicate_Code()
    {
        var code = "EARLY_" + Guid.NewGuid().ToString("N")[..5].ToUpperInvariant();
        var created = await RatePlanAppService.CreateAsync(new CreateUpdateRatePlanDto
        {
            Name = "Early Bird Saver",
            Code = code,
            Description = "15% off non-refundable",
            IsRefundable = false,
            IncludesBreakfast = true,
            CancellationCutoffHours = 0,
            DefaultPriceAdjustmentPercent = -15m
        });

        created.Id.ShouldNotBe(Guid.Empty);
        created.Code.ShouldBe(code);
        created.IncludesBreakfast.ShouldBeTrue();

        // Duplicate code must fail
        await Should.ThrowAsync<BusinessException>(async () =>
        {
            await RatePlanAppService.CreateAsync(new CreateUpdateRatePlanDto
            {
                Name = "Duplicate Plan",
                Code = code,
                IsRefundable = true,
                CancellationCutoffHours = 24
            });
        });

        var updated = await RatePlanAppService.UpdateAsync(created.Id, new CreateUpdateRatePlanDto
        {
            Name = "Early Bird Updated",
            Code = code,
            Description = "Updated",
            IsRefundable = false,
            IncludesBreakfast = false,
            CancellationCutoffHours = 0,
            DefaultPriceAdjustmentPercent = -10m
        });
        updated.Name.ShouldBe("Early Bird Updated");
        updated.DefaultPriceAdjustmentPercent.ShouldBe(-10m);

        await RatePlanAppService.DeleteAsync(created.Id);
        var list = await RatePlanAppService.GetListAsync();
        list.ShouldNotContain(x => x.Id == created.Id);
    }

    [Fact]
    public async Task Should_Update_And_Retrieve_Tenant_Organization_Profile()
    {
        var updated = await OrganizationAppService.UpdateProfileAsync(new UpdateTenantOrganizationDto
        {
            OrganizationName = "Booking Hotel Luxury Group",
            HeadquarterAddress = "01 Dong Khoi, Q1",
            Hotline = "19001008",
            ContactEmail = "hq@bookinghotel.vn",
            WebsiteUrl = "https://bookinghotel.vn",
            DefaultCheckInTime = new TimeSpan(14, 30, 0),
            DefaultCheckOutTime = new TimeSpan(11, 30, 0)
        });

        updated.OrganizationName.ShouldBe("Booking Hotel Luxury Group");
        updated.DefaultCheckInTime.ShouldBe(new TimeSpan(14, 30, 0));

        var fetched = await OrganizationAppService.GetProfileAsync();
        fetched.OrganizationName.ShouldBe("Booking Hotel Luxury Group");
        fetched.Hotline.ShouldBe("19001008");
    }

    [Fact]
    public async Task Should_Aggregate_Tenant_Dashboard_And_Reports_From_Real_Data()
    {
        var tenantId = Guid.NewGuid();
        using (CurrentTenant.Change(tenantId))
        {
            var hotelId = Guid.NewGuid();
            await HotelRepository.InsertAsync(new Hotel(
                hotelId,
                "Tenant Chain Branch",
                "TCB-" + hotelId.ToString("N")[..4].ToUpperInvariant(),
                "88 Nguyen Hue",
                "Ho Chi Minh",
                "02838776655",
                "branch@bookinghotel.vn",
                5,
                30,
                "Branch GM",
                tenantId: tenantId), autoSave: true);

            var today = Clock.Now.Date;
            await BookingRepository.InsertAsync(new Booking(
                Guid.NewGuid(),
                hotelId,
                "BH-TEN-" + Guid.NewGuid().ToString("N")[..6].ToUpperInvariant(),
                "Chain Guest",
                "0908777666",
                "chain@example.com",
                today,
                today.AddDays(2),
                2_500_000m,
                2_500_000m,
                BookingStatus.Confirmed,
                PaymentStatus.Paid,
                RoomAssignmentStatus.Unassigned,
                tenantId: tenantId), autoSave: true);

            var overview = await DashboardAppService.GetOverviewAsync(new GetTenantDashboardInput
            {
                StartDate = today.AddDays(-7),
                EndDate = today.AddDays(7)
            });
            overview.ShouldNotBeNull();

            var revenue = await ReportAppService.GetRevenueReportAsync(new GetTenantReportInput
            {
                StartDate = today.AddDays(-7),
                EndDate = today.AddDays(7)
            });
            revenue.ShouldNotBeNull();

            var perf = await ReportAppService.GetHotelPerformanceReportAsync(new GetTenantReportInput
            {
                StartDate = today.AddDays(-7),
                EndDate = today.AddDays(7)
            });
            perf.ShouldNotBeNull();
        }
    }
}

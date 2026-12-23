using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using BookingHotel.Approvals;
using BookingHotel.Bookings;
using BookingHotel.Frontdesk.Profile;
using BookingHotel.Hotels;
using BookingHotel.Identity;
using BookingHotel.Profile;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using Volo.Abp.Security.Claims;
using Xunit;

namespace BookingHotel.EntityFrameworkCore.Frontdesk;

[Collection(BookingHotelTestConsts.CollectionDefinitionName)]
public class FrontdeskProfileAppServiceTests : BookingHotelEntityFrameworkCoreTestBase
{
    private readonly IFrontdeskProfileAppService _profileAppService;
    private readonly IdentityUserManager _userManager;
    private readonly ICurrentPrincipalAccessor _principalAccessor;
    private readonly IRepository<Hotel, Guid> _hotelRepository;
    private readonly IRepository<UserHotelAssignment, Guid> _assignmentRepository;
    private readonly IRepository<Booking, Guid> _bookingRepository;
    private readonly IRepository<StayOperationAuditLog, Guid> _stayAuditLogRepository;
    private readonly IRepository<OperationalApprovalTicket, Guid> _approvalTicketRepository;
    private readonly RefreshTokenDomainService _refreshTokenDomainService;
    private readonly IUserRefreshTokenRepository _refreshTokenRepository;

    public FrontdeskProfileAppServiceTests()
    {
        _profileAppService = GetRequiredService<IFrontdeskProfileAppService>();
        _userManager = GetRequiredService<IdentityUserManager>();
        _principalAccessor = GetRequiredService<ICurrentPrincipalAccessor>();
        _hotelRepository = GetRequiredService<IRepository<Hotel, Guid>>();
        _assignmentRepository = GetRequiredService<IRepository<UserHotelAssignment, Guid>>();
        _bookingRepository = GetRequiredService<IRepository<Booking, Guid>>();
        _stayAuditLogRepository = GetRequiredService<IRepository<StayOperationAuditLog, Guid>>();
        _approvalTicketRepository = GetRequiredService<IRepository<OperationalApprovalTicket, Guid>>();
        _refreshTokenDomainService = GetRequiredService<RefreshTokenDomainService>();
        _refreshTokenRepository = GetRequiredService<IUserRefreshTokenRepository>();
    }

    private IDisposable ActAsReceptionist(IdentityUser user)
    {
        var claims = new List<Claim>
        {
            new Claim(AbpClaimTypes.UserId, user.Id.ToString()),
            new Claim(AbpClaimTypes.UserName, user.UserName ?? string.Empty),
            new Claim(AbpClaimTypes.Email, user.Email ?? string.Empty),
            new Claim(AbpClaimTypes.Role, "Receptionist")
        };
        return _principalAccessor.Change(new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth")));
    }

    [Fact]
    public async Task Should_Get_Frontdesk_Profile_With_Single_Primary_Hotel_And_Real_Stats()
    {
        var user = new IdentityUser(Guid.NewGuid(), "fd.profile@hotel.com", "fd.profile@hotel.com")
        {
            Name = "Mai",
            Surname = "Nguyen"
        };
        await _userManager.CreateAsync(user, "Frontdesk@123");

        var hotelInactive = new Hotel(Guid.NewGuid(), "Desk Inactive", "D00", "0 Le Loi", "Hue", "0900000000", "d0@hotel.com", 3, 10, "Admin");
        var hotelSecondary = new Hotel(Guid.NewGuid(), "Desk Secondary", "D01", "1 Le Loi", "Da Nang", "0901112222", "d1@hotel.com", 4, 20, "Admin");
        var hotelPrimary = new Hotel(Guid.NewGuid(), "Desk Primary", "D02", "2 Le Loi", "Da Nang", "0903334444", "d2@hotel.com", 4, 30, "Admin");
        await _hotelRepository.InsertAsync(hotelInactive, autoSave: true);
        await _hotelRepository.InsertAsync(hotelSecondary, autoSave: true);
        await _hotelRepository.InsertAsync(hotelPrimary, autoSave: true);

        await _assignmentRepository.InsertAsync(new UserHotelAssignment(Guid.NewGuid(), user.Id, hotelInactive.Id, isPrimary: true, isActive: false), autoSave: true);
        await _assignmentRepository.InsertAsync(new UserHotelAssignment(Guid.NewGuid(), user.Id, hotelSecondary.Id, isPrimary: false, isActive: true), autoSave: true);
        await _assignmentRepository.InsertAsync(new UserHotelAssignment(Guid.NewGuid(), user.Id, hotelPrimary.Id, isPrimary: true, isActive: true), autoSave: true);

        var booking = new Booking(
            Guid.NewGuid(),
            hotelPrimary.Id,
            "BK-001",
            "Guest One",
            "0908887777",
            "guest@example.com",
            DateTime.UtcNow.Date,
            DateTime.UtcNow.Date.AddDays(2),
            1000000m);
        await _bookingRepository.InsertAsync(booking, autoSave: true);

        await _stayAuditLogRepository.InsertAsync(new StayOperationAuditLog(
            Guid.NewGuid(), null, hotelPrimary.Id, booking.Id, "BK-001",
            StayOperationAuditActionType.ConfirmExtendStay, user.Id, "fd.profile@hotel.com", DateTime.UtcNow), autoSave: true);

        await _approvalTicketRepository.InsertAsync(new OperationalApprovalTicket(
            Guid.NewGuid(), hotelPrimary.Id, ApprovalTicketType.EarlyCheckIn, user.Id, "Nguyen Mai", "Early arrival"), autoSave: true);
        await _approvalTicketRepository.InsertAsync(new OperationalApprovalTicket(
            Guid.NewGuid(), hotelPrimary.Id, ApprovalTicketType.LateCheckOut, user.Id, "Nguyen Mai", "Late flight"), autoSave: true);
        await _approvalTicketRepository.InsertAsync(new OperationalApprovalTicket(
            Guid.NewGuid(), hotelPrimary.Id, ApprovalTicketType.DiscountOverride, Guid.NewGuid(), "Other Staff", "Other"), autoSave: true);

        using (ActAsReceptionist(user))
        {
            var profile = await _profileAppService.GetAsync();
            profile.FullName.ShouldBe("Nguyen Mai");
            profile.AssignedHotel.ShouldNotBeNull();
            profile.AssignedHotel.Code.ShouldBe("D02");
            profile.AssignedHotel.IsPrimary.ShouldBeTrue();
            profile.Stats.HandledStayOperationsCount.ShouldBe(1);
            profile.Stats.SubmittedApprovalsCount.ShouldBe(2);
            profile.Stats.RecordedPaymentsCount.ShouldBe(0);
        }
    }

    [Fact]
    public async Task Should_Update_Directly_Without_30Day_Lock_And_Enforce_Min_Age()
    {
        var user = new IdentityUser(Guid.NewGuid(), "fd.edit@hotel.com", "fd.edit@hotel.com")
        {
            Name = "Hoa"
        };
        await _userManager.CreateAsync(user, "Frontdesk@123");

        using (ActAsReceptionist(user))
        {
            var first = await _profileAppService.UpdateAsync(new UpdateFrontdeskProfileDto
            {
                FirstName = "Hoa",
                LastName = "Tran",
                PhoneNumber = "0909123456",
                DateOfBirth = "1998-06-15T00:00:00.000Z",
                Gender = CustomerGenderValues.Female,
                Address = "Da Nang"
            });
            first.PhoneNumber.ShouldBe("0909123456");
            first.DateOfBirth.ShouldBe("1998-06-15");
            first.Email.ShouldBe("fd.edit@hotel.com");

            // Q2: Không khóa 30 ngày — cho phép cập nhật lần 2 ngay lập tức
            var second = await _profileAppService.UpdateAsync(new UpdateFrontdeskProfileDto
            {
                FirstName = "Hoa Mai",
                PhoneNumber = "0912345678"
            });
            second.FirstName.ShouldBe("Hoa Mai");
            second.PhoneNumber.ShouldBe("0912345678");

            // Chặn tuổi < 18
            await Should.ThrowAsync<UserFriendlyException>(() =>
                _profileAppService.UpdateAsync(new UpdateFrontdeskProfileDto
                {
                    FirstName = "Hoa Mai",
                    DateOfBirth = DateTime.UtcNow.AddYears(-10).ToString("yyyy-MM-dd")
                }));
        }
    }

    [Fact]
    public async Task Should_Change_Password_And_Revoke_Other_Sessions()
    {
        var user = new IdentityUser(Guid.NewGuid(), "fd.pw@hotel.com", "fd.pw@hotel.com");
        await _userManager.CreateAsync(user, "OldFd@123");

        await _refreshTokenDomainService.IssueAsync(user.Id, null, true, "127.0.0.1", "Mozilla/5.0 Chrome/120 Windows");

        using (ActAsReceptionist(user))
        {
            var res = await _profileAppService.ChangePasswordAsync(new CustomerChangePasswordDto
            {
                CurrentPassword = "OldFd@123",
                NewPassword = "NewFd@456",
                ConfirmPassword = "NewFd@456"
            });
            res.RevokedOtherSessionsCount.ShouldBe(1);

            var remaining = await _refreshTokenRepository.GetActiveByUserIdAsync(user.Id, DateTime.UtcNow);
            remaining.Count.ShouldBe(0);
        }
    }
}

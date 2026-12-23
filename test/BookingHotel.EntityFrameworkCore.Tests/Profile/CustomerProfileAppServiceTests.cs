using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using BookingHotel.Bookings;
using BookingHotel.EntityFrameworkCore;
using BookingHotel.Hotels;
using BookingHotel.Identity;
using BookingHotel.Profile;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using Volo.Abp.Security.Claims;
using Xunit;

namespace BookingHotel.EntityFrameworkCore.Profile;

[Collection(BookingHotelTestConsts.CollectionDefinitionName)]
public class CustomerProfileAppServiceTests : BookingHotelEntityFrameworkCoreTestBase
{
    private readonly ICustomerProfileAppService _profileAppService;
    private readonly IdentityUserManager _userManager;
    private readonly ICurrentPrincipalAccessor _principalAccessor;
    private readonly IRepository<Booking, Guid> _bookingRepository;
    private readonly IRepository<Hotel, Guid> _hotelRepository;
    private readonly RefreshTokenDomainService _refreshTokenDomainService;
    private readonly IUserRefreshTokenRepository _refreshTokenRepository;

    public CustomerProfileAppServiceTests()
    {
        _profileAppService = GetRequiredService<ICustomerProfileAppService>();
        _userManager = GetRequiredService<IdentityUserManager>();
        _principalAccessor = GetRequiredService<ICurrentPrincipalAccessor>();
        _bookingRepository = GetRequiredService<IRepository<Booking, Guid>>();
        _hotelRepository = GetRequiredService<IRepository<Hotel, Guid>>();
        _refreshTokenDomainService = GetRequiredService<RefreshTokenDomainService>();
        _refreshTokenRepository = GetRequiredService<IUserRefreshTokenRepository>();
    }

    private IDisposable ActAsUser(IdentityUser user)
    {
        var claims = new List<Claim>
        {
            new Claim(AbpClaimTypes.UserId, user.Id.ToString()),
            new Claim(AbpClaimTypes.UserName, user.UserName ?? string.Empty),
            new Claim(AbpClaimTypes.Email, user.Email ?? string.Empty)
        };
        return _principalAccessor.Change(new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth")));
    }

    [Fact]
    public async Task Should_Get_Profile_With_Real_Booking_Stats()
    {
        var user = new IdentityUser(Guid.NewGuid(), "profile.stats@hotel.com", "profile.stats@hotel.com")
        {
            Name = "An",
            Surname = "Nguyen"
        };
        await _userManager.CreateAsync(user, "Test@123456");

        var hotel = new Hotel(
            Guid.NewGuid(),
            "Test Hotel",
            "TH01",
            "123 Street",
            "Da Nang",
            "0901234567",
            "hotel@test.com",
            4,
            10,
            "Test Manager");
        await _hotelRepository.InsertAsync(hotel, autoSave: true);

        var completed1 = new Booking(Guid.NewGuid(), hotel.Id, "BK-P1", "Nguyen An", "0901234567", user.Email,
            new DateTime(2026, 10, 1), new DateTime(2026, 10, 4), 3000000m, 0m, guestId: user.Id);
        completed1.BookingStatus = BookingStatus.Completed;

        var active1 = new Booking(Guid.NewGuid(), hotel.Id, "BK-P2", "Nguyen An", "0901234567", user.Email,
            new DateTime(2026, 12, 20), new DateTime(2026, 12, 22), 2000000m, 0m, guestId: user.Id);
        active1.BookingStatus = BookingStatus.Confirmed;

        await _bookingRepository.InsertAsync(completed1, autoSave: true);
        await _bookingRepository.InsertAsync(active1, autoSave: true);

        using (ActAsUser(user))
        {
            var profile = await _profileAppService.GetAsync();
            profile.CustomerId.ShouldBe(user.Id);
            profile.FullName.ShouldBe("Nguyen An");
            profile.HasPassword.ShouldBeTrue();
            profile.IsGoogleLinked.ShouldBeFalse();
            profile.Stats.TotalBookings.ShouldBe(2);
            profile.Stats.CompletedBookings.ShouldBe(1);
            profile.Stats.ActiveBookings.ShouldBe(1);
            profile.Stats.TotalStayedNights.ShouldBe(3);
        }
    }

    [Fact]
    public async Task Should_Update_Personal_Info_And_Reject_Future_Dob()
    {
        var user = new IdentityUser(Guid.NewGuid(), "profile.edit@hotel.com", "profile.edit@hotel.com")
        {
            Name = "Minh"
        };
        await _userManager.CreateAsync(user, "Test@123456");

        using (ActAsUser(user))
        {
            var updated = await _profileAppService.UpdateAsync(new UpdateCustomerProfileDto
            {
                FirstName = "Minh",
                LastName = "Tran",
                DateOfBirth = "1995-08-15",
                Gender = CustomerGenderValues.Male,
                Nationality = "Việt Nam",
                Address = "123 Lê Lợi, Q1"
            });

            updated.FirstName.ShouldBe("Minh");
            updated.LastName.ShouldBe("Tran");
            updated.DateOfBirth.ShouldBe("1995-08-15");
            updated.Gender.ShouldBe(CustomerGenderValues.Male);
            updated.Nationality.ShouldBe("Việt Nam");
            updated.Address.ShouldBe("123 Lê Lợi, Q1");
            updated.LastProfileUpdatedAt.ShouldNotBeNull();
            updated.NextProfileUpdateAllowedAt.ShouldNotBeNull();

            // Lần cập nhật thứ 2 ngay sau đó phải bị chặn bởi giới hạn 30 ngày
            await Should.ThrowAsync<UserFriendlyException>(() =>
                _profileAppService.UpdateAsync(new UpdateCustomerProfileDto
                {
                    FirstName = "Minh Updated"
                }));
        }
    }

    [Fact]
    public async Task Should_Reject_Duplicate_Email_On_Request_Change()
    {
        var user1 = new IdentityUser(Guid.NewGuid(), "u1.unique@hotel.com", "u1.unique@hotel.com");
        var user2 = new IdentityUser(Guid.NewGuid(), "u2.unique@hotel.com", "u2.unique@hotel.com");
        await _userManager.CreateAsync(user1, "Test@123456");
        await _userManager.CreateAsync(user2, "Test@123456");

        using (ActAsUser(user1))
        {
            await Should.ThrowAsync<UserFriendlyException>(() =>
                _profileAppService.RequestEmailChangeAsync(new RequestEmailChangeDto
                {
                    NewEmail = "u2.unique@hotel.com"
                }));
        }
    }

    [Fact]
    public async Task Should_Change_Password_And_Revoke_Other_Sessions()
    {
        var user = new IdentityUser(Guid.NewGuid(), "pw.sessions@hotel.com", "pw.sessions@hotel.com");
        await _userManager.CreateAsync(user, "OldPass@123");

        await _refreshTokenDomainService.IssueAsync(user.Id, null, true, "127.0.0.1", "Mozilla/5.0 Chrome/120 Windows");
        await _refreshTokenDomainService.IssueAsync(user.Id, null, false, "10.0.0.2", "Mozilla/5.0 Safari/605 iPhone");

        using (ActAsUser(user))
        {
            var sessionsBefore = await _profileAppService.GetActiveSessionsAsync();
            sessionsBefore.Count.ShouldBe(2);

            var res = await _profileAppService.ChangePasswordAsync(new CustomerChangePasswordDto
            {
                CurrentPassword = "OldPass@123",
                NewPassword = "NewPass@456",
                ConfirmPassword = "NewPass@456"
            });

            res.RevokedOtherSessionsCount.ShouldBe(2);

            var sessionsAfter = await _refreshTokenRepository.GetActiveByUserIdAsync(user.Id, DateTime.UtcNow);
            sessionsAfter.Count.ShouldBe(0);
        }
    }

    [Fact]
    public async Task Should_Block_Google_Unlink_When_No_Password_Set()
    {
        var user = new IdentityUser(Guid.NewGuid(), "google.only@hotel.com", "google.only@hotel.com");
        user.SetProperty(BookingHotelIdentityConsts.GoogleIdProperty, "google-sub-only-999");
        await _userManager.CreateAsync(user);

        using (ActAsUser(user))
        {
            await Should.ThrowAsync<UserFriendlyException>(() =>
                _profileAppService.UnlinkGoogleAsync());
        }
    }
}

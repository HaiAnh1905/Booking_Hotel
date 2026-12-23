using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using BookingHotel.Hotels;
using BookingHotel.Identity;
using BookingHotel.Manager.Profile;
using BookingHotel.Profile;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using Volo.Abp.Security.Claims;
using Xunit;

namespace BookingHotel.EntityFrameworkCore.Manager;

[Collection(BookingHotelTestConsts.CollectionDefinitionName)]
public class ManagerProfileAppServiceTests : BookingHotelEntityFrameworkCoreTestBase
{
    private readonly IManagerProfileAppService _profileAppService;
    private readonly IdentityUserManager _userManager;
    private readonly ICurrentPrincipalAccessor _principalAccessor;
    private readonly IRepository<Hotel, Guid> _hotelRepository;
    private readonly IRepository<UserHotelAssignment, Guid> _assignmentRepository;
    private readonly RefreshTokenDomainService _refreshTokenDomainService;
    private readonly IUserRefreshTokenRepository _refreshTokenRepository;

    public ManagerProfileAppServiceTests()
    {
        _profileAppService = GetRequiredService<IManagerProfileAppService>();
        _userManager = GetRequiredService<IdentityUserManager>();
        _principalAccessor = GetRequiredService<ICurrentPrincipalAccessor>();
        _hotelRepository = GetRequiredService<IRepository<Hotel, Guid>>();
        _assignmentRepository = GetRequiredService<IRepository<UserHotelAssignment, Guid>>();
        _refreshTokenDomainService = GetRequiredService<RefreshTokenDomainService>();
        _refreshTokenRepository = GetRequiredService<IUserRefreshTokenRepository>();
    }

    private IDisposable ActAsManager(IdentityUser user)
    {
        var claims = new List<Claim>
        {
            new Claim(AbpClaimTypes.UserId, user.Id.ToString()),
            new Claim(AbpClaimTypes.UserName, user.UserName ?? string.Empty),
            new Claim(AbpClaimTypes.Email, user.Email ?? string.Empty),
            new Claim(AbpClaimTypes.Role, "HotelManager")
        };
        return _principalAccessor.Change(new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth")));
    }

    [Fact]
    public async Task Should_Get_Manager_Profile_With_Active_Assigned_Hotels()
    {
        var user = new IdentityUser(Guid.NewGuid(), "mgr.profile@hotel.com", "mgr.profile@hotel.com")
        {
            Name = "Hung",
            Surname = "Le"
        };
        await _userManager.CreateAsync(user, "Manager@123");

        var hotel1 = new Hotel(Guid.NewGuid(), "Branch One", "B01", "1 Le Loi", "Da Nang", "0901112222", "b1@hotel.com", 4, 20, "Hung");
        var hotel2 = new Hotel(Guid.NewGuid(), "Branch Old", "B02", "2 Le Loi", "Hue", "0903334444", "b2@hotel.com", 3, 15, "Hung");
        await _hotelRepository.InsertAsync(hotel1, autoSave: true);
        await _hotelRepository.InsertAsync(hotel2, autoSave: true);

        await _assignmentRepository.InsertAsync(new UserHotelAssignment(Guid.NewGuid(), user.Id, hotel1.Id, isPrimary: true, isActive: true), autoSave: true);
        await _assignmentRepository.InsertAsync(new UserHotelAssignment(Guid.NewGuid(), user.Id, hotel2.Id, isPrimary: false, isActive: false), autoSave: true);

        using (ActAsManager(user))
        {
            var profile = await _profileAppService.GetAsync();
            profile.FullName.ShouldBe("Le Hung");
            profile.AssignedHotels.Count.ShouldBe(1);
            profile.AssignedHotels[0].Code.ShouldBe("B01");
            profile.AssignedHotels[0].IsPrimary.ShouldBeTrue();
            profile.Stats.AssignedHotelsCount.ShouldBe(1);
        }
    }

    [Fact]
    public async Task Should_Update_Directly_Without_30Day_Lock_And_Enforce_Min_Age()
    {
        var user = new IdentityUser(Guid.NewGuid(), "mgr.edit@hotel.com", "mgr.edit@hotel.com")
        {
            Name = "Lan"
        };
        await _userManager.CreateAsync(user, "Manager@123");

        using (ActAsManager(user))
        {
            var first = await _profileAppService.UpdateAsync(new UpdateManagerProfileDto
            {
                FirstName = "Lan",
                LastName = "Pham",
                PhoneNumber = "0909888777",
                DateOfBirth = "1990-05-12",
                Gender = CustomerGenderValues.Female,
                Address = "Da Nang"
            });
            first.PhoneNumber.ShouldBe("0909888777");
            first.Email.ShouldBe("mgr.edit@hotel.com");

            // Q2: Không khóa 30 ngày — cho phép cập nhật lần 2 ngay lập tức
            var second = await _profileAppService.UpdateAsync(new UpdateManagerProfileDto
            {
                FirstName = "Lan Anh",
                PhoneNumber = "0911222333"
            });
            second.FirstName.ShouldBe("Lan Anh");
            second.PhoneNumber.ShouldBe("0911222333");

            // Chặn tuổi < 18
            await Should.ThrowAsync<UserFriendlyException>(() =>
                _profileAppService.UpdateAsync(new UpdateManagerProfileDto
                {
                    FirstName = "Lan Anh",
                    DateOfBirth = DateTime.UtcNow.AddYears(-10).ToString("yyyy-MM-dd")
                }));
        }
    }

    [Fact]
    public async Task Should_Change_Password_And_Revoke_Other_Sessions()
    {
        var user = new IdentityUser(Guid.NewGuid(), "mgr.pw@hotel.com", "mgr.pw@hotel.com");
        await _userManager.CreateAsync(user, "OldMgr@123");

        await _refreshTokenDomainService.IssueAsync(user.Id, null, true, "127.0.0.1", "Mozilla/5.0 Chrome/120 Windows");

        using (ActAsManager(user))
        {
            var res = await _profileAppService.ChangePasswordAsync(new CustomerChangePasswordDto
            {
                CurrentPassword = "OldMgr@123",
                NewPassword = "NewMgr@456",
                ConfirmPassword = "NewMgr@456"
            });
            res.RevokedOtherSessionsCount.ShouldBe(1);

            var remaining = await _refreshTokenRepository.GetActiveByUserIdAsync(user.Id, DateTime.UtcNow);
            remaining.Count.ShouldBe(0);
        }
    }
}

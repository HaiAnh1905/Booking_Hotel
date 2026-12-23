using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using BookingHotel.Bookings;
using BookingHotel.Hotels;
using BookingHotel.Identity;
using BookingHotel.Manager.Feedback;
using BookingHotel.Reviews;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using Volo.Abp.Security.Claims;
using Xunit;

namespace BookingHotel.EntityFrameworkCore.Reviews;

[Collection(BookingHotelTestConsts.CollectionDefinitionName)]
public class ReviewAppServiceTests : BookingHotelEntityFrameworkCoreTestBase
{
    private readonly ICustomerReviewAppService _customerReviewAppService;
    private readonly IPublicHotelReviewAppService _publicHotelReviewAppService;
    private readonly IManagerFeedbackAppService _managerFeedbackAppService;
    private readonly IdentityUserManager _userManager;
    private readonly ICurrentPrincipalAccessor _principalAccessor;
    private readonly IRepository<Hotel, Guid> _hotelRepository;
    private readonly IRepository<Booking, Guid> _bookingRepository;
    private readonly IRepository<Review, Guid> _reviewRepository;
    private readonly IRepository<UserHotelAssignment, Guid> _assignmentRepository;

    public ReviewAppServiceTests()
    {
        _customerReviewAppService = GetRequiredService<ICustomerReviewAppService>();
        _publicHotelReviewAppService = GetRequiredService<IPublicHotelReviewAppService>();
        _managerFeedbackAppService = GetRequiredService<IManagerFeedbackAppService>();
        _userManager = GetRequiredService<IdentityUserManager>();
        _principalAccessor = GetRequiredService<ICurrentPrincipalAccessor>();
        _hotelRepository = GetRequiredService<IRepository<Hotel, Guid>>();
        _bookingRepository = GetRequiredService<IRepository<Booking, Guid>>();
        _reviewRepository = GetRequiredService<IRepository<Review, Guid>>();
        _assignmentRepository = GetRequiredService<IRepository<UserHotelAssignment, Guid>>();
    }

    private IDisposable ActAsUser(IdentityUser user, params string[] roles)
    {
        var claims = new List<Claim>
        {
            new Claim(AbpClaimTypes.UserId, user.Id.ToString()),
            new Claim(AbpClaimTypes.UserName, user.UserName ?? string.Empty),
            new Claim(AbpClaimTypes.Email, user.Email ?? string.Empty)
        };
        foreach (var role in roles)
        {
            claims.Add(new Claim(AbpClaimTypes.Role, role));
        }

        return _principalAccessor.Change(new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth")));
    }

    private async Task<IdentityUser> CreateTestUserAsync(string email, string name = "Guest", string surname = "Test")
    {
        var user = new IdentityUser(Guid.NewGuid(), email, email)
        {
            Name = name,
            Surname = surname
        };
        await _userManager.CreateAsync(user, "Test@12345");
        return user;
    }

    private async Task<Hotel> CreateTestHotelAsync(string code)
    {
        var hotel = new Hotel(
            Guid.NewGuid(),
            $"Review Hotel {code}",
            code,
            "100 Bach Dang",
            "Da Nang",
            "0901234567",
            $"{code.ToLowerInvariant()}@hotel.com",
            4,
            20,
            "Admin");
        return await _hotelRepository.InsertAsync(hotel, autoSave: true);
    }

    private async Task<Booking> CreateTestBookingAsync(
        Guid hotelId,
        Guid guestId,
        string code,
        BookingStatus status,
        DateTime checkOutDate,
        DateTime? actualCheckOutTime = null,
        string guestName = "Nguyen Van A")
    {
        var booking = new Booking(
            Guid.NewGuid(),
            hotelId,
            code,
            guestName,
            "0909998888",
            "guest@example.com",
            checkOutDate.AddDays(-2),
            checkOutDate,
            2000000m)
        {
            GuestId = guestId,
            BookingStatus = status,
            ActualCheckOutTime = actualCheckOutTime
        };
        return await _bookingRepository.InsertAsync(booking, autoSave: true);
    }

    [Fact]
    public async Task CustomerReview_Create_Should_Succeed_Compute_OverallScore_And_Prevent_Duplicate()
    {
        var guest = await CreateTestUserAsync("rev.guest1@example.com", "An", "Nguyen");
        var hotel = await CreateTestHotelAsync("RV01");
        var booking = await CreateTestBookingAsync(
            hotel.Id,
            guest.Id,
            "BH-REV-001",
            BookingStatus.Completed,
            DateTime.UtcNow.Date.AddDays(-2),
            DateTime.UtcNow.AddDays(-2));

        using (ActAsUser(guest, "Customer"))
        {
            var created = await _customerReviewAppService.CreateAsync(new CreateCustomerReviewDto
            {
                BookingId = booking.Id,
                CleanlinessScore = 5,
                StaffScore = 5,
                AmenitiesScore = 4,
                LocationScore = 4,
                Comment = "Phòng rất sạch sẽ, nhân viên nhiệt tình và vị trí thuận tiện.",
                IsAnonymous = false
            });

            created.BookingId.ShouldBe(booking.Id);
            created.HotelId.ShouldBe(hotel.Id);
            created.OverallScore.ShouldBe(4.5);
            created.EditCount.ShouldBe(0);
            created.CanEdit.ShouldBeTrue();
            created.IsHidden.ShouldBeFalse();

            var myReviews = await _customerReviewAppService.GetMyReviewsAsync();
            myReviews.ShouldContain(r => r.Id == created.Id && r.BookingCode == "BH-REV-001");

            var dupEx = await Should.ThrowAsync<BusinessException>(async () =>
                await _customerReviewAppService.CreateAsync(new CreateCustomerReviewDto
                {
                    BookingId = booking.Id,
                    CleanlinessScore = 4,
                    StaffScore = 4,
                    AmenitiesScore = 4,
                    LocationScore = 4,
                    Comment = "Thử gửi đánh giá trùng cho cùng một đơn đặt phòng.",
                    IsAnonymous = false
                }));
            dupEx.Code.ShouldBe("BookingHotel:ReviewAlreadySubmitted");
        }
    }

    [Fact]
    public async Task CustomerReview_Create_Should_Enforce_Status_Ownership_And_30Day_Window()
    {
        var owner = await CreateTestUserAsync("rev.owner@example.com");
        var other = await CreateTestUserAsync("rev.other@example.com");
        var hotel = await CreateTestHotelAsync("RV02");

        var checkedInBooking = await CreateTestBookingAsync(
            hotel.Id, owner.Id, "BH-REV-002A", BookingStatus.CheckedIn, DateTime.UtcNow.Date.AddDays(1));
        var expiredBooking = await CreateTestBookingAsync(
            hotel.Id, owner.Id, "BH-REV-002B", BookingStatus.Completed,
            DateTime.UtcNow.Date.AddDays(-35), DateTime.UtcNow.AddDays(-35));
        var validBooking = await CreateTestBookingAsync(
            hotel.Id, owner.Id, "BH-REV-002C", BookingStatus.Completed,
            DateTime.UtcNow.Date.AddDays(-3), DateTime.UtcNow.AddDays(-3));

        using (ActAsUser(owner, "Customer"))
        {
            var statusEx = await Should.ThrowAsync<BusinessException>(async () =>
                await _customerReviewAppService.CreateAsync(new CreateCustomerReviewDto
                {
                    BookingId = checkedInBooking.Id,
                    CleanlinessScore = 5,
                    StaffScore = 5,
                    AmenitiesScore = 5,
                    LocationScore = 5,
                    Comment = "Chưa check-out nhưng thử gửi đánh giá sớm."
                }));
            statusEx.Code.ShouldBe("BookingHotel:ReviewBookingNotCompleted");

            var windowEx = await Should.ThrowAsync<BusinessException>(async () =>
                await _customerReviewAppService.CreateAsync(new CreateCustomerReviewDto
                {
                    BookingId = expiredBooking.Id,
                    CleanlinessScore = 5,
                    StaffScore = 5,
                    AmenitiesScore = 5,
                    LocationScore = 5,
                    Comment = "Đơn đã trả phòng quá 30 ngày không còn được gửi đánh giá."
                }));
            windowEx.Code.ShouldBe("BookingHotel:ReviewSubmissionWindowExpired");
        }

        using (ActAsUser(other, "Customer"))
        {
            var idorEx = await Should.ThrowAsync<BusinessException>(async () =>
                await _customerReviewAppService.CreateAsync(new CreateCustomerReviewDto
                {
                    BookingId = validBooking.Id,
                    CleanlinessScore = 5,
                    StaffScore = 5,
                    AmenitiesScore = 5,
                    LocationScore = 5,
                    Comment = "Tài khoản khác cố gửi đánh giá cho đơn không phải của mình."
                }));
            idorEx.Code.ShouldBe("BookingHotel:ReviewBookingNotOwned");
        }
    }

    [Fact]
    public async Task CustomerReview_Update_Should_Allow_Single_Edit_And_Block_Second_Or_NonOwner()
    {
        var owner = await CreateTestUserAsync("rev.edit.owner@example.com");
        var stranger = await CreateTestUserAsync("rev.edit.other@example.com");
        var hotel = await CreateTestHotelAsync("RV03");
        var booking = await CreateTestBookingAsync(
            hotel.Id, owner.Id, "BH-REV-003", BookingStatus.Completed,
            DateTime.UtcNow.Date.AddDays(-1), DateTime.UtcNow.AddDays(-1));

        CustomerReviewDto created;
        using (ActAsUser(owner, "Customer"))
        {
            created = await _customerReviewAppService.CreateAsync(new CreateCustomerReviewDto
            {
                BookingId = booking.Id,
                CleanlinessScore = 4,
                StaffScore = 4,
                AmenitiesScore = 4,
                LocationScore = 4,
                Comment = "Trải nghiệm ban đầu khá tốt và ổn định.",
                IsAnonymous = false
            });
        }

        using (ActAsUser(stranger, "Customer"))
        {
            var notOwnedEx = await Should.ThrowAsync<BusinessException>(async () =>
                await _customerReviewAppService.UpdateAsync(created.Id, new UpdateCustomerReviewDto
                {
                    CleanlinessScore = 1,
                    StaffScore = 1,
                    AmenitiesScore = 1,
                    LocationScore = 1,
                    Comment = "Người lạ cố chỉnh sửa đánh giá của người khác."
                }));
            notOwnedEx.Code.ShouldBe("BookingHotel:ReviewNotOwned");
        }

        using (ActAsUser(owner, "Customer"))
        {
            var updated = await _customerReviewAppService.UpdateAsync(created.Id, new UpdateCustomerReviewDto
            {
                CleanlinessScore = 5,
                StaffScore = 5,
                AmenitiesScore = 5,
                LocationScore = 5,
                Comment = "Cập nhật đánh giá: dịch vụ sau đó hỗ trợ cực kỳ chu đáo!",
                IsAnonymous = true
            });

            updated.OverallScore.ShouldBe(5.0);
            updated.EditCount.ShouldBe(1);
            updated.CanEdit.ShouldBeFalse();
            updated.IsAnonymous.ShouldBeTrue();
            updated.LastEditedAt.ShouldNotBeNull();

            var secondEditEx = await Should.ThrowAsync<BusinessException>(async () =>
                await _customerReviewAppService.UpdateAsync(created.Id, new UpdateCustomerReviewDto
                {
                    CleanlinessScore = 3,
                    StaffScore = 3,
                    AmenitiesScore = 3,
                    LocationScore = 3,
                    Comment = "Thử chỉnh sửa lần thứ hai phải bị từ chối."
                }));
            secondEditEx.Code.ShouldBe("BookingHotel:ReviewEditLimitReached");
        }
    }

    [Fact]
    public async Task PublicHotelReview_And_ManagerModeration_Should_Work_EndToEnd()
    {
        var guest1 = await CreateTestUserAsync("rev.pub1@example.com", "Binh", "Tran");
        var guest2 = await CreateTestUserAsync("rev.pub2@example.com", "Chi", "Le");
        var manager = await CreateTestUserAsync("rev.mgr@example.com", "Quan", "Ly");
        var hotel = await CreateTestHotelAsync("RV04");
        var otherHotel = await CreateTestHotelAsync("RV05");

        await _assignmentRepository.InsertAsync(
            new UserHotelAssignment(Guid.NewGuid(), manager.Id, hotel.Id, isPrimary: true, isActive: true),
            autoSave: true);

        var booking1 = await CreateTestBookingAsync(
            hotel.Id, guest1.Id, "BH-REV-004A", BookingStatus.Completed,
            DateTime.UtcNow.Date.AddDays(-2), DateTime.UtcNow.AddDays(-2), "Tran Binh");
        var booking2 = await CreateTestBookingAsync(
            hotel.Id, guest2.Id, "BH-REV-004B", BookingStatus.Completed,
            DateTime.UtcNow.Date.AddDays(-1), DateTime.UtcNow.AddDays(-1), "Le Chi");

        CustomerReviewDto rev1;
        CustomerReviewDto rev2;

        using (ActAsUser(guest1, "Customer"))
        {
            rev1 = await _customerReviewAppService.CreateAsync(new CreateCustomerReviewDto
            {
                BookingId = booking1.Id,
                CleanlinessScore = 5,
                StaffScore = 5,
                AmenitiesScore = 5,
                LocationScore = 5,
                Comment = "Khách sạn tuyệt vời, ẩn danh để bảo mật thông tin.",
                IsAnonymous = true
            });
        }

        using (ActAsUser(guest2, "Customer"))
        {
            rev2 = await _customerReviewAppService.CreateAsync(new CreateCustomerReviewDto
            {
                BookingId = booking2.Id,
                CleanlinessScore = 4,
                StaffScore = 4,
                AmenitiesScore = 4,
                LocationScore = 4,
                Comment = "Phòng gọn gàng, nhân viên thân thiện và hỗ trợ nhanh.",
                IsAnonymous = false
            });
        }

        // Public query before moderation: 2 visible reviews, average 4.5, rev1 masked
        var pubBefore = await _publicHotelReviewAppService.GetHotelReviewsAsync(hotel.Id, new GetPublicHotelReviewsInput
        {
            SortBy = PublicReviewSortBy.HighestScore,
            MaxResultCount = 10
        });

        pubBefore.Summary.TotalCount.ShouldBe(2);
        pubBefore.Summary.AverageOverallScore.ShouldBe(4.5);
        pubBefore.Summary.StarDistribution[5].ShouldBe(1);
        pubBefore.Summary.StarDistribution[4].ShouldBe(1);
        pubBefore.Items.Count.ShouldBe(2);
        pubBefore.Items[0].Id.ShouldBe(rev1.Id);
        pubBefore.Items[0].IsAnonymous.ShouldBeTrue();
        pubBefore.Items[0].GuestDisplayName.ShouldNotContain("Tran Binh");
        pubBefore.Items[0].GuestAvatarUrl.ShouldBeNull();
        pubBefore.Items[1].GuestDisplayName.ShouldBe("Le Chi");

        // Manager replies & moderates (hide -> verify excluded -> unhide -> verify restored)
        using (ActAsUser(manager, "HotelManager"))
        {
            var replied = await _managerFeedbackAppService.ReplyToReviewAsync(rev2.Id, new ReplyReviewDto
            {
                HotelId = hotel.Id,
                ReplyContent = "Cảm ơn quý khách đã lưu trú và gửi nhận xét tích cực!"
            });
            replied.OfficialReply.ShouldNotBeNull();
            replied.OfficialReply!.ShouldContain("Cảm ơn quý khách");

            // Hide requires >= 5 chars reason
            var shortReasonEx = await Should.ThrowAsync<BusinessException>(async () =>
                await _managerFeedbackAppService.SetReviewVisibilityAsync(rev1.Id, new SetReviewVisibilityDto
                {
                    HotelId = hotel.Id,
                    IsHidden = true,
                    Reason = "spam"
                }));
            shortReasonEx.Code.ShouldBe("BookingHotel:ReviewHideReasonRequired");

            var hidden = await _managerFeedbackAppService.SetReviewVisibilityAsync(rev1.Id, new SetReviewVisibilityDto
            {
                HotelId = hotel.Id,
                IsHidden = true,
                Reason = "Nội dung spam kiểm thử kiểm duyệt"
            });
            hidden.IsHidden.ShouldBeTrue();
            hidden.HiddenReason.ShouldBe("Nội dung spam kiểm thử kiểm duyệt");

            // Cross-hotel operation forbidden
            await Should.ThrowAsync<Exception>(async () =>
                await _managerFeedbackAppService.SetReviewVisibilityAsync(rev1.Id, new SetReviewVisibilityDto
                {
                    HotelId = otherHotel.Id,
                    IsHidden = false
                }));
        }

        // Public query while rev1 is hidden -> only rev2 remains (average 4.0)
        var pubHidden = await _publicHotelReviewAppService.GetHotelReviewsAsync(hotel.Id, new GetPublicHotelReviewsInput());
        pubHidden.Summary.TotalCount.ShouldBe(1);
        pubHidden.Summary.AverageOverallScore.ShouldBe(4.0);
        pubHidden.Items.Count.ShouldBe(1);
        pubHidden.Items[0].Id.ShouldBe(rev2.Id);
        pubHidden.Items[0].OfficialReply.ShouldNotBeNull();
        pubHidden.Items[0].OfficialReply!.ShouldContain("Cảm ơn quý khách");

        // Unhide restores rev1 publicly
        using (ActAsUser(manager, "HotelManager"))
        {
            var restored = await _managerFeedbackAppService.SetReviewVisibilityAsync(rev1.Id, new SetReviewVisibilityDto
            {
                HotelId = hotel.Id,
                IsHidden = false
            });
            restored.IsHidden.ShouldBeFalse();
        }

        var pubRestored = await _publicHotelReviewAppService.GetHotelReviewsAsync(hotel.Id, new GetPublicHotelReviewsInput
        {
            RatingBucket = 5
        });
        pubRestored.Summary.TotalCount.ShouldBe(2);
        pubRestored.TotalCount.ShouldBe(1);
        pubRestored.Items.Single().Id.ShouldBe(rev1.Id);
    }

    [Fact]
    public async Task CustomerReview_Photos_Delete_And_Report_Should_Enforce_All_Rules()
    {
        var author = await CreateTestUserAsync("rev.author5@example.com", "Huy", "Pham");
        var reporter = await CreateTestUserAsync("rev.reporter5@example.com", "Lan", "Vo");
        var manager = await CreateTestUserAsync("rev.mgr5@example.com", "Quan", "Ly");
        var hotel = await CreateTestHotelAsync("RV06");

        await _assignmentRepository.InsertAsync(
            new UserHotelAssignment(Guid.NewGuid(), manager.Id, hotel.Id, isPrimary: true, isActive: true),
            autoSave: true);

        var booking = await CreateTestBookingAsync(
            hotel.Id, author.Id, "BH-REV-006", BookingStatus.Completed,
            DateTime.UtcNow.Date.AddDays(-1), DateTime.UtcNow.AddDays(-1), "Pham Huy");

        var validPhotos = Enumerable.Range(1, 5)
            .Select(i => $"{ReviewPhotoConsts.PhotoApiPrefix}sample_{i}.jpg")
            .ToList();
        var tooManyPhotos = Enumerable.Range(1, 6)
            .Select(i => $"{ReviewPhotoConsts.PhotoApiPrefix}sample_{i}.jpg")
            .ToList();

        CustomerReviewDto created;
        using (ActAsUser(author, "Customer"))
        {
            var maxEx = await Should.ThrowAsync<BusinessException>(async () =>
                await _customerReviewAppService.CreateAsync(new CreateCustomerReviewDto
                {
                    BookingId = booking.Id,
                    CleanlinessScore = 5,
                    StaffScore = 5,
                    AmenitiesScore = 4,
                    LocationScore = 5,
                    Comment = "Thử đính kèm 6 ảnh vượt quá giới hạn 5 ảnh cho phép.",
                    PhotoUrls = tooManyPhotos
                }));
            maxEx.Code.ShouldBe("BookingHotel:ReviewTooManyPhotos");

            created = await _customerReviewAppService.CreateAsync(new CreateCustomerReviewDto
            {
                BookingId = booking.Id,
                CleanlinessScore = 5,
                StaffScore = 5,
                AmenitiesScore = 4,
                LocationScore = 5,
                Comment = "Phòng rất đẹp, chụp 5 ảnh thực tế làm kỷ niệm lưu trú.",
                PhotoUrls = validPhotos
            });

            created.PhotoUrls.Count.ShouldBe(5);
            created.CanDelete.ShouldBeTrue();

            // Self-report blocked
            var selfReportEx = await Should.ThrowAsync<BusinessException>(async () =>
                await _customerReviewAppService.ReportAsync(created.Id, new ReportReviewDto
                {
                    Reason = "Tự báo cáo đánh giá của chính mình"
                }));
            selfReportEx.Code.ShouldBe("BookingHotel:ReviewCannotReportOwn");
        }

        // Another user reports violation
        using (ActAsUser(reporter, "Customer"))
        {
            var reportRes = await _customerReviewAppService.ReportAsync(created.Id, new ReportReviewDto
            {
                Reason = "Nội dung có dấu hiệu spam quảng cáo"
            });
            reportRes.ReportCount.ShouldBe(1);

            // Duplicate report by same user blocked
            var dupReportEx = await Should.ThrowAsync<BusinessException>(async () =>
                await _customerReviewAppService.ReportAsync(created.Id, new ReportReviewDto
                {
                    Reason = "Báo cáo lại lần hai"
                }));
            dupReportEx.Code.ShouldBe("BookingHotel:ReviewAlreadyReported");

            // Public query reflects photos & HasCurrentUserReported
            var pub = await _publicHotelReviewAppService.GetHotelReviewsAsync(hotel.Id, new GetPublicHotelReviewsInput());
            pub.Items.Single().PhotoUrls.Count.ShouldBe(5);
            pub.Items.Single().HasCurrentUserReported.ShouldBeTrue();

            // Non-owner cannot delete
            var notOwnedDelEx = await Should.ThrowAsync<BusinessException>(async () =>
                await _customerReviewAppService.DeleteAsync(created.Id));
            notOwnedDelEx.Code.ShouldBe("BookingHotel:ReviewNotOwned");
        }

        // Manager sees report count & photos
        using (ActAsUser(manager, "HotelManager"))
        {
            var mgrList = await _managerFeedbackAppService.GetReviewsAsync(hotel.Id);
            var item = mgrList.Single(r => r.Id == created.Id);
            item.ReportCount.ShouldBe(1);
            item.LastReportReason.ShouldBe("Nội dung có dấu hiệu spam quảng cáo");
            item.PhotoUrls.Count.ShouldBe(5);
        }

        // Owner deletes review
        using (ActAsUser(author, "Customer"))
        {
            await _customerReviewAppService.DeleteAsync(created.Id);
            var myAfter = await _customerReviewAppService.GetMyReviewsAsync();
            myAfter.ShouldNotContain(r => r.Id == created.Id);
        }

        var pubAfterDelete = await _publicHotelReviewAppService.GetHotelReviewsAsync(hotel.Id, new GetPublicHotelReviewsInput());
        pubAfterDelete.Summary.TotalCount.ShouldBe(0);
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using BookingHotel.Bookings;
using BookingHotel.Hotels;
using BookingHotel.Identity;
using BookingHotel.Rooms;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Modularity;
using Volo.Abp.Security.Claims;
using Volo.Abp.Timing;
using Volo.Abp.Users;
using Xunit;

namespace BookingHotel.Payments;

public abstract class BookingPaymentAppServiceTests<TStartupModule> : BookingHotelApplicationTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{
    protected IBookingPaymentAppService PaymentAppService { get; }
    protected IRepository<Hotel, Guid> HotelRepository { get; }
    protected IRepository<RoomType, Guid> RoomTypeRepository { get; }
    protected IRepository<Booking, Guid> BookingRepository { get; }
    protected IRepository<PaymentTransaction, Guid> PaymentTransactionRepository { get; }
    protected ICurrentUser CurrentUser { get; }
    protected ICurrentPrincipalAccessor PrincipalAccessor { get; }
    protected IClock Clock { get; }

    protected BookingPaymentAppServiceTests()
    {
        PaymentAppService = GetRequiredService<IBookingPaymentAppService>();
        HotelRepository = GetRequiredService<IRepository<Hotel, Guid>>();
        RoomTypeRepository = GetRequiredService<IRepository<RoomType, Guid>>();
        BookingRepository = GetRequiredService<IRepository<Booking, Guid>>();
        PaymentTransactionRepository = GetRequiredService<IRepository<PaymentTransaction, Guid>>();
        CurrentUser = GetRequiredService<ICurrentUser>();
        PrincipalAccessor = GetRequiredService<ICurrentPrincipalAccessor>();
        Clock = GetRequiredService<IClock>();
    }

    private IDisposable ActAsUser(Guid userId, Guid? tenantId, params string[] roles)
    {
        var claims = new List<Claim>
        {
            new Claim(AbpClaimTypes.UserId, userId.ToString()),
            new Claim(AbpClaimTypes.UserName, $"user_{userId:N}"),
            new Claim(AbpClaimTypes.Email, $"user_{userId:N}@example.com")
        };
        if (tenantId.HasValue)
        {
            claims.Add(new Claim(AbpClaimTypes.TenantId, tenantId.Value.ToString()));
        }
        foreach (var role in roles)
        {
            claims.Add(new Claim(AbpClaimTypes.Role, role));
        }

        return PrincipalAccessor.Change(new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth")));
    }

    private IDisposable ActAsCustomer(Guid? userId = null) =>
        ActAsUser(userId ?? Guid.NewGuid(), tenantId: null, BookingHotelRoleConsts.Customer);

    private async Task<Booking> SeedPendingPaymentBookingAsync(
        decimal totalAmount = 1_500_000m,
        BookingStatus status = BookingStatus.PendingPayment)
    {
        var hotelId = Guid.NewGuid();
        var hotel = new Hotel(
            hotelId,
            "Payment Test Hotel",
            "PTH-" + hotelId.ToString("N")[..4].ToUpperInvariant(),
            "10 Le Loi",
            "Ho Chi Minh",
            "02838111222",
            "pay@bookinghotel.vn",
            5,
            20,
            "Manager");
        await HotelRepository.InsertAsync(hotel, autoSave: true);

        var roomType = new RoomType(Guid.NewGuid(), hotelId, "Deluxe King", totalAmount);
        await RoomTypeRepository.InsertAsync(roomType, autoSave: true);

        var checkIn = Clock.Now.Date.AddDays(3);
        var booking = new Booking(
            Guid.NewGuid(),
            hotelId,
            "BH-PAY-" + Guid.NewGuid().ToString("N")[..6].ToUpperInvariant(),
            "Nguyen Van A",
            "0901234567",
            "guest.pay@example.com",
            checkIn,
            checkIn.AddDays(1),
            totalAmount,
            0m,
            status,
            PaymentStatus.Unpaid,
            RoomAssignmentStatus.Unassigned,
            guestId: CurrentUser.Id,
            roomTypeId: roomType.Id)
        {
            PaymentPolicy = BookingPaymentPolicy.PayFullAmount,
            ExpectedPaymentAmount = totalAmount
        };

        await BookingRepository.InsertAsync(booking, autoSave: true);
        return booking;
    }

    private static string ExtractQueryParam(string url, string key)
    {
        var queryStart = url.IndexOf('?');
        if (queryStart < 0) return string.Empty;
        var pairs = url[(queryStart + 1)..].Split('&', StringSplitOptions.RemoveEmptyEntries);
        foreach (var pair in pairs)
        {
            var kv = pair.Split('=', 2);
            if (kv.Length == 2 && string.Equals(kv[0], key, StringComparison.OrdinalIgnoreCase))
            {
                return Uri.UnescapeDataString(kv[1]);
            }
        }
        return string.Empty;
    }

    private static Dictionary<string, string> ParseAllQueryParams(string url)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var queryStart = url.IndexOf('?');
        if (queryStart < 0) return result;
        var pairs = url[(queryStart + 1)..].Split('&', StringSplitOptions.RemoveEmptyEntries);
        foreach (var pair in pairs)
        {
            var kv = pair.Split('=', 2);
            if (kv.Length == 2)
            {
                result[kv[0]] = System.Net.WebUtility.UrlDecode(kv[1]);
            }
        }
        return result;
    }

    [Fact]
    public async Task Should_Initiate_And_Complete_Simulated_Payment_Idempotently()
    {
        using (ActAsCustomer())
        {
            var booking = await SeedPendingPaymentBookingAsync(1_200_000m, BookingStatus.PendingPayment);

            // 1. Initiate payment
            var initiated = await PaymentAppService.InitiateOnlinePaymentAsync(new InitiateBookingPaymentDto
            {
                BookingId = booking.Id
            });

            initiated.BookingId.ShouldBe(booking.Id);
            initiated.Amount.ShouldBe(1_200_000m);
            initiated.TransactionCode.ShouldNotBeNullOrWhiteSpace();
            initiated.PaymentUrl.ShouldNotBeNullOrWhiteSpace();

            var sig = ExtractQueryParam(initiated.PaymentUrl, "sig");
            sig.ShouldNotBeNullOrWhiteSpace();

            // 2. Complete simulated payment with valid HMAC signature
            var completed = await PaymentAppService.CompleteSimulatedPaymentAsync(new CompleteSimulatedPaymentDto
            {
                TransactionCode = initiated.TransactionCode,
                Signature = sig,
                Outcome = "Success",
                BankCode = "NCB"
            });
            completed.ReturnUrl.ShouldNotBeNullOrWhiteSpace();

            // 3. Verify payment return URL (real browser return flow)
            var returnQuery = ParseAllQueryParams(completed.ReturnUrl);
            var verified = await PaymentAppService.VerifyReturnAsync(new VerifyPaymentReturnDto
            {
                QueryParameters = returnQuery
            });
            verified.IsSuccess.ShouldBeTrue();
            verified.IsSignatureValid.ShouldBeTrue();

            // Verify booking transitioned to Confirmed & Paid
            var updatedBooking = await WithUnitOfWorkAsync(() => BookingRepository.GetAsync(booking.Id));
            updatedBooking.BookingStatus.ShouldBe(BookingStatus.Confirmed);
            updatedBooking.PaymentStatus.ShouldBe(PaymentStatus.Paid);

            // 4. Replaying same return verification must be idempotent (no duplicate succeeded transactions)
            var replayed = await PaymentAppService.VerifyReturnAsync(new VerifyPaymentReturnDto
            {
                QueryParameters = returnQuery
            });
            replayed.IsSuccess.ShouldBeTrue();

            var txList = await PaymentAppService.GetByBookingAsync(booking.Id);
            txList.Count(t => t.Status == PaymentTransactionStatus.Succeeded).ShouldBe(1);
            txList.Where(t => t.Status == PaymentTransactionStatus.Succeeded).Sum(t => t.Amount).ShouldBe(1_200_000m);
        }
    }

    [Fact]
    public async Task Should_Reject_Tampered_Signature_On_Simulated_Callback()
    {
        using (ActAsCustomer())
        {
            var booking = await SeedPendingPaymentBookingAsync(900_000m, BookingStatus.PendingPayment);
            var initiated = await PaymentAppService.InitiateOnlinePaymentAsync(new InitiateBookingPaymentDto
            {
                BookingId = booking.Id
            });

            await Should.ThrowAsync<BusinessException>(async () =>
            {
                await PaymentAppService.CompleteSimulatedPaymentAsync(new CompleteSimulatedPaymentDto
                {
                    TransactionCode = initiated.TransactionCode,
                    Signature = "INVALID_TAMPERED_SIGNATURE_123456",
                    Outcome = "Success"
                });
            });

            var unchangedBooking = await BookingRepository.GetAsync(booking.Id);
            unchangedBooking.BookingStatus.ShouldBe(BookingStatus.PendingPayment);
            unchangedBooking.PaymentStatus.ShouldBe(PaymentStatus.Unpaid);
        }
    }

    [Fact]
    public async Task Should_Block_Online_Payment_For_Cancelled_Or_NoShow_Booking()
    {
        using (ActAsCustomer())
        {
            var cancelledBooking = await SeedPendingPaymentBookingAsync(800_000m, BookingStatus.Cancelled);
            await Should.ThrowAsync<BusinessException>(async () =>
            {
                await PaymentAppService.InitiateOnlinePaymentAsync(new InitiateBookingPaymentDto
                {
                    BookingId = cancelledBooking.Id
                });
            });

            var noShowBooking = await SeedPendingPaymentBookingAsync(800_000m, BookingStatus.NoShow);
            await Should.ThrowAsync<BusinessException>(async () =>
            {
                await PaymentAppService.InitiateOnlinePaymentAsync(new InitiateBookingPaymentDto
                {
                    BookingId = noShowBooking.Id
                });
            });
        }
    }

    [Fact]
    public async Task Should_Block_Online_Payment_Initiation_For_Non_Customer_Roles()
    {
        var staffUserId = Guid.NewGuid();
        using (ActAsUser(staffUserId, Guid.NewGuid(), BookingHotelRoleConsts.Receptionist))
        {
            var booking = await SeedPendingPaymentBookingAsync(800_000m, BookingStatus.PendingPayment);
            var ex = await Should.ThrowAsync<BusinessException>(async () =>
            {
                await PaymentAppService.InitiateOnlinePaymentAsync(new InitiateBookingPaymentDto
                {
                    BookingId = booking.Id
                });
            });
            ex.Code.ShouldBe("BookingHotel:CustomerOnlyBookingAllowed");
        }
    }
}

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using BookingHotel.Bookings;
using BookingHotel.Frontdesk;
using BookingHotel.Frontdesk.Dtos;
using BookingHotel.Hotels;
using BookingHotel.Identity;
using BookingHotel.PublicBookings;
using BookingHotel.PublicBookings.Dtos;
using BookingHotel.PublicHotels;
using BookingHotel.PublicHotels.Dtos;
using BookingHotel.Rooms;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Security.Claims;
using Volo.Abp.Timing;
using Xunit;

namespace BookingHotel.EntityFrameworkCore.Concurrency;

[Collection(BookingHotelTestConsts.CollectionDefinitionName)]
public class ConcurrentRoomLockingTests : BookingHotelEntityFrameworkCoreTestBase
{
    private readonly ICustomerBookingAppService _customerBookingAppService;
    private readonly IPublicHotelAppService _publicHotelAppService;
    private readonly IFrontdeskReservationAppService _frontdeskAppService;
    private readonly IRepository<Hotel, Guid> _hotelRepository;
    private readonly IRepository<RoomType, Guid> _roomTypeRepository;
    private readonly IRepository<Room, Guid> _roomRepository;
    private readonly IRepository<RatePlan, Guid> _ratePlanRepository;
    private readonly IRepository<HotelRatePlan, Guid> _hotelRatePlanRepository;
    private readonly IRepository<Booking, Guid> _bookingRepository;
    private readonly IRepository<RoomAssignment, Guid> _roomAssignmentRepository;
    private readonly IRepository<RoomInventoryHold, Guid> _holdRepository;
    private readonly IRepository<UserHotelAssignment, Guid> _userHotelAssignmentRepository;
    private readonly ICurrentPrincipalAccessor _principalAccessor;
    private readonly IClock _clock;

    public ConcurrentRoomLockingTests()
    {
        _customerBookingAppService = GetRequiredService<ICustomerBookingAppService>();
        _publicHotelAppService = GetRequiredService<IPublicHotelAppService>();
        _frontdeskAppService = GetRequiredService<IFrontdeskReservationAppService>();
        _hotelRepository = GetRequiredService<IRepository<Hotel, Guid>>();
        _roomTypeRepository = GetRequiredService<IRepository<RoomType, Guid>>();
        _roomRepository = GetRequiredService<IRepository<Room, Guid>>();
        _ratePlanRepository = GetRequiredService<IRepository<RatePlan, Guid>>();
        _hotelRatePlanRepository = GetRequiredService<IRepository<HotelRatePlan, Guid>>();
        _bookingRepository = GetRequiredService<IRepository<Booking, Guid>>();
        _roomAssignmentRepository = GetRequiredService<IRepository<RoomAssignment, Guid>>();
        _holdRepository = GetRequiredService<IRepository<RoomInventoryHold, Guid>>();
        _userHotelAssignmentRepository = GetRequiredService<IRepository<UserHotelAssignment, Guid>>();
        _principalAccessor = GetRequiredService<ICurrentPrincipalAccessor>();
        _clock = GetRequiredService<IClock>();
    }

    private static ClaimsPrincipal BuildPrincipal(Guid userId, params string[] roles)
    {
        var claims = new List<Claim>
        {
            new Claim(AbpClaimTypes.UserId, userId.ToString()),
            new Claim(AbpClaimTypes.UserName, $"user_{userId:N}"),
            new Claim(AbpClaimTypes.Email, $"user_{userId:N}@bookinghotel.vn")
        };
        foreach (var role in roles)
        {
            claims.Add(new Claim(AbpClaimTypes.Role, role));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"));
    }

    private IDisposable ActAsRole(Guid userId, params string[] roles)
    {
        return _principalAccessor.Change(BuildPrincipal(userId, roles));
    }

    private async Task<(Hotel Hotel, RoomType RoomType, Room Room, RatePlan RatePlan)> SeedSingleRoomHotelAsync(
        string suffix,
        decimal nightlyPrice = 1_200_000m)
    {
        var hotel = new Hotel(
            Guid.NewGuid(),
            $"Lock Hotel {suffix}",
            $"LKH-{suffix}",
            "10 Tran Phu",
            "Da Nang",
            "02363888111",
            $"lock{suffix.ToLowerInvariant()}@hotel.vn",
            5,
            10,
            "Manager");
        await _hotelRepository.InsertAsync(hotel, autoSave: true);

        var roomType = new RoomType(Guid.NewGuid(), hotel.Id, $"Deluxe {suffix}", nightlyPrice);
        await _roomTypeRepository.InsertAsync(roomType, autoSave: true);

        var room = new Room(Guid.NewGuid(), hotel.Id, roomType.Id, $"P101-{suffix}", 1);
        await _roomRepository.InsertAsync(room, autoSave: true);

        var ratePlan = new RatePlan(
            Guid.NewGuid(),
            $"Standard {suffix}",
            $"STD-{suffix}",
            isRefundable: true,
            cancellationCutoffHours: 24,
            includesBreakfast: true,
            defaultPriceAdjustmentPercent: 0m,
            description: "Standard flexible rate");
        await _ratePlanRepository.InsertAsync(ratePlan, autoSave: true);

        var link = new HotelRatePlan(
            Guid.NewGuid(),
            hotel.Id,
            roomType.Id,
            ratePlan.Id,
            customBasePrice: nightlyPrice,
            isActive: true);
        await _hotelRatePlanRepository.InsertAsync(link, autoSave: true);

        return (hotel, roomType, room, ratePlan);
    }

    [Fact]
    public async Task Should_Prevent_Overbooking_When_10_Concurrent_Customers_Book_Last_Room()
    {
        var (hotel, roomType, _, ratePlan) = await SeedSingleRoomHotelAsync("RACE10", 1_000_000m);
        var checkIn = _clock.Now.Date.AddDays(5);
        var checkOut = checkIn.AddDays(2);
        var expectedTotal = 2_000_000m;

        var successes = new ConcurrentBag<Guid>();
        var failures = new ConcurrentBag<string>();

        var tasks = Enumerable.Range(0, 10).Select(i => Task.Run(async () =>
        {
            using var scope = ServiceProvider.CreateScope();
            var principalAccessor = scope.ServiceProvider.GetRequiredService<ICurrentPrincipalAccessor>();
            var bookingSvc = scope.ServiceProvider.GetRequiredService<ICustomerBookingAppService>();
            var customerId = Guid.NewGuid();

            using (principalAccessor.Change(BuildPrincipal(customerId, BookingHotelRoleConsts.Customer)))
            {
                try
                {
                    var created = await bookingSvc.CreateAsync(new CreateCustomerBookingInput
                    {
                        IdempotencyKey = Guid.NewGuid().ToString("N"),
                        HotelId = hotel.Id,
                        RoomTypeId = roomType.Id,
                        RatePlanId = ratePlan.Id,
                        CheckInDate = checkIn,
                        CheckOutDate = checkOut,
                        Adults = 2,
                        Children = 0,
                        Rooms = 1,
                        ExpectedTotalAmount = expectedTotal,
                        Booker = new BookerInfoInput
                        {
                            FullName = $"Customer {i}",
                            Email = $"cust{i}@bookinghotel.vn",
                            Phone = $"09012345{i:00}"
                        },
                        AcceptedBookingTerms = true,
                        AcceptedCancellationAndPaymentPolicy = true
                    });

                    successes.Add(created.Id);
                }
                catch (BusinessException ex)
                {
                    failures.Add(ex.Code ?? ex.Message);
                }
            }
        })).ToArray();

        await Task.WhenAll(tasks);

        // SC-001: Strictly 1 winner, 9 cleanly rejected, 0 overbooking
        successes.Count.ShouldBe(1);
        failures.Count.ShouldBe(9);
        failures.ShouldAllBe(code => code == "BookingHotel:RoomNoLongerAvailable");

        await WithUnitOfWorkAsync(async () =>
        {
            var bookingsInDb = await _bookingRepository.GetListAsync(b => b.HotelId == hotel.Id);
            bookingsInDb.Count.ShouldBe(1);
        });
    }

    [Fact]
    public async Task Should_Create_10Min_SoftHold_Block_Second_Customer_And_Reuse_On_Reload()
    {
        var (hotel, roomType, _, ratePlan) = await SeedSingleRoomHotelAsync("HOLD10", 1_000_000m);
        var checkIn = _clock.Now.Date.AddDays(6);
        var checkOut = checkIn.AddDays(2);
        var customerA = Guid.NewGuid();
        var customerB = Guid.NewGuid();

        // 1. Customer A enters checkout -> acquires 10-minute Soft Hold (Q1: A)
        CustomerBookingCheckoutContextDto ctxA1;
        using (ActAsRole(customerA, BookingHotelRoleConsts.Customer))
        {
            ctxA1 = await _customerBookingAppService.PrepareAsync(new PrepareCustomerBookingInput
            {
                HotelId = hotel.Id,
                RoomTypeId = roomType.Id,
                RatePlanId = ratePlan.Id,
                CheckInDate = checkIn,
                CheckOutDate = checkOut,
                Adults = 2,
                Rooms = 1
            });
        }

        ctxA1.IsAvailable.ShouldBeTrue();
        ctxA1.ActiveHold.ShouldNotBeNull();
        ctxA1.ActiveHold!.HoldDurationMinutes.ShouldBe(RoomInventoryHoldConsts.DefaultHoldDurationMinutes);
        ctxA1.ActiveHold.RemainingSeconds.ShouldBeGreaterThan(500);

        // 2. Customer B views hotel detail & attempts checkout -> blocked by Customer A's active hold
        using (ActAsRole(customerB, BookingHotelRoleConsts.Customer))
        {
            var detailForB = await _publicHotelAppService.GetDetailAsync(hotel.Id, new GetPublicHotelDetailInput
            {
                CheckInDate = checkIn,
                CheckOutDate = checkOut,
                Guests = 2,
                Rooms = 1
            });
            detailForB.RoomTypes.First(rt => rt.Id == roomType.Id).AvailableRoomCount.ShouldBe(0);

            var ctxB = await _customerBookingAppService.PrepareAsync(new PrepareCustomerBookingInput
            {
                HotelId = hotel.Id,
                RoomTypeId = roomType.Id,
                RatePlanId = ratePlan.Id,
                CheckInDate = checkIn,
                CheckOutDate = checkOut,
                Adults = 2,
                Rooms = 1
            });
            ctxB.IsAvailable.ShouldBeFalse();
            ctxB.ActiveHold.ShouldBeNull();
        }

        // 3. Customer A reloads (F5) -> reuses exact same HoldId & ExpiresAtUtc (does NOT block self or extend TTL)
        using (ActAsRole(customerA, BookingHotelRoleConsts.Customer))
        {
            var ctxA2 = await _customerBookingAppService.PrepareAsync(new PrepareCustomerBookingInput
            {
                HotelId = hotel.Id,
                RoomTypeId = roomType.Id,
                RatePlanId = ratePlan.Id,
                CheckInDate = checkIn,
                CheckOutDate = checkOut,
                Adults = 2,
                Rooms = 1,
                ExistingHoldId = ctxA1.ActiveHold.HoldId
            });

            ctxA2.IsAvailable.ShouldBeTrue();
            ctxA2.ActiveHold.ShouldNotBeNull();
            ctxA2.ActiveHold!.HoldId.ShouldBe(ctxA1.ActiveHold.HoldId);
            ctxA2.ActiveHold.ExpiresAtUtc.ShouldBe(ctxA1.ActiveHold.ExpiresAtUtc);

            // 4. Customer A releases hold explicitly -> Customer B immediately sees 1 available room again
            await _customerBookingAppService.ReleaseHoldAsync(new ReleaseRoomHoldInput
            {
                HoldId = ctxA1.ActiveHold.HoldId,
                Reason = "CustomerLeftCheckout"
            });
        }

        using (ActAsRole(customerB, BookingHotelRoleConsts.Customer))
        {
            var detailForBAfterRelease = await _publicHotelAppService.GetDetailAsync(hotel.Id, new GetPublicHotelDetailInput
            {
                CheckInDate = checkIn,
                CheckOutDate = checkOut,
                Guests = 2,
                Rooms = 1
            });
            detailForBAfterRelease.RoomTypes.First(rt => rt.Id == roomType.Id).AvailableRoomCount.ShouldBe(1);
        }
    }

    [Fact]
    public async Task Should_Enforce_Max_1_Hold_Per_Customer_And_Preserve_Hold_When_DateChange_Unavailable()
    {
        var (hotelA, roomTypeA, _, ratePlanA) = await SeedSingleRoomHotelAsync("MAX1A", 1_000_000m);
        var (hotelB, roomTypeB, _, ratePlanB) = await SeedSingleRoomHotelAsync("MAX1B", 1_200_000m);
        var checkIn1 = _clock.Now.Date.AddDays(10);
        var checkOut1 = checkIn1.AddDays(2);
        var checkIn2 = checkIn1.AddDays(5);
        var checkOut2 = checkIn2.AddDays(2);
        var customerA = Guid.NewGuid();
        var customerB = Guid.NewGuid();

        // Customer B holds checkIn2..checkOut2 at Hotel A so those dates are unavailable for Customer A's date change
        using (ActAsRole(customerB, BookingHotelRoleConsts.Customer))
        {
            var bHold = await _customerBookingAppService.PrepareAsync(new PrepareCustomerBookingInput
            {
                HotelId = hotelA.Id,
                RoomTypeId = roomTypeA.Id,
                RatePlanId = ratePlanA.Id,
                CheckInDate = checkIn2,
                CheckOutDate = checkOut2,
                Adults = 2,
                Rooms = 1
            });
            bHold.IsAvailable.ShouldBeTrue();
        }

        using (ActAsRole(customerA, BookingHotelRoleConsts.Customer))
        {
            // Customer A acquires Hold 1 at Hotel A (checkIn1..checkOut1)
            var hold1 = await _customerBookingAppService.PrepareAsync(new PrepareCustomerBookingInput
            {
                HotelId = hotelA.Id,
                RoomTypeId = roomTypeA.Id,
                RatePlanId = ratePlanA.Id,
                CheckInDate = checkIn1,
                CheckOutDate = checkOut1,
                Adults = 2,
                Rooms = 1
            });
            hold1.ActiveHold.ShouldNotBeNull();

            // FR-007: Customer A tries changing dates to sold-out checkIn2..checkOut2 with PreserveExistingHoldOnFailure=true
            var failedDateChange = await _customerBookingAppService.PrepareAsync(new PrepareCustomerBookingInput
            {
                HotelId = hotelA.Id,
                RoomTypeId = roomTypeA.Id,
                RatePlanId = ratePlanA.Id,
                CheckInDate = checkIn2,
                CheckOutDate = checkOut2,
                Adults = 2,
                Rooms = 1,
                ExistingHoldId = hold1.ActiveHold!.HoldId,
                PreserveExistingHoldOnFailure = true
            });
            failedDateChange.IsAvailable.ShouldBeFalse();
            failedDateChange.ActiveHold.ShouldNotBeNull();
            failedDateChange.ActiveHold!.HoldId.ShouldBe(hold1.ActiveHold.HoldId);

            // Q2: A — Customer A opens checkout for Hotel B -> Hold 1 at Hotel A is automatically Released
            var hold2 = await _customerBookingAppService.PrepareAsync(new PrepareCustomerBookingInput
            {
                HotelId = hotelB.Id,
                RoomTypeId = roomTypeB.Id,
                RatePlanId = ratePlanB.Id,
                CheckInDate = checkIn1,
                CheckOutDate = checkOut1,
                Adults = 2,
                Rooms = 1
            });
            hold2.IsAvailable.ShouldBeTrue();
            hold2.ActiveHold.ShouldNotBeNull();
            hold2.ActiveHold!.HotelId.ShouldBe(hotelB.Id);

            await WithUnitOfWorkAsync(async () =>
            {
                var oldHold = await _holdRepository.GetAsync(hold1.ActiveHold.HoldId);
                oldHold.Status.ShouldBe(RoomInventoryHoldStatus.Released);

                var activeHoldsOfA = await _holdRepository.GetListAsync(h =>
                    h.UserId == customerA && h.Status == RoomInventoryHoldStatus.Active);
                activeHoldsOfA.Count.ShouldBe(1);
                activeHoldsOfA[0].Id.ShouldBe(hold2.ActiveHold.HoldId);
            });
        }
    }

    [Fact]
    public async Task Should_Convert_Hold_Atomically_Handle_Idempotency_And_Reject_Expired_Hold()
    {
        var (hotel, roomType, _, ratePlan) = await SeedSingleRoomHotelAsync("CONV", 1_000_000m);
        var checkIn = _clock.Now.Date.AddDays(12);
        var checkOut = checkIn.AddDays(2);
        var customerA = Guid.NewGuid();
        var customerB = Guid.NewGuid();

        using (ActAsRole(customerA, BookingHotelRoleConsts.Customer))
        {
            var prepared = await _customerBookingAppService.PrepareAsync(new PrepareCustomerBookingInput
            {
                HotelId = hotel.Id,
                RoomTypeId = roomType.Id,
                RatePlanId = ratePlan.Id,
                CheckInDate = checkIn,
                CheckOutDate = checkOut,
                Adults = 2,
                Rooms = 1
            });
            prepared.ActiveHold.ShouldNotBeNull();
            var holdId = prepared.ActiveHold!.HoldId;
            var idemKey = Guid.NewGuid().ToString("N");

            var input = new CreateCustomerBookingInput
            {
                IdempotencyKey = idemKey,
                HoldId = holdId,
                HotelId = hotel.Id,
                RoomTypeId = roomType.Id,
                RatePlanId = ratePlan.Id,
                CheckInDate = checkIn,
                CheckOutDate = checkOut,
                Adults = 2,
                Rooms = 1,
                ExpectedTotalAmount = 2_000_000m,
                Booker = new BookerInfoInput
                {
                    FullName = "Customer Convert",
                    Email = "convert@bookinghotel.vn",
                    Phone = "0909888777"
                },
                AcceptedBookingTerms = true,
                AcceptedCancellationAndPaymentPolicy = true
            };

            var booking = await _customerBookingAppService.CreateAsync(input);

            // F4: Retrying with same IdempotencyKey after Hold converted must return existing booking (NOT RoomHoldExpired!)
            var retried = await _customerBookingAppService.CreateAsync(input);
            retried.Id.ShouldBe(booking.Id);

            await WithUnitOfWorkAsync(async () =>
            {
                var holdInDb = await _holdRepository.GetAsync(holdId);
                holdInDb.Status.ShouldBe(RoomInventoryHoldStatus.Converted);
                holdInDb.ConvertedBookingId.ShouldBe(booking.Id);
            });
        }

        // Expired Hold test + Background Worker expiration
        var checkInNext = checkOut.AddDays(2);
        var checkOutNext = checkInNext.AddDays(1);
        Guid expiredHoldId;
        using (ActAsRole(customerB, BookingHotelRoleConsts.Customer))
        {
            var prepB = await _customerBookingAppService.PrepareAsync(new PrepareCustomerBookingInput
            {
                HotelId = hotel.Id,
                RoomTypeId = roomType.Id,
                RatePlanId = ratePlan.Id,
                CheckInDate = checkInNext,
                CheckOutDate = checkOutNext,
                Adults = 2,
                Rooms = 1
            });
            expiredHoldId = prepB.ActiveHold!.HoldId;

            // Force hold expiry in DB
            await WithUnitOfWorkAsync(async () =>
            {
                var h = await _holdRepository.GetAsync(expiredHoldId);
                h.ExpiresAtUtc = DateTime.UtcNow.AddMinutes(-1);
                await _holdRepository.UpdateAsync(h, autoSave: true);
            });

            // Submitting with expired HoldId must fail cleanly with BookingHotel:RoomHoldExpired
            var ex = await Should.ThrowAsync<BusinessException>(() =>
                _customerBookingAppService.CreateAsync(new CreateCustomerBookingInput
                {
                    IdempotencyKey = Guid.NewGuid().ToString("N"),
                    HoldId = expiredHoldId,
                    HotelId = hotel.Id,
                    RoomTypeId = roomType.Id,
                    RatePlanId = ratePlan.Id,
                    CheckInDate = checkInNext,
                    CheckOutDate = checkOutNext,
                    Adults = 2,
                    Rooms = 1,
                    ExpectedTotalAmount = 1_000_000m,
                    Booker = new BookerInfoInput
                    {
                        FullName = "Customer Expired",
                        Email = "expired@bookinghotel.vn",
                        Phone = "0909000111"
                    },
                    AcceptedBookingTerms = true,
                    AcceptedCancellationAndPaymentPolicy = true
                }));
            ex.Code.ShouldBe("BookingHotel:RoomHoldExpired");
        }

        // Background Worker marks overdue hold Expired
        var worker = new RoomInventoryHoldExpirationWorker(
            ServiceProvider,
            GetRequiredService<IConfiguration>(),
            NullLogger<RoomInventoryHoldExpirationWorker>.Instance);
        var expiredCount = await worker.ExpireOverdueHoldsAsync();
        expiredCount.ShouldBeGreaterThanOrEqualTo(1);

        await WithUnitOfWorkAsync(async () =>
        {
            var holdInDb = await _holdRepository.GetAsync(expiredHoldId);
            holdInDb.Status.ShouldBe(RoomInventoryHoldStatus.Expired);
        });
    }

    [Fact]
    public async Task Should_Prevent_Double_Physical_Room_Assignment_Under_Concurrent_Frontdesk_Requests()
    {
        var (hotel, roomType, room101, _) = await SeedSingleRoomHotelAsync("FDLOCK", 1_000_000m);
        var room102 = new Room(Guid.NewGuid(), hotel.Id, roomType.Id, "P102-FDLOCK", 1);
        await _roomRepository.InsertAsync(room102, autoSave: true);

        var receptionist1 = Guid.NewGuid();
        var receptionist2 = Guid.NewGuid();
        await _userHotelAssignmentRepository.InsertAsync(
            new UserHotelAssignment(Guid.NewGuid(), receptionist1, hotel.Id, hotel.TenantId, isPrimary: true, isActive: true),
            autoSave: true);
        await _userHotelAssignmentRepository.InsertAsync(
            new UserHotelAssignment(Guid.NewGuid(), receptionist2, hotel.Id, hotel.TenantId, isPrimary: true, isActive: true),
            autoSave: true);

        var checkIn = _clock.Now.Date.AddDays(8);
        var checkOut = checkIn.AddDays(2);

        var booking1 = new Booking(
            Guid.NewGuid(),
            hotel.Id,
            "BH-FDLOCK-01",
            "Guest One",
            "0901000001",
            "guest1@bookinghotel.vn",
            checkIn,
            checkOut,
            2_000_000m,
            0m,
            BookingStatus.Confirmed,
            PaymentStatus.Paid,
            RoomAssignmentStatus.Unassigned,
            isDirectBooking: false,
            guestIdentityNumberMasked: null,
            specialRequests: null,
            guestId: Guid.NewGuid(),
            tenantId: hotel.TenantId,
            roomTypeId: roomType.Id);
        var booking2 = new Booking(
            Guid.NewGuid(),
            hotel.Id,
            "BH-FDLOCK-02",
            "Guest Two",
            "0901000002",
            "guest2@bookinghotel.vn",
            checkIn,
            checkOut,
            2_000_000m,
            0m,
            BookingStatus.Confirmed,
            PaymentStatus.Paid,
            RoomAssignmentStatus.Unassigned,
            isDirectBooking: false,
            guestIdentityNumberMasked: null,
            specialRequests: null,
            guestId: Guid.NewGuid(),
            tenantId: hotel.TenantId,
            roomTypeId: roomType.Id);
        await _bookingRepository.InsertAsync(booking1, autoSave: true);
        await _bookingRepository.InsertAsync(booking2, autoSave: true);

        var assignedBookings = new ConcurrentBag<Guid>();
        var conflictErrors = new ConcurrentBag<string>();

        var attempts = new[]
        {
            (ReceptionistId: receptionist1, BookingId: booking1.Id),
            (ReceptionistId: receptionist2, BookingId: booking2.Id)
        };

        var tasks = attempts.Select(a => Task.Run(async () =>
        {
            using var scope = ServiceProvider.CreateScope();
            var principalAccessor = scope.ServiceProvider.GetRequiredService<ICurrentPrincipalAccessor>();
            var fdSvc = scope.ServiceProvider.GetRequiredService<IFrontdeskReservationAppService>();

            using (principalAccessor.Change(BuildPrincipal(a.ReceptionistId, BookingHotelRoleConsts.Receptionist)))
            {
                try
                {
                    await fdSvc.AssignRoomsAsync(a.BookingId, new AssignFrontdeskRoomsDto
                    {
                        HotelId = hotel.Id,
                        RoomIds = new List<Guid> { room101.Id }
                    });
                    assignedBookings.Add(a.BookingId);
                }
                catch (BusinessException ex)
                {
                    conflictErrors.Add(ex.Code ?? ex.Message);
                }
            }
        })).ToArray();

        await Task.WhenAll(tasks);

        // SC-002: Strictly 1 receptionist wins physical room P101; 0 double active assignments
        assignedBookings.Count.ShouldBe(1);
        conflictErrors.Count.ShouldBe(1);

        await WithUnitOfWorkAsync(async () =>
        {
            var activeAssignsForRoom101 = await _roomAssignmentRepository.GetListAsync(a =>
                a.RoomId == room101.Id && a.IsActive);
            activeAssignsForRoom101.Count.ShouldBe(1);
            activeAssignsForRoom101[0].BookingId.ShouldBe(assignedBookings.Single());
        });
    }

    [Fact]
    public async Task Should_Subtract_Remaining_Unassigned_Rooms_For_PartiallyAssigned_MultiRoom_Booking()
    {
        var (hotel, roomType, room1, _) = await SeedSingleRoomHotelAsync("PARTIAL", 1_000_000m);
        var room2 = new Room(Guid.NewGuid(), hotel.Id, roomType.Id, "P102-PARTIAL", 1);
        var room3 = new Room(Guid.NewGuid(), hotel.Id, roomType.Id, "P103-PARTIAL", 1);
        var room4 = new Room(Guid.NewGuid(), hotel.Id, roomType.Id, "P104-PARTIAL", 1);
        await _roomRepository.InsertAsync(room2, autoSave: true);
        await _roomRepository.InsertAsync(room3, autoSave: true);
        await _roomRepository.InsertAsync(room4, autoSave: true);

        var checkIn = _clock.Now.Date.AddDays(15);
        var checkOut = checkIn.AddDays(2);

        // Booking yêu cầu 3 phòng nhưng Lễ tân mới gán dở 1 phòng (room1) -> phải trừ đủ 3 phòng (còn đúng 1 phòng trống trong tổng 4 phòng)
        var multiRoomBooking = new Booking(
            Guid.NewGuid(),
            hotel.Id,
            "BH-PARTIAL-01",
            "Group Booker",
            "0903333444",
            "group@bookinghotel.vn",
            checkIn,
            checkOut,
            6_000_000m,
            0m,
            BookingStatus.Confirmed,
            PaymentStatus.Paid,
            RoomAssignmentStatus.PartiallyAssigned,
            isDirectBooking: false,
            guestIdentityNumberMasked: null,
            specialRequests: null,
            guestId: Guid.NewGuid(),
            tenantId: hotel.TenantId,
            roomTypeId: roomType.Id)
        {
            RoomsCount = 3
        };
        await _bookingRepository.InsertAsync(multiRoomBooking, autoSave: true);

        var partialAssignment = new RoomAssignment(
            Guid.NewGuid(),
            multiRoomBooking.Id,
            room1.Id,
            roomType.Id,
            checkIn,
            checkOut,
            isActive: true,
            tenantId: hotel.TenantId);
        await _roomAssignmentRepository.InsertAsync(partialAssignment, autoSave: true);

        var detail = await _publicHotelAppService.GetDetailAsync(hotel.Id, new GetPublicHotelDetailInput
        {
            CheckInDate = checkIn,
            CheckOutDate = checkOut,
            Guests = 2,
            Rooms = 1
        });

        detail.RoomTypes.First(rt => rt.Id == roomType.Id).AvailableRoomCount.ShouldBe(1);
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using BookingHotel.PublicHotels;
using Volo.Abp;
using Volo.Abp.Domain.Services;

namespace BookingHotel.Bookings;

public sealed class ResolvedRoomGuestData
{
    public int RoomIndex { get; init; }
    public string GuestFullName { get; init; } = string.Empty;
    public string? GuestNationality { get; init; }
    public string? GuestContactInfo { get; init; }
    public bool IsSameAsBooker { get; init; }
}

public sealed class RoomGuestDeclaration
{
    public int RoomIndex { get; init; }
    public string? GuestFullName { get; init; }
    public string? GuestNationality { get; init; }
    public string? GuestContactInfo { get; init; }
    public bool IsSameAsBooker { get; init; }
}

public sealed class SpecialRequestOptions
{
    public bool ExtraBed { get; init; }
    public bool NonSmokingRoom { get; init; }
    public bool EarlyCheckIn { get; init; }
    public string? EstimatedArrivalTime { get; init; }
    public string? Notes { get; init; }
}

public class CustomerBookingDomainService : DomainService
{
    public const decimal DefaultDepositPercent = 0.30m;
    public const decimal RoundingUnitVnd = 1000m;

    public BookingPaymentPolicy ResolvePaymentPolicy(PublicRatePaymentPolicy quotePolicy)
    {
        return quotePolicy switch
        {
            PublicRatePaymentPolicy.PrepayBeforeCheckIn => BookingPaymentPolicy.PayOnline,
            _ => BookingPaymentPolicy.PayAtHotel
        };
    }

    public BookingStatus DetermineInitialBookingStatus(BookingPaymentPolicy paymentPolicy)
    {
        return paymentPolicy == BookingPaymentPolicy.PayAtHotel
            ? BookingStatus.PendingConfirmation
            : BookingStatus.PendingPayment;
    }

    public decimal CalculateExpectedPaymentAmount(decimal totalAmount, BookingPaymentPolicy paymentPolicy)
    {
        if (totalAmount <= 0m)
        {
            return 0m;
        }

        return paymentPolicy switch
        {
            BookingPaymentPolicy.PayDeposit =>
                Math.Round((totalAmount * DefaultDepositPercent) / RoundingUnitVnd, 0, MidpointRounding.AwayFromZero) * RoundingUnitVnd,
            _ => totalAmount
        };
    }

    public List<ResolvedRoomGuestData> ResolveAndValidateRoomGuests(
        int roomsCount,
        string bookerFullName,
        string? bookerCountry,
        string? bookerPhone,
        bool isBookingForSomeoneElse,
        IReadOnlyList<RoomGuestDeclaration>? declaredGuests)
    {
        var safeRooms = Math.Clamp(roomsCount, 1, 10);
        var trimmedBooker = (bookerFullName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(trimmedBooker))
        {
            throw new BusinessException("BookingHotel:BookerNameRequired");
        }

        var declaredByRoom = (declaredGuests ?? Array.Empty<RoomGuestDeclaration>())
            .Where(g => g.RoomIndex >= 1 && g.RoomIndex <= safeRooms)
            .GroupBy(g => g.RoomIndex)
            .ToDictionary(g => g.Key, g => g.First());

        // Room 1 determines primary staying guest
        declaredByRoom.TryGetValue(1, out var room1Input);
        string primaryGuestName;
        string? primaryGuestNationality;
        string? primaryGuestContact;
        bool room1SameAsBooker;

        if (isBookingForSomeoneElse)
        {
            primaryGuestName = (room1Input?.GuestFullName ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(primaryGuestName))
            {
                throw new BusinessException("BookingHotel:PrimaryGuestNameRequired");
            }

            primaryGuestNationality = NormalizeOptional(room1Input?.GuestNationality);
            primaryGuestContact = NormalizeOptional(room1Input?.GuestContactInfo);
            room1SameAsBooker = false;
        }
        else
        {
            var customRoom1Name = (room1Input?.GuestFullName ?? string.Empty).Trim();
            if (!string.IsNullOrWhiteSpace(customRoom1Name) &&
                !string.Equals(customRoom1Name, trimmedBooker, StringComparison.OrdinalIgnoreCase))
            {
                primaryGuestName = customRoom1Name;
                primaryGuestNationality = NormalizeOptional(room1Input?.GuestNationality) ?? NormalizeOptional(bookerCountry);
                primaryGuestContact = NormalizeOptional(room1Input?.GuestContactInfo) ?? NormalizeOptional(bookerPhone);
                room1SameAsBooker = false;
            }
            else
            {
                primaryGuestName = trimmedBooker;
                primaryGuestNationality = NormalizeOptional(room1Input?.GuestNationality) ?? NormalizeOptional(bookerCountry);
                primaryGuestContact = NormalizeOptional(room1Input?.GuestContactInfo) ?? NormalizeOptional(bookerPhone);
                room1SameAsBooker = true;
            }
        }

        var result = new List<ResolvedRoomGuestData>(safeRooms)
        {
            new()
            {
                RoomIndex = 1,
                GuestFullName = primaryGuestName,
                GuestNationality = primaryGuestNationality,
                GuestContactInfo = primaryGuestContact,
                IsSameAsBooker = room1SameAsBooker
            }
        };

        // Rooms 2..N: optional custom guest name; default to primary guest (or booker) when left blank
        for (var roomIdx = 2; roomIdx <= safeRooms; roomIdx++)
        {
            declaredByRoom.TryGetValue(roomIdx, out var input);
            var customName = (input?.GuestFullName ?? string.Empty).Trim();

            if (!string.IsNullOrWhiteSpace(customName))
            {
                var sameAsBooker = !isBookingForSomeoneElse &&
                                   string.Equals(customName, trimmedBooker, StringComparison.OrdinalIgnoreCase);
                result.Add(new ResolvedRoomGuestData
                {
                    RoomIndex = roomIdx,
                    GuestFullName = customName,
                    GuestNationality = NormalizeOptional(input?.GuestNationality),
                    GuestContactInfo = NormalizeOptional(input?.GuestContactInfo),
                    IsSameAsBooker = sameAsBooker
                });
            }
            else
            {
                result.Add(new ResolvedRoomGuestData
                {
                    RoomIndex = roomIdx,
                    GuestFullName = primaryGuestName,
                    GuestNationality = primaryGuestNationality,
                    GuestContactInfo = primaryGuestContact,
                    IsSameAsBooker = room1SameAsBooker
                });
            }
        }

        return result;
    }

    public string? FormatSpecialRequestsSummary(SpecialRequestOptions? options)
    {
        if (options == null)
        {
            return null;
        }

        var parts = new List<string>();
        if (options.ExtraBed)
        {
            parts.Add("Extra Bed");
        }

        if (options.NonSmokingRoom)
        {
            parts.Add("Non-smoking Room");
        }

        if (options.EarlyCheckIn)
        {
            parts.Add("Early Check-in");
        }

        var eta = NormalizeOptional(options.EstimatedArrivalTime);
        if (eta != null)
        {
            parts.Add($"ETA: {eta}");
        }

        var notes = NormalizeOptional(options.Notes);
        if (notes != null)
        {
            parts.Add(notes);
        }

        if (parts.Count == 0)
        {
            return null;
        }

        var combined = string.Join(" | ", parts);
        return combined.Length > 2000 ? combined.Substring(0, 2000) : combined;
    }

    public bool CanCustomerCancel(Booking booking, DateTime hotelToday)
    {
        if (booking == null)
        {
            return false;
        }

        var statusEligible = booking.BookingStatus is
            BookingStatus.PendingConfirmation or
            BookingStatus.PendingPayment or
            BookingStatus.Confirmed;

        if (!statusEligible)
        {
            return false;
        }

        return booking.CheckInDate.Date >= hotelToday.Date;
    }

    public string ValidateCustomerCancel(Booking booking, DateTime hotelToday, string? reason)
    {
        Check.NotNull(booking, nameof(booking));

        var statusEligible = booking.BookingStatus is
            BookingStatus.PendingConfirmation or
            BookingStatus.PendingPayment or
            BookingStatus.Confirmed;

        if (!statusEligible)
        {
            throw new BusinessException("BookingHotel:CustomerCancelNotAllowed");
        }

        if (booking.CheckInDate.Date < hotelToday.Date)
        {
            throw new BusinessException("BookingHotel:CustomerCancelPastCheckIn")
                .WithData("CheckInDate", booking.CheckInDate.ToString("dd/MM/yyyy"));
        }

        var trimmed = (reason ?? string.Empty).Trim();
        if (trimmed.Length < 3)
        {
            throw new BusinessException("BookingHotel:CustomerCancelReasonRequired");
        }

        return trimmed.Length > 500 ? trimmed.Substring(0, 500) : trimmed;
    }

    public static CancellationRefundEvaluation EvaluateCancellationRefund(
        Booking booking,
        bool isRefundable,
        int cancellationCutoffHours,
        TimeSpan standardCheckInTime,
        DateTime hotelNow,
        decimal totalPaidAmount)
    {
        Check.NotNull(booking, nameof(booking));

        var paid = Math.Max(0m, totalPaidAmount);
        var normalizedCutoff = Math.Max(0, cancellationCutoffHours);
        var normalizedCheckInTime = standardCheckInTime < TimeSpan.Zero || standardCheckInTime >= TimeSpan.FromDays(1)
            ? new TimeSpan(14, 0, 0)
            : standardCheckInTime;

        var freeCancellationDeadline = booking.CheckInDate.Date
            .Add(normalizedCheckInTime)
            .AddHours(-normalizedCutoff);

        if (paid <= 0m)
        {
            return new CancellationRefundEvaluation(
                PolicyOutcome: CancellationPolicyOutcomeFreeUnpaid,
                RefundDueAmount: 0m,
                IsWithinFreeCancellationWindow: isRefundable && hotelNow <= freeCancellationDeadline,
                FreeCancellationDeadline: freeCancellationDeadline);
        }

        if (!isRefundable)
        {
            return new CancellationRefundEvaluation(
                PolicyOutcome: CancellationPolicyOutcomeNonRefundable,
                RefundDueAmount: 0m,
                IsWithinFreeCancellationWindow: false,
                FreeCancellationDeadline: freeCancellationDeadline);
        }

        if (hotelNow <= freeCancellationDeadline)
        {
            return new CancellationRefundEvaluation(
                PolicyOutcome: CancellationPolicyOutcomeRefundable,
                RefundDueAmount: paid,
                IsWithinFreeCancellationWindow: true,
                FreeCancellationDeadline: freeCancellationDeadline);
        }

        return new CancellationRefundEvaluation(
            PolicyOutcome: CancellationPolicyOutcomePastCutoff,
            RefundDueAmount: 0m,
            IsWithinFreeCancellationWindow: false,
            FreeCancellationDeadline: freeCancellationDeadline);
    }

    public const string CancellationPolicyOutcomeFreeUnpaid = "FreeUnpaid";
    public const string CancellationPolicyOutcomeRefundable = "Refundable";
    public const string CancellationPolicyOutcomePastCutoff = "PastCutoff";
    public const string CancellationPolicyOutcomeNonRefundable = "NonRefundable";

    public string GenerateBookingCode(DateTime nowUtc)
    {
        var randomSuffix = Guid.NewGuid().ToString("N").Substring(0, 6).ToUpperInvariant();
        return $"BH-{nowUtc:yyyyMMdd}-{randomSuffix}";
    }

    private static string? NormalizeOptional(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrWhiteSpace(trimmed) ? null : trimmed;
    }
}

public sealed record CancellationRefundEvaluation(
    string PolicyOutcome,
    decimal RefundDueAmount,
    bool IsWithinFreeCancellationWindow,
    DateTime FreeCancellationDeadline);

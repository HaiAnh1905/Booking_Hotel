using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using BookingHotel.Bookings;
using BookingHotel.Hotels;
using BookingHotel.Payments;
using BookingHotel.Permissions;
using BookingHotel.Rooms;
using BookingHotel.TenantReports.Dtos;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Application.Services;
using Volo.Abp.Content;
using Volo.Abp.Domain.Repositories;

namespace BookingHotel.TenantReports;

[RemoteService(IsEnabled = false)]
[Authorize]
public class TenantReportAppService : ApplicationService, ITenantReportAppService
{
    private readonly IRepository<Hotel, Guid> _hotelRepository;
    private readonly IRepository<Room, Guid> _roomRepository;
    private readonly IRepository<Booking, Guid> _bookingRepository;
    private readonly IRepository<PaymentTransaction, Guid> _paymentTransactionRepository;

    public TenantReportAppService(
        IRepository<Hotel, Guid> hotelRepository,
        IRepository<Room, Guid> roomRepository,
        IRepository<Booking, Guid> bookingRepository,
        IRepository<PaymentTransaction, Guid> paymentTransactionRepository)
    {
        _hotelRepository = hotelRepository;
        _roomRepository = roomRepository;
        _bookingRepository = bookingRepository;
        _paymentTransactionRepository = paymentTransactionRepository;
    }

    [Authorize(BookingHotelPermissions.Reports.Consolidated)]
    public async Task<RevenueReportDto> GetRevenueReportAsync(GetTenantReportInput input)
    {
        var startDate = (input.StartDate ?? Clock.Now.Date.AddDays(-30)).Date;
        var endDate = (input.EndDate ?? Clock.Now.Date).Date;
        if (endDate < startDate)
        {
            endDate = startDate;
        }

        var bookings = await _bookingRepository.GetListAsync(b =>
            (!input.HotelId.HasValue || b.HotelId == input.HotelId.Value) &&
            b.CheckInDate < endDate.AddDays(1) &&
            b.CheckOutDate > startDate);

        var validBookings = bookings.Where(b =>
            b.BookingStatus == BookingStatus.Confirmed ||
            b.BookingStatus == BookingStatus.CheckedIn ||
            b.BookingStatus == BookingStatus.Completed).ToList();

        var transactions = await _paymentTransactionRepository.GetListAsync(t =>
            (!input.HotelId.HasValue || t.HotelId == input.HotelId.Value) &&
            t.Status == PaymentTransactionStatus.Refunded);

        var periodRefundTxs = transactions.Where(t =>
        {
            var txDate = (t.PaidAt ?? t.CreationTime).Date;
            return txDate >= startDate && txDate <= endDate;
        }).ToList();

        var groupBy = (input.GroupBy ?? "Day").Trim();

        DateTime GetBucketDate(DateTime date)
        {
            if (string.Equals(groupBy, "Month", StringComparison.OrdinalIgnoreCase))
            {
                return new DateTime(date.Year, date.Month, 1);
            }

            if (string.Equals(groupBy, "Week", StringComparison.OrdinalIgnoreCase))
            {
                var diff = (7 + (date.DayOfWeek - DayOfWeek.Monday)) % 7;
                return date.Date.AddDays(-diff);
            }

            return date.Date;
        }

        string FormatBucketLabel(DateTime bucketDate)
        {
            if (string.Equals(groupBy, "Month", StringComparison.OrdinalIgnoreCase))
            {
                return bucketDate.ToString("MM/yyyy", CultureInfo.InvariantCulture);
            }

            if (string.Equals(groupBy, "Week", StringComparison.OrdinalIgnoreCase))
            {
                return $"{bucketDate:dd/MM} - {bucketDate.AddDays(6):dd/MM}";
            }

            return bucketDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        }

        var bookingBuckets = validBookings
            .GroupBy(b => GetBucketDate(b.CheckInDate.Date))
            .ToDictionary(g => g.Key, g => g.ToList());

        var refundBuckets = periodRefundTxs
            .GroupBy(t => GetBucketDate((t.PaidAt ?? t.CreationTime).Date))
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Amount));

        var allBuckets = bookingBuckets.Keys
            .Union(refundBuckets.Keys)
            .OrderBy(d => d)
            .ToList();

        var items = new List<RevenueReportItemDto>();
        foreach (var bucket in allBuckets)
        {
            var bucketBookings = bookingBuckets.TryGetValue(bucket, out var list) ? list : new List<Booking>();
            var roomRevenue = bucketBookings.Sum(b => b.TotalAmount);
            var refundAmount = refundBuckets.TryGetValue(bucket, out var rAmt) ? rAmt : 0m;
            var netRevenue = Math.Max(0m, roomRevenue - refundAmount);

            items.Add(new RevenueReportItemDto
            {
                Date = bucket,
                PeriodLabel = FormatBucketLabel(bucket),
                RoomRevenue = roomRevenue,
                ServiceRevenue = 0m,
                RefundAmount = refundAmount,
                NetRevenue = netRevenue,
                CompletedBookingsCount = bucketBookings.Count
            });
        }

        var totalRoomRevenue = items.Sum(i => i.RoomRevenue);
        var totalServiceRevenue = items.Sum(i => i.ServiceRevenue);
        var totalRefundAmount = items.Sum(i => i.RefundAmount);
        var totalNetRevenue = Math.Max(0m, totalRoomRevenue + totalServiceRevenue - totalRefundAmount);

        return new RevenueReportDto
        {
            TotalNetRevenue = totalNetRevenue,
            TotalRoomRevenue = totalRoomRevenue,
            TotalServiceRevenue = totalServiceRevenue,
            TotalRefundAmount = totalRefundAmount,
            TotalBookingsCount = validBookings.Count,
            Items = items
        };
    }

    [Authorize(BookingHotelPermissions.Reports.Consolidated)]
    public async Task<HotelPerformanceReportDto> GetHotelPerformanceReportAsync(GetTenantReportInput input)
    {
        var startDate = (input.StartDate ?? Clock.Now.Date.AddDays(-30)).Date;
        var endDate = (input.EndDate ?? Clock.Now.Date).Date;
        if (endDate < startDate)
        {
            endDate = startDate;
        }

        var totalDays = Math.Max(1, (endDate - startDate).Days + 1);

        var hotels = await _hotelRepository.GetListAsync(h => !input.HotelId.HasValue || h.Id == input.HotelId.Value);
        var rooms = await _roomRepository.GetListAsync(r => !input.HotelId.HasValue || r.HotelId == input.HotelId.Value);
        var bookings = await _bookingRepository.GetListAsync(b =>
            (!input.HotelId.HasValue || b.HotelId == input.HotelId.Value) &&
            b.CheckInDate < endDate.AddDays(1) &&
            b.CheckOutDate > startDate);

        var roomsByHotel = rooms.GroupBy(r => r.HotelId).ToDictionary(g => g.Key, g => g.ToList());
        var bookingsByHotel = bookings.GroupBy(b => b.HotelId).ToDictionary(g => g.Key, g => g.ToList());

        var items = new List<HotelPerformanceItemDto>();
        var totalAvailableNights = 0;
        var totalSoldNights = 0;
        var totalRevenue = 0m;

        foreach (var h in hotels)
        {
            var hotelRooms = roomsByHotel.TryGetValue(h.Id, out var rList) ? rList : new List<Room>();
            var physicalRooms = hotelRooms.Count > 0 ? hotelRooms.Count : h.RoomCount;
            var oosRooms = hotelRooms.Count(r => r.OperationalStatus == RoomOperationalStatus.OutOfService);
            var availableRoomNights = Math.Max(0, (physicalRooms - oosRooms) * totalDays);

            var hotelBookings = bookingsByHotel.TryGetValue(h.Id, out var bList) ? bList : new List<Booking>();
            var validStays = hotelBookings.Where(b =>
                b.BookingStatus == BookingStatus.Confirmed ||
                b.BookingStatus == BookingStatus.CheckedIn ||
                b.BookingStatus == BookingStatus.Completed).ToList();

            var soldRoomNights = 0;
            foreach (var b in validStays)
            {
                var stayStart = b.CheckInDate.Date < startDate ? startDate : b.CheckInDate.Date;
                var stayEnd = b.CheckOutDate.Date > endDate.AddDays(1) ? endDate.AddDays(1) : b.CheckOutDate.Date;
                var nights = Math.Max(1, (stayEnd - stayStart).Days);
                soldRoomNights += nights * Math.Max(1, b.RoomsCount);
            }

            var roomRevenue = validStays.Sum(b => b.TotalAmount);
            var occupancy = availableRoomNights > 0
                ? Math.Round(Math.Min(100.0, (double)soldRoomNights / availableRoomNights * 100.0), 1)
                : 0.0;
            var adr = soldRoomNights > 0 ? Math.Round(roomRevenue / soldRoomNights, 0) : 0m;
            var revPar = availableRoomNights > 0 ? Math.Round(roomRevenue / availableRoomNights, 0) : 0m;

            totalAvailableNights += availableRoomNights;
            totalSoldNights += soldRoomNights;
            totalRevenue += roomRevenue;

            items.Add(new HotelPerformanceItemDto
            {
                HotelId = h.Id,
                HotelName = h.Name,
                HotelCode = h.Code,
                RoomCount = physicalRooms,
                RoomRevenue = roomRevenue,
                AvailableRoomNights = availableRoomNights,
                SoldRoomNights = soldRoomNights,
                OccupancyPercent = occupancy,
                Adr = adr,
                RevPar = revPar,
                Rank = 0
            });
        }

        items = items
            .OrderByDescending(i => i.RoomRevenue)
            .ThenByDescending(i => i.OccupancyPercent)
            .ThenBy(i => i.HotelName)
            .ToList();

        for (var i = 0; i < items.Count; i++)
        {
            items[i].Rank = i + 1;
        }

        var chainOccupancy = totalAvailableNights > 0
            ? Math.Round(Math.Min(100.0, (double)totalSoldNights / totalAvailableNights * 100.0), 1)
            : 0.0;
        var chainAdr = totalSoldNights > 0 ? Math.Round(totalRevenue / totalSoldNights, 0) : 0m;
        var chainRevPar = totalAvailableNights > 0 ? Math.Round(totalRevenue / totalAvailableNights, 0) : 0m;

        return new HotelPerformanceReportDto
        {
            StartDate = startDate,
            EndDate = endDate,
            ChainAverageOccupancy = chainOccupancy,
            ChainAverageRevPar = chainRevPar,
            ChainAverageAdr = chainAdr,
            Items = items
        };
    }

    [Authorize(BookingHotelPermissions.Reports.Consolidated)]
    public async Task<IRemoteStreamContent> ExportReportAsync(string reportType, string format, GetTenantReportInput input)
    {
        var performance = await GetHotelPerformanceReportAsync(input);
        var sb = new StringBuilder();

        sb.AppendLine("Hạng,Mã cơ sở,Tên khách sạn,Quy mô phòng,Đêm phòng bán được,Công suất (%),Doanh thu phòng (VNĐ),ADR (VNĐ),RevPAR (VNĐ)");
        foreach (var item in performance.Items)
        {
            sb.AppendLine($"{item.Rank},{item.HotelCode},\"{item.HotelName}\",{item.RoomCount},{item.SoldRoomNights},{item.OccupancyPercent:0.0},{item.RoomRevenue:0},{item.Adr:0},{item.RevPar:0}");
        }

        var bytes = Encoding.UTF8.GetBytes(sb.ToString());
        var stream = new MemoryStream(bytes);

        return new RemoteStreamContent(
            stream,
            fileName: $"Report_{reportType}_{Clock.Now:yyyyMMdd_HHmm}.csv",
            contentType: "text/csv; charset=utf-8"
        );
    }
}

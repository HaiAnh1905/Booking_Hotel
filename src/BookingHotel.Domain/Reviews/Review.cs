using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace BookingHotel.Reviews;

public class Review : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public virtual Guid? TenantId { get; set; }

    public virtual Guid HotelId { get; set; }

    public virtual Guid GuestId { get; set; }

    public virtual Guid BookingId { get; set; }

    public virtual int CleanlinessScore { get; set; } = 5;

    public virtual int StaffScore { get; set; } = 5;

    public virtual int AmenitiesScore { get; set; } = 5;

    public virtual int LocationScore { get; set; } = 5;

    public virtual double OverallScore { get; set; } = 5.0;

    public virtual string Comment { get; set; } = string.Empty;

    public virtual string? PhotoUrlsJson { get; set; }

    public virtual string? OfficialReply { get; set; }

    public virtual Guid? RepliedById { get; set; }

    public virtual DateTime? RepliedAt { get; set; }

    public virtual bool IsAnonymous { get; set; }

    public virtual bool IsHidden { get; set; }

    public virtual string? HiddenReason { get; set; }

    public virtual Guid? HiddenById { get; set; }

    public virtual DateTime? HiddenAt { get; set; }

    public virtual int EditCount { get; set; }

    public virtual DateTime? LastEditedAt { get; set; }

    public virtual int ReportCount { get; set; }

    public virtual DateTime? LastReportedAt { get; set; }

    public virtual string? LastReportReason { get; set; }

    protected Review()
    {
    }

    public Review(
        Guid id,
        Guid hotelId,
        Guid guestId,
        Guid bookingId,
        int cleanlinessScore,
        int staffScore,
        int amenitiesScore,
        int locationScore,
        string comment,
        Guid? tenantId = null,
        bool isAnonymous = false,
        IEnumerable<string>? photoUrls = null)
        : base(id)
    {
        HotelId = hotelId;
        GuestId = guestId;
        BookingId = bookingId;
        CleanlinessScore = cleanlinessScore;
        StaffScore = staffScore;
        AmenitiesScore = amenitiesScore;
        LocationScore = locationScore;
        OverallScore = Math.Round((cleanlinessScore + staffScore + amenitiesScore + locationScore) / 4.0, 1);
        Comment = comment;
        TenantId = tenantId;
        IsAnonymous = isAnonymous;
        SetPhotoUrls(photoUrls);
    }

    public List<string> GetPhotoUrls()
    {
        if (string.IsNullOrWhiteSpace(PhotoUrlsJson))
        {
            return new List<string>();
        }

        try
        {
            var list = JsonSerializer.Deserialize<List<string>>(PhotoUrlsJson);
            return list?.Where(u => !string.IsNullOrWhiteSpace(u)).ToList() ?? new List<string>();
        }
        catch
        {
            return new List<string>();
        }
    }

    public void SetPhotoUrls(IEnumerable<string>? photoUrls)
    {
        var normalized = photoUrls?
            .Where(u => !string.IsNullOrWhiteSpace(u))
            .Select(u => u.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(ReviewPhotoConsts.MaxPhotos)
            .ToList();

        PhotoUrlsJson = normalized != null && normalized.Count > 0
            ? JsonSerializer.Serialize(normalized)
            : null;
    }

    public void UpdateReview(
        int cleanlinessScore,
        int staffScore,
        int amenitiesScore,
        int locationScore,
        string comment,
        bool isAnonymous,
        DateTime editedAt,
        IEnumerable<string>? photoUrls = null)
    {
        CleanlinessScore = cleanlinessScore;
        StaffScore = staffScore;
        AmenitiesScore = amenitiesScore;
        LocationScore = locationScore;
        OverallScore = Math.Round((cleanlinessScore + staffScore + amenitiesScore + locationScore) / 4.0, 1);
        Comment = comment;
        IsAnonymous = isAnonymous;
        if (photoUrls != null)
        {
            SetPhotoUrls(photoUrls);
        }
        EditCount += 1;
        LastEditedAt = editedAt;
    }

    public void RecordReport(string reason, DateTime reportedAt)
    {
        ReportCount += 1;
        LastReportedAt = reportedAt;
        LastReportReason = reason;
    }

    public void Hide(string reason, Guid hiddenById, DateTime hiddenAt)
    {
        IsHidden = true;
        HiddenReason = reason;
        HiddenById = hiddenById;
        HiddenAt = hiddenAt;
    }

    public void Unhide()
    {
        IsHidden = false;
        HiddenReason = null;
        HiddenById = null;
        HiddenAt = null;
    }
}

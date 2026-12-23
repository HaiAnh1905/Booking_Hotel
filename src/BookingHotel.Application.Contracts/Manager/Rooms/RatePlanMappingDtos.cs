using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace BookingHotel.Manager.Rooms;

public class RatePlanMappingMatrixDto
{
    public Guid HotelId { get; set; }

    public string HotelName { get; set; } = string.Empty;

    public string HotelCode { get; set; } = string.Empty;

    public int TotalPairs { get; set; }

    public int ActiveCount { get; set; }

    public int InactiveCount { get; set; }

    public int UnlinkedCount { get; set; }

    public List<RatePlanMappingRoomTypeRowDto> RoomTypes { get; set; } = new();

    public List<RatePlanMappingPlanColDto> RatePlans { get; set; } = new();

    public List<RatePlanMappingCellDto> Cells { get; set; } = new();
}

public class RatePlanMappingRoomTypeRowDto
{
    public Guid RoomTypeId { get; set; }

    public string Name { get; set; } = string.Empty;

    public decimal BasePrice { get; set; }

    public int MaxGuests { get; set; }

    public int ActiveRoomsCount { get; set; }
}

public class RatePlanMappingPlanColDto
{
    public Guid RatePlanId { get; set; }

    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public bool IsRefundable { get; set; }

    public bool IncludesBreakfast { get; set; }

    public int CancellationCutoffHours { get; set; }

    public decimal DefaultPriceAdjustmentPercent { get; set; }
}

public class RatePlanMappingCellDto
{
    public Guid? HotelRatePlanId { get; set; }

    public Guid RoomTypeId { get; set; }

    public Guid RatePlanId { get; set; }

    public bool IsLinked { get; set; }

    public bool IsActive { get; set; }

    public bool IsCustomPrice { get; set; }

    public decimal? CustomBasePrice { get; set; }

    public decimal AutoCalculatedBasePrice { get; set; }

    public decimal EffectiveBasePrice { get; set; }

    public int? MinNights { get; set; }

    public int? MaxNights { get; set; }
}

public class UpsertRatePlanMappingCellDto
{
    [Required]
    public Guid HotelId { get; set; }

    [Required]
    public Guid RoomTypeId { get; set; }

    [Required]
    public Guid RatePlanId { get; set; }

    public bool IsActive { get; set; } = true;

    public bool UseAutoPrice { get; set; } = true;

    public decimal? CustomBasePrice { get; set; }

    public int? MinNights { get; set; }

    public int? MaxNights { get; set; }
}

public class BulkUpsertRatePlanMappingsDto
{
    [Required]
    public Guid HotelId { get; set; }

    [Required]
    public List<Guid> RoomTypeIds { get; set; } = new();

    [Required]
    public List<Guid> RatePlanIds { get; set; } = new();

    public bool IsActive { get; set; } = true;

    public bool UseAutoPrice { get; set; } = true;

    public decimal? CustomBasePrice { get; set; }

    public int? MinNights { get; set; }

    public int? MaxNights { get; set; }

    /// <summary>
    /// Q2: Default false — skips already linked pairs unless Manager explicitly opts in to overwrite.
    /// </summary>
    public bool OverwriteExisting { get; set; } = false;
}

public class BulkUpsertRatePlanMappingsResultDto
{
    public int CreatedCount { get; set; }

    public int UpdatedCount { get; set; }

    public int SkippedCount { get; set; }
}

public class BulkToggleRatePlanMappingsDto
{
    [Required]
    public Guid HotelId { get; set; }

    public Guid? RoomTypeId { get; set; }

    public Guid? RatePlanId { get; set; }

    public bool IsActive { get; set; }
}

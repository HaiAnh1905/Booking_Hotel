# Data Model: 3 Trang Cơ Bản Dành Cho Khách Hàng (RM-013)

**Feature**: `013-customer-hotel-discovery` (`RM-013`)  
**Date**: 2026-11-25  
**Database Migrations Required**: **None** (100% read-only projection over existing EF Core entities & `ExtraProperties`).

---

## 1. Existing Persistence Entities Read (Cross-Tenant Read-Only)

| Entity | Table / Source | Fields Consumed | Security Exclusions (NEVER Projected) |
|--------|----------------|-----------------|---------------------------------------|
| `Hotel` | `AppHotels` | `Id`, `TenantId`, `Name`, `Code`, `Address`, `City`, `Phone`, `Email`, `StarRating`, `Status`, `StandardCheckInTime`, `StandardCheckOutTime`, `CreationTime`, `ExtraProperties` (`Description`, `AmenitiesJson`, `HouseRules`) | `ManagerName`, `SuspensionRecords`, `TenantId`, `BookingCutoffDays`, Audit fields (`CreatorId`, etc.) |
| `Tenant` | `AbpTenants` | `Id`, `IsDeleted` (used strictly to filter active tenants) | `Name`, `ConnectionStrings`, `ExtraProperties` |
| `RoomType` | `AppRoomTypes` | `Id`, `HotelId`, `Name`, `Description`, `StandardOccupancy`, `MaxOccupancy`, `BasePrice`, `SizeSquareMeters`, `AmenitiesJson` | `TenantId`, Audit fields |
| `Room` | `AppRooms` | `Id`, `HotelId`, `RoomTypeId`, `IsActive`, `OperationalStatus`, `OccupancyStatus` (used **only** for aggregate counting on Backend) | `RoomNumber`, `Floor`, `Building`, `MaintenanceReason`, `OutOfServiceReason`, `Room.Id` |
| `RoomClosure` | `AppRoomClosures` | `RoomId`, `HotelId`, `StartDate`, `EndDate`, `Status` (used **only** to exclude closed rooms from availability count) | `Reason`, `IncidentDescription`, `RecoveryConfirmedBy` |
| `RatePlan` | `AppRatePlans` | `Id`, `TenantId`, `Name`, `Code`, `Description`, `IsRefundable`, `IncludesBreakfast`, `CancellationCutoffHours`, `DefaultPriceAdjustmentPercent` | `TenantId`, Audit fields |
| `HotelRatePlan` | `AppHotelRatePlans` | `HotelId`, `RoomTypeId`, `RatePlanId`, `IsActive`, `CustomBasePrice` | `TenantId`, Audit fields |
| `RoomPriceOverride` | `AppRoomPriceOverrides` | `HotelId`, `RoomTypeId`, `RatePlanId`, `StartDate`, `EndDate`, `AdjustmentType`, `CalculatedEffectivePrice`, `IsClosedToArrival`, `IsClosedToDeparture` | `CreatorName`, `AdjustmentValue`, Audit fields |
| `Booking` | `AppBookings` | `Id`, `HotelId`, `RoomTypeId`, `CheckInDate`, `CheckOutDate`, `BookingStatus`, `RoomAssignmentStatus` (used **only** to decrement available inventory) | `BookingCode`, `GuestFullName`, `GuestPhone`, `GuestEmail`, `GuestIdentityNumberMasked`, `TotalAmount`, `FrontdeskNotes`, `ContractNotes`, etc. |
| `RoomAssignment` | `AppRoomAssignments` | `BookingId`, `RoomId`, `RoomTypeId`, `FromDate`, `ToDate`, `IsActive` (used **only** to exclude occupied physical rooms from availability count) | `BookingId`, `RoomId` |

---

## 2. Domain Value Objects & Calculation Models (`BookingHotel.Domain/PublicHotels/`)

### `NormalizedStayWindow`
- `CheckInDate: DateTime` (date-only, normalized; default = `today`)
- `CheckOutDate: DateTime` (date-only, normalized; default = `today.AddDays(1)`)
- `Nights: int` (`(CheckOutDate - CheckInDate).Days`, always `>= 1`)
- `Guests: int` (normalized, `[1..20]`, default = `2`)
- **Validation Rules**:
  - `CheckInDate < today` → throws `BusinessException("BookingHotel:PublicInvalidStayDates")`
  - `CheckOutDate <= CheckInDate` → throws `BusinessException("BookingHotel:PublicInvalidStayDates")`
  - `Nights > 60` → throws `BusinessException("BookingHotel:PublicMaxStayNightsExceeded")` (prevents DoS via huge per-night loops)
  - `Guests < 1 || Guests > 20` → throws `BusinessException("BookingHotel:PublicInvalidGuestCount")`

### `PublicRoomTypeAvailabilityResult`
- `RoomTypeId: Guid`
- `TotalActiveRoomCount: int`
- `AvailableRoomCount: int` (`>= 0`, `<= TotalActiveRoomCount`)
- `IsCapacitySufficient: bool` (`MaxOccupancy >= Guests`)

### `PublicRatePlanQuoteResult`
- `RatePlanId: Guid?` (`null` only when `IsStandardBaseRate == true`)
- `RatePlanName: string`
- `RatePlanCode: string`
- `Description: string`
- `IsStandardBaseRate: bool` (true when synthesized from `RoomType.BasePrice` because no active `HotelRatePlan` exists)
- `IsRefundable: bool`
- `IncludesBreakfast: bool`
- `CancellationCutoffHours: int`
- `AverageNightlyPrice: decimal` (`> 0`)
- `TotalStayPrice: decimal` (`> 0`)
- `Nights: int`
- `IsBlockedByCta: bool`
- `IsBlockedByCtd: bool`
- `IsAvailableForSelection: bool` (`AvailableRoomCount > 0 && IsCapacitySufficient && !IsBlockedByCta && !IsBlockedByCtd`)
- `UnavailableReason: PublicRateUnavailableReason` (enum: `None = 0`, `SoldOut = 1`, `ExceedsMaxOccupancy = 2`, `ClosedToArrival = 3`, `ClosedToDeparture = 4`, `ClosedToArrivalAndDeparture = 5`)

---

## 3. Application Contract DTOs (`BookingHotel.Application.Contracts/PublicHotels/`)

### Input DTOs
1. **`GetPublicHotelsInput`** (extends `PagedResultRequestDto`):
   - `Keyword: string?` (max 100 chars; searches `Name`, `City`, `Address`, `Code`)
   - `City: string?` (max 100 chars; case-insensitive exact match)
   - `MinStarRating: int?` (`[Range(1, 5)]`)
   - `MaxStarRating: int?` (`[Range(1, 5)]`)
   - `MinPrice: decimal?` (`[Range(0, 1_000_000_000)]`)
   - `MaxPrice: decimal?` (`[Range(0, 1_000_000_000)]`)
   - `CheckInDate: DateTime?`
   - `CheckOutDate: DateTime?`
   - `Guests: int?` (`[Range(1, 20)]`, default `2`)
   - `SortBy: PublicHotelSortBy` (`Default = 0`, `PriceAsc = 1`, `PriceDesc = 2`, `StarRatingDesc = 3`)
2. **`GetPublicHotelDetailInput`**:
   - `CheckInDate: DateTime?`
   - `CheckOutDate: DateTime?`
   - `Guests: int?` (`[Range(1, 20)]`, default `2`)

### Output DTOs
1. **`PublicHotelSummaryDto`** (used on Home Featured Hotels & Hotel Listing cards):
   - `Id: Guid`
   - `Name: string`
   - `Code: string`
   - `City: string`
   - `Address: string`
   - `StarRating: int`
   - `ShortDescription: string?` (trimmed preview of `Description`, max 180 chars)
   - `Amenities: List<string>` (top highlights for card preview)
   - `RoomTypeCount: int`
   - `AvailableRoomCount: int` (sum of available rooms across capacity-matching room types for the selected dates)
   - `StartingNightlyPrice: decimal?` (`null` when no room type has a positive price → UI renders `"Đang cập nhật giá"`)
   - `HasBookableRooms: bool` (`AvailableRoomCount > 0 && StartingNightlyPrice.HasValue`)
2. **`PublicFeaturedHotelsDto`**:
   - `Hotels: List<PublicHotelSummaryDto>` (up to `maxCount`, default 6)
   - `TotalActiveHotelsCount: int`
   - `TotalCitiesCount: int`
   - `CheckInDate: DateTime`
   - `CheckOutDate: DateTime`
   - `Nights: int`
3. **`PublicHotelListResultDto`** (extends `PagedResultDto<PublicHotelSummaryDto>`):
   - `CheckInDate: DateTime`
   - `CheckOutDate: DateTime`
   - `Nights: int`
   - `Guests: int`
   - `AvailableCities: List<string>` (distinct active hotel cities, sorted alphabetically)
4. **`PublicHotelDetailDto`**:
   - `Id: Guid`
   - `Name: string`
   - `Code: string`
   - `StarRating: int`
   - `Address: string`
   - `City: string`
   - `Phone: string`
   - `Email: string`
   - `StandardCheckInTime: string` (formatted `"HH:mm"`, e.g., `"14:00"`)
   - `StandardCheckOutTime: string` (formatted `"HH:mm"`, e.g., `"12:00"`)
   - `Description: string?`
   - `Amenities: List<string>`
   - `HouseRules: string?`
   - `CheckInDate: DateTime`
   - `CheckOutDate: DateTime`
   - `Nights: int`
   - `Guests: int`
   - `StartingNightlyPrice: decimal?`
   - `TotalAvailableRoomCount: int`
   - `RoomTypes: List<PublicRoomTypeDetailDto>`
5. **`PublicRoomTypeDetailDto`**:
   - `Id: Guid`
   - `Name: string`
   - `Description: string`
   - `SizeSquareMeters: double`
   - `StandardOccupancy: int`
   - `MaxOccupancy: int`
   - `Amenities: List<string>`
   - `TotalActiveRoomCount: int`
   - `AvailableRoomCount: int`
   - `IsCapacitySufficient: bool`
   - `StartingNightlyPrice: decimal?`
   - `RatePlans: List<PublicRatePlanQuoteDto>`
6. **`PublicRatePlanQuoteDto`**:
   - `RatePlanId: Guid?`
   - `RatePlanName: string`
   - `RatePlanCode: string`
   - `Description: string`
   - `IsStandardBaseRate: bool`
   - `IsRefundable: bool`
   - `IncludesBreakfast: bool`
   - `CancellationCutoffHours: int`
   - `AverageNightlyPrice: decimal`
   - `TotalStayPrice: decimal`
   - `Nights: int`
   - `IsBlockedByCta: bool`
   - `IsBlockedByCtd: bool`
   - `IsAvailableForSelection: bool`
   - `UnavailableReason: PublicRateUnavailableReason`

---

## 4. Shared Enums (`BookingHotel.Domain.Shared/PublicHotels/PublicHotelEnums.cs`)

```csharp
public enum PublicHotelSortBy
{
    Default = 0,
    PriceAsc = 1,
    PriceDesc = 2,
    StarRatingDesc = 3
}

public enum PublicRateUnavailableReason
{
    None = 0,
    SoldOut = 1,
    ExceedsMaxOccupancy = 2,
    ClosedToArrival = 3,
    ClosedToDeparture = 4,
    ClosedToArrivalAndDeparture = 5
}
```

---

## 5. Relationships & Invariants

```mermaid
erDiagram
    TENANT ||--o{ HOTEL : "owns (active tenants only)"
    HOTEL ||--o{ ROOM_TYPE : "defines"
    ROOM_TYPE ||--o{ ROOM : "aggregated count only (no room numbers exposed)"
    ROOM ||--o{ ROOM_CLOSURE : "subtracts overlapping closures"
    ROOM ||--o{ ROOM_ASSIGNMENT : "subtracts active overlapping stays"
    HOTEL ||--o{ BOOKING : "subtracts unassigned overlapping bookings"
    ROOM_TYPE ||--o{ HOTEL_RATE_PLAN : "enables sale"
    RATE_PLAN ||--o{ HOTEL_RATE_PLAN : "master template"
    ROOM_TYPE ||--o{ ROOM_PRICE_OVERRIDE : "daily price & CTA/CTD"
```

### Invariants
1. Every returned `Hotel` MUST satisfy `Status == HotelStatus.Operating` and belong to either Host (`TenantId == null`) or a non-deleted `Tenant`.
2. `AvailableRoomCount` is always in `[0, TotalActiveRoomCount]` and never leaks physical `RoomNumber` or `Room.Id`.
3. `AverageNightlyPrice` and `TotalStayPrice` are strictly `> 0` when present, computed solely on the Backend (`TotalStayPrice` = sum of nightly effective prices over `[CheckInDate, CheckOutDate)`).
4. `IsAvailableForSelection == true` iff `AvailableRoomCount > 0 && IsCapacitySufficient && !IsBlockedByCta && !IsBlockedByCtd`.

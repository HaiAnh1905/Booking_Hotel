# Data Model: Thanh Tìm Kiếm Khách Sạn Hợp Nhất 3 Ô & Bảo Toàn Phiên Tìm Kiếm

**Feature**: `014-unified-hotel-search-bar`  
**Date**: 2026-11-25  
**Database Migrations Required**: **None** (zero schema changes; extends read-only public query DTOs and Frontend session model).

---

## 1. Backend Domain & Contract Additions (`BookingHotel.Domain.Shared`, `Domain`, `Application.Contracts`)

### 1.1 Enum Extension: `PublicRateUnavailableReason`
In `src/BookingHotel.Domain.Shared/PublicHotels/PublicHotelEnums.cs`:
```csharp
public enum PublicRateUnavailableReason
{
    None = 0,
    SoldOut = 1,
    ExceedsMaxOccupancy = 2,
    ClosedToArrival = 3,
    ClosedToDeparture = 4,
    ClosedToArrivalAndDeparture = 5,
    InsufficientRooms = 6
}
```

### 1.2 Domain Value Object Extension: `NormalizedStayWindow`
In `src/BookingHotel.Domain/PublicHotels/PublicHotelDiscoveryDomainService.cs`:
- `CheckInDate: DateTime` (date-only, `>= today`)
- `CheckOutDate: DateTime` (date-only, `> CheckInDate`, `(CheckOutDate - CheckInDate).Days <= 60`)
- `Nights: int` (`1..60`)
- `Guests: int` (`1..20`, default `2`)
- `Rooms: int` (`1..10`, default `1`, invariant: `Rooms <= Guests`)
- `MinRequiredOccupancyPerRoom: int` (`(int)Math.Ceiling((double)Guests / Rooms)`)

**New Validation Rule**:
- `Rooms < 1 || Rooms > 10 || Rooms > Guests` → throws `BusinessException("BookingHotel:PublicInvalidRoomCount")`

### 1.3 Availability Result Extension: `PublicRoomTypeAvailabilityResult`
- `RoomTypeId: Guid`
- `TotalActiveRoomCount: int`
- `AvailableRoomCount: int`
- `IsCapacitySufficient: bool` (`roomType.MaxOccupancy >= stayWindow.MinRequiredOccupancyPerRoom`)
- `HasEnoughRooms: bool` (`AvailableRoomCount >= stayWindow.Rooms`)

### 1.4 Application Input & Output DTO Extensions
- `GetPublicHotelsInput`: add `[Range(1, 10)] public int? Rooms { get; set; }` (default `1`)
- `GetPublicHotelDetailInput`: add `[Range(1, 10)] public int? Rooms { get; set; }` (default `1`)
- `PublicHotelListResultDto`: add `public int Rooms { get; set; }`
- `PublicHotelDetailDto`: add `public int Rooms { get; set; }`

---

## 2. Frontend Models (`angular/src/app/public/models/public-hotel.models.ts`)

### `UnifiedHotelSearchCriteria`
Represents the 3-box unified search bar state and `ListingSearchSessionService` payload:
```ts
export interface UnifiedHotelSearchCriteria {
  destination: string;     // Box 1: required on submit (1..100 chars trimmed); empty allowed on direct /hotels visit
  checkInDate: string;     // Box 2 start: YYYY-MM-DD (>= today)
  checkOutDate: string;    // Box 2 end: YYYY-MM-DD (> checkInDate, <= checkIn + 60 days)
  adults: number;          // Box 3: 1..20 (default 2)
  children: number;        // Box 3: 0..10 (default 0, adults + children <= 20)
  rooms: number;           // Box 3: 1..10 (default 1, rooms <= adults)
}
```

### Derived Helpers
- `totalGuests = adults + children` (clamped `1..20`)
- `nights = diffDays(checkInDate, checkOutDate)` (`1..60`)

### Session Storage Payload (`ListingSearchSessionService`)
- **Storage**: `window.sessionStorage` (tab-scoped; destroyed automatically on tab/browser close)
- **Key**: `'bh_hotel_listing_search_session_v1'`
- **Schema**:
```json
{
  "destination": "Quy Nhơn",
  "checkInDate": "2026-11-25",
  "checkOutDate": "2026-11-26",
  "adults": 2,
  "children": 0,
  "rooms": 1
}
```
- **Validation on `load()`**:
  - Parses JSON defensively (corrupt JSON returns `null` and clears key).
  - If stored `checkInDate < today` or `checkOutDate <= checkInDate`, resets dates to `today` → `today + 1 day` while keeping valid `destination`, `adults`, `children`, `rooms`.
  - Clamps `adults`, `children`, `rooms` to invariants (`1 <= adults <= 20`, `0 <= children <= 10`, `adults + children <= 20`, `1 <= rooms <= Math.min(10, adults)`).

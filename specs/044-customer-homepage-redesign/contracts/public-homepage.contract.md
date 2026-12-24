# API & UI Contracts: Thiết Kế Lại Trang Chủ Khách Hàng (RM-044)

**Feature**: `044-customer-homepage-redesign` (`RM-044`)  
**Date**: 2026-12-23

---

## 1. Backend HTTP Endpoint Contract (Backward-Compatible Extension)

### `GET /api/app/public/hotels/featured` (`[AllowAnonymous]`)

**Query Parameters**:
| Parameter | Type | Default | Constraints | Description |
| --- | --- | --- | --- | --- |
| `maxCount` | `int` | `6` | Clamped to `1..12` | Max number of featured hotels returned in `hotels` |
| `city` | `string?` | `null` | Optional trimmed string | When provided, filters `hotels` to active hotels matching `city` (case-insensitive); `popularDestinations`, `totalActiveHotelsCount`, and `totalCitiesCount` remain platform-wide |

**Response (`200 OK` — `PublicFeaturedHotelsDto`)**:
```json
{
  "hotels": [
    {
      "id": "315613f2-4c46-42cd-eb06-3a2503e15a00",
      "name": "Red Sun Airport Saigon Hotel",
      "code": "ASH-SG-1",
      "city": "Thành phố Hồ Chí Minh",
      "address": "8-9 Trần Quốc Hoàn, Tân Bình",
      "starRating": 3,
      "thumbnailUrl": "https://...",
      "amenities": ["FreeParking", "FrontDesk247"],
      "roomTypeCount": 4,
      "availableRoomCount": 5,
      "startingNightlyPrice": 400000,
      "hasBookableRooms": true,
      "hasFreeCancellation": true,
      "hasBreakfastIncluded": false,
      "hasPayAtHotel": true,
      "reviewScore": 4.6,
      "reviewCount": 12
    }
  ],
  "popularDestinations": [
    {
      "city": "Thành phố Hồ Chí Minh",
      "hotelCount": 3,
      "startingNightlyPrice": 400000,
      "thumbnailUrl": "https://..."
    }
  ],
  "totalActiveHotelsCount": 7,
  "totalCitiesCount": 4,
  "checkInDate": "2026-12-24T00:00:00",
  "checkOutDate": "2026-12-25T00:00:00",
  "nights": 1
}
```

**Backend Interfaces Updated**:
- `BookingHotel.Application.Contracts/PublicHotels/Dtos/PublicHotelDtos.cs`: add `PublicPopularDestinationDto`, add `PopularDestinations` to `PublicFeaturedHotelsDto`.
- `BookingHotel.Application.Contracts/PublicHotels/IPublicHotelAppService.cs`: `Task<PublicFeaturedHotelsDto> GetFeaturedAsync(int maxCount = 6, string? city = null);`.
- `BookingHotel.Application/PublicHotels/PublicHotelAppService.cs`: implement `PopularDestinations` aggregation + optional `city` filter + `Q3: A` ranking (`HasBookableRooms → ReviewScore → ReviewCount → StarRating → CreationTime → Name`).
- `BookingHotel.HttpApi/Controllers/PublicHotels/PublicHotelController.cs`: expose `[FromQuery] string? city = null`.

---

## 2. Frontend Service Contract (`PublicHotelService`)

**File**: `BookingHotel/angular/src/app/public/services/public-hotel.service.ts`

```ts
getFeatured(maxCount = 6, city?: string | null): Observable<PublicFeaturedHotelsDto>
```
- Sends `params: { maxCount, ...(city?.trim() ? { city: city.trim() } : {}) }` to `GET /api/app/public/hotels/featured`.

---

## 3. UI & Interaction Contracts (`HomeComponent`)

1. **Section Order (`Q2: A`)**:
   1. Compact Hero + Unified 3-Box Search Bar (`bh-hotel-search-bar[variant="hero"]`)
   2. Platform Deals (`@if (platformDeals().length > 0)`) — horizontal snap rail on `< 768px`
   3. Popular Destinations (`@if (popularDestinations().length > 0)`) — horizontal snap rail on `< 768px`
   4. Featured Hotels + City Quick-Filter Tabs (`Q3: A`) — horizontal snap carousel on `< 768px`, 3-column grid on `>= 768px`
   5. Booking Hotel Service Commitment Band (4 pillars: 4-col desktop, 2×2 mobile)
2. **Destination Click**: Saves updated `destination` into `ListingSearchSessionService` and navigates to `/hotels`.
3. **Wishlist Toggle (`RM-037`)**: Calls `wishlist.toggle(hotel.id)` with `$event.stopPropagation()` so clicking the heart icon never navigates into hotel details; shows instant visual state + synced header heart.
4. **Review Badge Visibility (`RM-033`)**: Rendered ONLY when `(hotel.reviewCount ?? 0) > 0 && hotel.reviewScore != null`.
5. **Color & i18n Invariants**:
   - Zero `.text-secondary` usage (prevents LeptonX purple color bleed); explicit neutral `#475569` / `#64748b` slate palette with `#990000` / `#111111` / `#ffffff`.
   - Zero hardcoded display strings; all new keys synced across `vi.json`, `en.json`, and `fallback-localizations.ts`.
   - Brand name always spaced as **`Booking Hotel`**.

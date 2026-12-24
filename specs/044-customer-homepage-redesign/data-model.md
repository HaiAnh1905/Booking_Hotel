# Data Model: Thiết Kế Lại Trang Chủ Khách Hàng (RM-044)

**Feature**: `044-customer-homepage-redesign` (`RM-044`)  
**Date**: 2026-12-23  
**Database / EF Core Impact**: **None** (0 Entity Changes, 0 EF Core Migrations — read-only DTO extension computed from real existing `Hotel`, `HotelImage`, `HotelRatePlan`, `Room`, and `HotelReview` data).

---

## Read-Only View Models & DTOs

### 1. `PublicPopularDestinationDto` *(NEW — Backend + Angular)*
Represents a real city/destination that currently has at least 1 active operating hotel on **Booking Hotel**.

| Field | C# Type | TS Type | Constraints / Rules | Description |
| --- | --- | --- | --- | --- |
| `City` | `string` | `string` | Non-empty trimmed city name | Exact city name from active `Hotel.City` (used directly as `destination` filter when navigating to `/hotels`) |
| `HotelCount` | `int` | `int` (`number`) | `>= 1` | Exact count of active operating hotels in this city |
| `StartingNightlyPrice` | `decimal?` | `number \| null` | `>= 0` or `null` | Minimum real `StartingNightlyPrice` (`RM-031`) among bookable hotels in this city (`null` if none priced yet) |
| `ThumbnailUrl` | `string?` | `string \| null` | Valid URL or `null` | Representative real primary thumbnail from the highest-rated hotel with a photo in this city (`null` falls back to branded gradient) |

**Aggregation Rules**:
- Grouped case-insensitively by `Hotel.City.Trim()`, skipping null/whitespace cities.
- Ordered by `HotelCount DESC`, then `City ASC`.
- Maximum `8` destinations returned.

---

### 2. `PublicFeaturedHotelsDto` *(EXTENDED — Backward-Compatible)*
Existing response DTO of `GET /api/app/public/hotels/featured`, extended with `PopularDestinations`.

| Field | C# Type | TS Type | Status | Description |
| --- | --- | --- | --- | --- |
| `Hotels` | `List<PublicHotelSummaryDto>` | `PublicHotelSummaryDto[]` | Existing (updated sort + optional city filter) | Up to `maxCount` (`1..12`, default `6`) featured hotels ordered by `HasBookableRooms DESC`, `ReviewScore DESC`, `ReviewCount DESC`, `StarRating DESC`, `CreationTime DESC`, `Name ASC` |
| `PopularDestinations` | `List<PublicPopularDestinationDto>` | `PublicPopularDestinationDto[]` | **NEW** | Always computed from ALL active operating hotels (independent of `city` filter) |
| `TotalActiveHotelsCount` | `int` | `number` | Existing | Total count of active operating hotels across the platform |
| `TotalCitiesCount` | `int` | `number` | Existing | Total distinct cities with active operating hotels |
| `CheckInDate` | `DateTime` | `string` | Existing | Normalized default stay check-in date |
| `CheckOutDate` | `DateTime` | `string` | Existing | Normalized default stay check-out date |
| `Nights` | `int` | `number` | Existing | Default stay nights (`1`) |

---

### 3. Client-Side Component State (`HomeComponent`)

| Signal / State | Type | Description |
| --- | --- | --- |
| `featuredHotels` | `Signal<PublicHotelSummaryDto[]>` | Hotels currently shown in Section 4 (for active city tab) |
| `popularDestinations` | `Signal<PublicPopularDestinationDto[]>` | Real cities shown in Section 3 and powering Section 4 city tabs |
| `selectedCityTab` | `Signal<string>` | `''` for "All" or exact city name for quick-filter tab (`Q3: A`) |
| `isSwitchingCityTab` | `Signal<boolean>` | Shows compact skeleton cards inside Section 4 when fetching an uncached city tab |
| `featuredByCityCache` | `Map<string, PublicHotelSummaryDto[]>` | In-memory cache keyed by `''` or normalized city name for instant repeat tab switching |
| `platformDeals` | `Signal<PublicPlatformPromotionDto[]>` | Up to 4 active platform promotions (`RM-041`) |
| `claimingDealId` | `Signal<string \| null>` | Deal ID currently submitting claim request |
| `isLoading` / `loadFailed` | `Signal<boolean>` | Initial homepage skeleton / error retry states |

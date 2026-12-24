# Phase 0 Research: Thiết Kế Lại Trang Chủ Khách Hàng (RM-044)

**Feature**: `044-customer-homepage-redesign` (`RM-044`)  
**Date**: 2026-12-23  
**Decisions Locked from Spec**:
- `Q1: B` — **Compact Conversion-First OTA** (gọn nhẹ, đẩy thanh tìm kiếm và các khối nội dung chính lên sát đầu màn hình trên cả Desktop lẫn Mobile).
- `Q2: A` — **5 khối chuẩn trọn vẹn (100% dữ liệu thực)**: Hero gọn + Thanh tìm kiếm → Ưu đãi nền tảng (`RM-041`) → Điểm đến phổ biến → Khách sạn nổi bật → Dải cam kết dịch vụ **Booking Hotel**.
- `Q3: A` — **Tab lọc nhanh theo Thành phố / Tất cả** trên khối Khách sạn nổi bật (tối đa 6–8 khách sạn ưu tiên điểm đánh giá cao & còn phòng), lưới 3 cột Desktop & dải trượt ngang mượt (`scroll-snap`) trên Mobile.

---

## Research 1: Backend Read-Only Data Extension for Popular Destinations & City Quick-Filter

- **Decision**: Extend the existing anonymous read-only endpoint `GET /api/app/public/hotels/featured` (`IPublicHotelAppService.GetFeaturedAsync(int maxCount = 6, string? city = null)`) and its response DTO `PublicFeaturedHotelsDto` with:
  1. Optional query parameter `string? city = null` (backward-compatible default `null`).
  2. New read-only property `List<PublicPopularDestinationDto> PopularDestinations` (`City`, `HotelCount`, `StartingNightlyPrice`, `ThumbnailUrl`), always aggregated across **all** active operating hotels (sorted by `HotelCount desc`, then `City asc`, capped at 8 real cities) regardless of the `city` filter so the destination showcase and city quick-filter tabs never vanish when filtering.
  3. Updated featured hotel ranking priority (`Q3: A`):
     `HasBookableRooms desc → (ReviewScore ?? 0) desc → ReviewCount desc → StarRating desc → CreationTime desc → Name asc`, filtered by `city` (case-insensitive exact match) when provided, returning up to `Math.Clamp(maxCount, 1, 12)` items.
- **Rationale**:
  - `PublicHotelAppService.GetFeaturedAsync` ALREADY loads all `operatingHotels` and runs `BuildHotelSummariesAsync(operatingHotels, stayWindow)` (which already populates real `RM-031` prices, `RM-033` reviews, availability, and primary thumbnails!).
  - Computing `PopularDestinations` directly from those already-computed summaries requires **ZERO extra database queries** and **ZERO EF Core migrations**, while guaranteeing 100% real DB numbers (zero mock destinations, zero fake counts).
- **Alternatives Considered**:
  - *Compute destination counts on Angular by fetching `getList({ maxResultCount: 50 })`*: Rejected because it over-fetches full hotel payloads, breaks if the platform exceeds 50 hotels, and duplicates server aggregation logic on the client (violating Constitution Article IV/VI).
  - *Add a separate `/api/app/public/hotels/popular-destinations` endpoint*: Rejected because it would double the HTTP round-trips on homepage initial load and repeat the exact same `BuildHotelSummariesAsync` work.

---

## Research 2: Compact Conversion-First Hero & Mobile First-Fold Strategy (`Q1: B`)

- **Decision**: Design a compact dark-crimson-to-black gradient Hero (`#111111 → #3b0606 → #7a0000`) with tight vertical padding (`32px–44px` on desktop, `18px–22px` on mobile) housing a crisp headline, concise 1-line subtitle, compact real stat pills (`TotalActiveHotelsCount`, `TotalCitiesCount` — omitted when `0`), and the existing `BhHotelSearchBarComponent` (`variant="hero"`).
- **Rationale**:
  - Eliminates wasted vertical hero height on mobile (`360px–430px`) so the user immediately sees the brand message, unified 3-box search bar, and the top edge of the next content section without scrolling past a giant banner.
  - Zero external hero image dependencies (no slow LCP or broken remote hero URLs), 100% compliant with Customer Portal colors (`#990000` / `#000000` / `#FFFFFF`).
- **Alternatives Considered**:
  - *Full-viewport `100vh` editorial hero*: Rejected per `Q1: B` (pushes search bar and content below the fold on mobile).

---

## Research 3: Unified Featured Hotel Card & Mobile Horizontal Snap Carousels (`Q3: A`)

- **Decision**:
  1. Align the Homepage Featured Hotel card with the modern `RM-036` OTA card standard:
     - Clean `16:10` image frame with City badge, Availability badge, **Wishlist heart toggle button** (`CustomerWishlistService.toggle(hotel.id)` with `$event.stopPropagation()`, `RM-037`), and **Verified Guest Review badge** (`RM-033`, strictly hidden when `!hotel.reviewCount || hotel.reviewScore == null`).
     - Neutral slate text hierarchy (`#0f172a` title, `#64748b` address — strictly zero `.text-secondary` LeptonX purple drift!).
     - Policy micro-badges (`FreeCancellation`, `BreakfastIncluded`, `PayAtHotel`) + up to 2–3 amenity chips.
     - Single-line real nightly price (`RM-031`, `white-space: nowrap`) + clean *"Xem chi tiết"* CTA button.
  2. Implement CSS-native **horizontal scroll-snap carousels** (`display: flex; overflow-x: auto; scroll-snap-type: x mandatory; -webkit-overflow-scrolling: touch; scrollbar-width: none;`) on mobile (`< 768px`) for:
     - Platform Deals cards (`~80vw`, max `300px` wide)
     - Popular Destinations cards (`168px` wide)
     - Featured Hotels cards (`84vw`, max `312px` wide)
     - City Quick-Filter Tabs (`flex-wrap: nowrap; overflow-x: auto`)
  3. Cache per-city `getFeatured(6, city)` responses in a lightweight `Map<string, PublicHotelSummaryDto[]>` inside `HomeComponent` so switching between `Tất cả` and visited city tabs is instant with zero redundant HTTP requests; show pulsing **Skeleton Cards** during initial load and uncached city tab fetches.
- **Rationale**: Native CSS `scroll-snap` adds zero JS bundle overhead, delivers 60fps native touch momentum on iOS/Android, peeks the next card to invite horizontal swiping, and prevents the homepage from becoming excessively tall on smartphones.
- **Alternatives Considered**:
  - *Third-party carousel library (Swiper/Splide)*: Rejected as unnecessary dependency bloat when native CSS `scroll-snap-type: x mandatory` handles all 3 rails cleanly with zero JS runtime cost.

---

## Research 4: Service Commitment Band & Zero Hardcoded i18n (`Q2: A`)

- **Decision**: Build Section 5 (Why Book with **Booking Hotel**) with 4 concise, authentic platform commitment pillars reflecting real capabilities already implemented in the platform (Real transparent pricing `RM-031`, Real-time room locking & instant confirmation `RM-042`, Stackable Platform + Hotel vouchers `RM-041`, Verified guest stay reviews `RM-033`). All new UI labels (Popular Destinations heading/subtitle/hotel-count, City filter `All`, Trust band headings/descriptions, Card review/wishlist aria labels) MUST be added to BOTH `vi.json` and `en.json` and synced to `fallback-localizations.ts` via `npm run sync:i18n`.
- **Rationale**: Strictly enforces Constitution Article V (Zero Hardcoded Text), Article VIII (`Booking Hotel` spaced), and Article X (Zero Mock Data / no fake "10,000+ happy customers" claims).

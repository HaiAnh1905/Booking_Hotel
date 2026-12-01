# Phase 0 Research: Thanh Tìm Kiếm Khách Sạn Hợp Nhất 3 Ô & Bảo Toàn Phiên Tìm Kiếm

**Feature**: `014-unified-hotel-search-bar`  
**Date**: 2026-11-25  
**Status**: Completed (Zero unresolved clarifications)

---

## 1. Root Cause of Broken Icons in Current Home Search Bar (Screenshot 1)

- **Decision**: Use **Bootstrap Icons** (`bi bi-geo-alt`, `bi bi-calendar3`, `bi bi-people`, `bi bi-search`, `bi bi-x-lg`, `bi bi-chevron-left`, `bi bi-chevron-right`, `bi bi-dash`, `bi bi-plus`) — already bundled globally in `angular/angular.json` (`bootstrap-icons/font/bootstrap-icons.css`) — throughout `<bh-hotel-search-bar>` and the Customer search controls.
- **Rationale**: In Screenshot 1, `fa-solid fa-hotel` and `fa-solid fa-users` rendered as missing-glyph `[X]` boxes because `fa-solid` requires `font-weight: 900`, which conflicts with `.form-label { font-weight: 500; }` / `v4-shims` weight overrides, whereas `fa-regular` (weight `400`) rendered normally. Bootstrap Icons use crisp outline strokes matching Screenshots 2 & 3 visually, carry a dedicated `bootstrap-icons` font family with `font-weight: normal`, and never break inside normal-weight labels (Constitution Principle XI).
- **Alternatives Considered**:
  - *Keep FontAwesome solid with `!important` weight overrides*: Brittle against global label weight rules and visually heavier than the clean line-art icons in the user's reference screenshots.

---

## 2. Exact Reload-Preserving / Leave-Clearing / Tab-Close-Clearing Persistence Lifecycle

- **Decision**: Implement `ListingSearchSessionService` backed exclusively by **`window.sessionStorage`** (`key = "bh_hotel_listing_search_session_v1"`), combined with Angular component lifecycle (`HotelListComponent.ngOnDestroy()`):
  1. **Home → Listing Submit**: `HomeComponent` validates all 3 boxes (including mandatory non-empty `destination`), calls `listingSearchSession.save(criteria)` into `sessionStorage`, and navigates to clean `/hotels` (no search query parameters appended to `/hotels`).
  2. **Listing Init & `F5` / Reload**: `HotelListComponent.ngOnInit()` reads `listingSearchSession.load()`. During a browser `F5` reload while on `/hotels`, the browser unloads the document without triggering Angular's `ngOnDestroy()`, and `sessionStorage` persists across reloads within the same tab — preserving 100% of all 3 fields and results.
  3. **Live Update on Listing**: Updating any of the 3 boxes and submitting calls `listingSearchSession.save(updatedCriteria)` and re-queries the API; subsequent reloads preserve the updated criteria.
  4. **Leaving Listing Page (SPA navigation)**: Navigating away from `/hotels` (to Home `/`, Login, Register, or any other Angular route) destroys `HotelListComponent`, invoking `ngOnDestroy()` → `listingSearchSession.clear()`. Re-entering `/hotels` later via navbar starts cleanly with default values.
  5. **Closing Tab / Browser**: `window.sessionStorage` is natively scoped to a single browser tab and is automatically garbage-collected when the tab or browser closes.
  6. **Opening Hotel Detail in a New Tab (Clarification Q2)**: Clicking a hotel card on `/hotels` opens `/hotels/:id?checkIn=...&checkOut=...&guests=...&rooms=...` in a **new tab** (`target="_blank"`, `rel="noopener"`). Thus the original `/hotels` tab never leaves `/hotels` (`ngOnDestroy()` does not fire), keeping its search state and scroll position intact for comparing multiple properties.
- **Rationale**: Meets `FR-010`, `FR-011`, `FR-012`, `FR-013`, and `FR-014` with 100% deterministic browser semantics and zero `beforeunload` race conditions.
- **Alternatives Considered**:
  - *URL Query Parameters on `/hotels`*: Rejected because query params leak into bookmarks/shared links and violate `FR-012` (re-opening or history revisit retains stale criteria).
  - *`localStorage`*: Rejected because `localStorage` survives tab/browser closure, directly violating the user's requirement ("chỉ mất đi khi rời khỏi trang hoặc đóng trang").
  - *In-memory Angular singleton service only*: Rejected because in-memory state is wiped on `F5` reload, violating `FR-010`.

---

## 3. Custom Zero-Dependency Bilingual Calendar Range Picker & Guests/Rooms Popover

- **Decision**: Build a lightweight, standalone `<bh-hotel-search-bar>` component (`angular/src/app/public/components/hotel-search-bar/`) with:
  - **Box 1 (Destination)**: Text input with mandatory red `*` normal-weight label, real-time filtered dropdown of active DB cities (`availableCities` input — Zero Mock Data), clear `×` button, and required-field validation focus feedback.
  - **Box 2 (Combined Check-in & Check-out Range Picker)**: Single clickable summary displaying localized range + nights via `Intl.DateTimeFormat` synced to ABP `LocalizationService.currentLang` (e.g., `Thứ 4, 25 thg 11 - Thứ 5, 26 thg 11 (1 đêm)` / `Wed, Nov 25 - Thu, Nov 26 (1 night)`). Popover renders a responsive 2-month calendar on desktop (1-month on mobile) with past dates disabled, range hover preview, max 60-night enforcement, and click-outside / `Esc` close.
  - **Box 3 (Combined Guests & Rooms Stepper)**: Single clickable summary (`2 người lớn, 0 trẻ em, 1 phòng` / `2 adults, 0 children, 1 room`). Popover renders clean `- / +` steppers for `Adults` (`1..20`), `Children` (`0..10`, `adults + children <= 20`), and `Rooms` (`1..min(10, adults)`), with a `Done` button.
- **Rationale**: Zero new npm dependencies (avoids Angular 22 peer-dependency conflicts with third-party datepickers), instant rendering, 100% control over `#990000` / `#000000` Customer branding, and seamless VI/EN language switching without losing form state.
- **Alternatives Considered**:
  - *Install external datepicker package (`ng-bootstrap` / `flatpickr` / `ng-zorro`)*: Rejected to avoid adding heavy dependencies, bundle bloat, and theme fight against Bootstrap 5 + Customer `#990000` concept.

---

## 4. Backend Multi-Room & Capacity Availability Extension (Clarification Q3 - Option A)

- **Decision**: Extend RM-013's existing `PublicHotelDiscoveryDomainService`, `PublicHotelAppService`, and `PublicHotels` DTOs with optional `Rooms` parameter (`[Range(1, 10)]`, default `1`):
  - `NormalizedStayWindow` validates `1 <= Rooms <= 10` and `Rooms <= Guests` (throws `BookingHotel:PublicInvalidRoomCount` otherwise) and exposes `MinRequiredOccupancyPerRoom = (int)Math.Ceiling((double)Guests / Rooms)`.
  - Per `RoomType`:
    - `IsCapacitySufficient = roomType.MaxOccupancy >= stayWindow.MinRequiredOccupancyPerRoom`.
    - `HasEnoughRooms = AvailableRoomCount >= stayWindow.Rooms`.
    - If `AvailableRoomCount == 0` → `SoldOut`; else if `AvailableRoomCount < stayWindow.Rooms` → `InsufficientRooms` (new enum value `PublicRateUnavailableReason.InsufficientRooms = 6`); else if `!IsCapacitySufficient` → `ExceedsMaxOccupancy`; else check `CTA`/`CTD`.
  - Per `Hotel` summary (Listing):
    - `AvailableRoomCount` sums `availability.AvailableRoomCount` across capacity-sufficient room types.
    - `TotalAvailableCapacity` sums `availability.AvailableRoomCount * rt.MaxOccupancy` across capacity-sufficient room types.
    - `HasBookableRooms = AvailableRoomCount >= stayWindow.Rooms && TotalAvailableCapacity >= stayWindow.Guests && allQuotes.Any(q => !q.IsBlockedByCta && !q.IsBlockedByCtd && q.AverageNightlyPrice > 0)`.
- **Rationale**: Fully Backend-Authoritative (Constitution Principle VI), backward compatible (`Rooms` defaults to `1`), requires zero EF Core migrations, and accurately reflects multi-room searches (`e.g., 4 guests, 2 rooms` matches Deluxe rooms with `MaxOccupancy = 2` as long as ≥ 2 rooms are free!).
- **Alternatives Considered**:
  - *Require every single room type to hold all `TotalGuests` in 1 room*: Rejected because a group of 4 adults booking 2 rooms should match 2-guest Deluxe rooms, not be falsely rejected as exceeding 1-room max occupancy!

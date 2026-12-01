# Component, Session & API Contracts: Unified 3-Field Hotel Search Bar (014)

**Feature**: `014-unified-hotel-search-bar`  
**Date**: 2026-11-25

---

## 1. Backend REST API Updates (Backward-Compatible)

### `GET /api/app/public/hotels`
- **Added Query Param**: `rooms` (`int?`, optional, range `1..10`, default `1`; must satisfy `rooms <= guests`)
- **Added Validation Error**: `BookingHotel:PublicInvalidRoomCount` (HTTP `403` / `BusinessException`)
- **Added Response Field**: `rooms: int` in `PublicHotelListResultDto`
- **Availability Behavior**:
  - `hasBookableRooms` is `true` iff total capacity-sufficient available rooms across the hotel `>= rooms` AND combined guest capacity of those available rooms `>= guests` AND at least one positive unblocked quote exists.
  - Hotels with `availableRoomCount > 0` but `availableRoomCount < rooms` still appear in listing (consistent with RM-013 Edge Case 3) with `hasBookableRooms = false` and clear availability badge.

### `GET /api/app/public/hotels/{id}`
- **Added Query Param**: `rooms` (`int?`, optional, range `1..10`, default `1`; must satisfy `rooms <= guests`)
- **Added Response Field**: `rooms: int` in `PublicHotelDetailDto`
- **RoomType Quote Behavior**:
  - Per-room occupancy check uses `ceil(guests / rooms)`.
  - If `availableRoomCount > 0 && availableRoomCount < rooms`, rate plan quotes are flagged `isAvailableForSelection = false` with `unavailableReason = PublicRateUnavailableReason.InsufficientRooms (6)`.

---

## 2. Reusable Angular Component Contract: `<bh-hotel-search-bar>`

**Location**: `angular/src/app/public/components/hotel-search-bar/bh-hotel-search-bar.component.ts`

### Inputs
- `variant: 'hero' | 'compact'` (default `'hero'`):
  - `'hero'` (Home Page): Top labels above unified 3-segment white pill bar + `#990000` square/rounded-right search icon button (matching Screenshot 2 structure in Booking Hotel Customer theme).
  - `'compact'` (Hotel Listing Page): Compact inline 3-pill horizontal bar + `#990000` pill button `Tìm khách sạn` with icon (matching Screenshot 3 structure in Booking Hotel Customer theme).
- `criteria: UnifiedHotelSearchCriteria`: Initial/current values for all 3 boxes.
- `availableCities: string[]`: Real active cities from DB for Destination autocomplete suggestions (Zero Mock Data).
- `requireDestination: boolean` (default `true`): Enforces mandatory non-empty Box 1 on search submit (Clarification Q1 - Option B), showing localized validation toast + red ring + auto-focus when empty.

### Outputs
- `searchSubmit: EventEmitter<UnifiedHotelSearchCriteria>`: Emits validated `UnifiedHotelSearchCriteria` when user clicks Search (or presses Enter in Destination input).

### Visual & Accessibility Rules
- All 3 fields on `'hero'` carry normal-weight dark labels (`#1e293b`, `font-weight: 500`) with red `*` (`<span class="text-danger">*</span>`) per Constitution Principle XI.
- Uses crisp **Bootstrap Icons** (`bi bi-geo-alt`, `bi bi-calendar3`, `bi bi-people`, `bi bi-search`, `bi bi-x-lg`) — zero broken FontAwesome `[X]` glyphs.
- Clicking outside or pressing `Escape` closes open calendar/guest popovers without losing selections.
- Switching language (VI ↔ EN) immediately re-formats Box 2 date labels and Box 3 guest/room summary text while preserving all entered values.

---

## 3. Listing Search Session Lifecycle Contract (`ListingSearchSessionService`)

**Location**: `angular/src/app/public/services/listing-search-session.service.ts`

| User Action | Service Method | Expected State After Action |
|-------------|---------------|-----------------------------|
| Submit Search on Home Page (`/`) | `save(criteria)` → navigate to `/hotels` | `sessionStorage` stores `criteria`; `/hotels` loads and displays all 3 boxes + filtered hotels |
| Press `F5` / Reload while on `/hotels` | `ngOnDestroy` does NOT fire → `ngOnInit` calls `load()` | All 3 boxes and search results stay **100% preserved** |
| Update any box on `/hotels` & click `Tìm khách sạn` | `save(updatedCriteria)` → re-fetch API | Results update immediately; subsequent `F5` preserves **updated** criteria |
| Click **Đặt lại bộ lọc** on `/hotels` | `clear()` → reset local criteria to defaults → fetch all operating hotels | `sessionStorage` cleared; listing resets to clean defaults |
| Click a hotel card on `/hotels` (Clarification Q2) | Opens `/hotels/:id?checkIn=...&checkOut=...&guests=...&rooms=...` in a **new tab** (`target="_blank"`) | Original `/hotels` tab stays untouched & preserves its search state; new Detail tab shows exact dates, guests & rooms |
| Navigate away from `/hotels` (to `/`, `/auth/login`, `/auth/register`, etc.) | `HotelListComponent.ngOnDestroy()` calls `clear()` | `sessionStorage` wiped immediately; later visiting `/hotels` starts with clean defaults |
| Close browser tab / window | Browser destroys `sessionStorage` natively | Re-opening `/hotels` in a new tab starts with clean defaults |

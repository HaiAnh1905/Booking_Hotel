# Phase 0 Research: 3 Trang Cơ Bản Dành Cho Khách Hàng (RM-013)

**Feature**: `013-customer-hotel-discovery` (`RM-013`)  
**Date**: 2026-11-25  
**Status**: Completed (Zero unresolved clarifications)

---

## 1. Cross-Tenant Public Discovery in ABP Framework

- **Decision**: Execute public read queries inside `using (DataFilter.Disable<IMultiTenant>())` within `PublicHotelAppService`, then strictly intersect `Hotel.TenantId` against active (non-deleted) `Tenant` records from `IRepository<Tenant, Guid>` (plus allowing `Hotel.TenantId == null` for Host-owned properties) and enforce `hotel.Status == HotelStatus.Operating`.
- **Rationale**: In `BookingHotel`, `Hotel`, `RoomType`, `Room`, `RoomClosure`, `RatePlan`, `HotelRatePlan`, `RoomPriceOverride`, `Booking`, and `RoomAssignment` implement `IMultiTenant`. Anonymous customers and signed-in customers without a tenant context have `CurrentTenant.Id == null`; without disabling `IMultiTenant`, ABP's global query filter hides all tenant-owned hotels. Explicitly whitelisting existing non-deleted `Tenant` IDs prevents orphaned or soft-deleted tenants' hotels from leaking onto the public marketplace, matching the Marketplace Assumption in `spec.md`.
- **Alternatives Considered**:
  - *Require tenant selection before browsing*: Rejected because Booking Hotel operates as a unified multi-partner marketplace where guests search across all active hotel chains seamlessly.
  - *Create a separate read-model denormalized table*: Rejected as over-engineering for RM-013; direct indexed EF Core queries over existing tables require zero schema migrations and guarantee real-time consistency with Manager/Frontdesk changes.

---

## 2. Authoritative Room Availability Calculation (`[CheckInDate, CheckOutDate)`)

- **Decision**: Implement a pure, unit-testable `PublicHotelDiscoveryDomainService.CalculateAvailableRoomCount(...)` in `BookingHotel.Domain` that mirrors RM-012's `FrontdeskStayDomainService` rules:
  1. Start with physical rooms of `(hotelId, roomTypeId)` where `IsActive == true`, `OperationalStatus != UnderMaintenance`, `OperationalStatus != OutOfService`, and `OccupancyStatus != Blocked`.
  2. Exclude physical rooms with any `RoomClosure` where `Status` is `Pending` or `Active` and date ranges overlap: `closure.StartDate.Date < checkOut && (!closure.EndDate.HasValue || closure.EndDate.Value.Date > checkIn)`.
  3. Among active bookings for `hotelId` whose `BookingStatus` is in `{PendingConfirmation, Confirmed, CheckedIn}` and stay overlaps `[checkIn, checkOut)` (`b.CheckInDate.Date < checkOut && b.CheckOutDate.Date > checkIn`):
     - Exclude specific eligible rooms linked via an active `RoomAssignment` overlapping `[checkIn, checkOut)` (`a.IsActive && a.FromDate.Date < checkOut && a.ToDate.Date > checkIn`).
     - Subtract remaining overlapping active bookings targeting `roomTypeId` that do NOT have an active `RoomAssignment` overlapping that window (unassigned reservations holding inventory).
  4. Clamp result at `Math.Max(0, availableRooms)`. Never return physical `RoomNumber` or `Room.Id` in any public DTO.
- **Rationale**: Aligns 100% with RM-012 Frontdesk room allocation & closure logic while upholding Q1 clarification (zero exposure of internal room numbers) and Constitution Principle V (unit-tested in `BookingHotel.Domain.Tests`) & Principle VI (Backend-Authoritative).
- **Alternatives Considered**:
  - *Use `Hotel.RoomCount` static property*: Rejected because `Hotel.RoomCount` is an administrative capacity figure and does not reflect real room closures, maintenance, or date-specific bookings.
  - *Count only `OccupancyStatus == Vacant`*: Rejected because occupancy reflects *right now*, not future `[checkIn, checkOut)` windows.

---

## 3. Authoritative Pricing Engine & Standard Base Rate Fallback

- **Decision**: Reuse `RoomPricingDomainService` (from RM-011) inside `PublicHotelDiscoveryDomainService.BuildRatePlanQuotes(...)`:
  1. For a given `(hotel, roomType)`, inspect tenant-scoped master `RatePlan` records and branch-specific `HotelRatePlan` overrides matching `(hotelId, roomTypeId)`.
  2. A rate plan is considered **active for public sale** if a `HotelRatePlan` exists with `IsActive == true`, OR if no `HotelRatePlan` row exists yet for a tenant master `RatePlan` (matching `ManagerRateAppService` RM-011 behavior `hotelPlan?.IsActive ?? true`). Explicitly deactivated plans (`HotelRatePlan.IsActive == false`) are excluded.
  3. For each active rate plan:
     - Resolve branch base price via `RoomPricingDomainService.ResolveBranchBasePrice(roomType.BasePrice, master.DefaultPriceAdjustmentPercent, hotelPlan?.CustomBasePrice)`.
     - For each night `d` in `[checkIn, checkOut)` (count = `nights`), look up matching `RoomPriceOverride` (`ContainsDate(d)`) and sum `RoomPricingDomainService.ResolveDailyEffectivePrice(branchBasePrice, overrideForDay)`.
     - Average nightly price = `Math.Round(totalStayPrice / nights, 0, MidpointRounding.AwayFromZero)`.
     - Evaluate `CTA` / `CTD` via `RoomPricingDomainService.ValidateStayRestrictions(checkIn, checkOut, planOverrides)`.
  4. **Standard Base Rate Fallback (Clarification Q3 - Option A)**: If a `RoomType` has zero active rate plans AND `roomType.BasePrice > 0m`, emit a single synthetic quote: `IsStandardBaseRate = true`, `RatePlanId = null`, `RatePlanCode = "STANDARD"`, `IsRefundable = true`, `IncludesBreakfast = false`, `CancellationCutoffHours = 24`, `AverageNightlyPrice = roomType.BasePrice`, `TotalStayPrice = roomType.BasePrice * nights`, `IsBlockedByCta = false`, `IsBlockedByCtd = false`.
  5. **Hotel Starting Price**: Minimum `AverageNightlyPrice` across all room types of the hotel that have at least one positive quote (preferring available/unblocked quotes when computing bookable price; falling back to lowest configured positive quote if sold out so cards still show real reference pricing, and returning `null` only when the hotel has no room types with valid pricing → UI displays localized `"Đang cập nhật giá"`).
- **Rationale**: Eliminates duplication with RM-011's `RoomPricingDomainService`, honors daily overrides and `CTA`/`CTD` restrictions identically to the Manager calendar, and fulfills Q3 Option A seamlessly.
- **Alternatives Considered**:
  - *Recalculate total price on Angular frontend (`nightlyPrice * nights`)*: Strictly forbidden by Constitution Principles IV and VI (Zero Trust on Client-Calculated Data).

---

## 4. Public Hotel Profile Metadata (`ExtraProperties`)

- **Decision**: Read `Description`, `AmenitiesJson`, and `HouseRules` from `Hotel.ExtraProperties` using ABP's `hotel.GetProperty<string>(...)` — identical to `ManagerHotelProfileAppService` — and parse `AmenitiesJson` (and `RoomType.AmenitiesJson`) defensively into clean `List<string>` arrays on the Backend (handling JSON string arrays, comma-separated fallback, or empty/invalid JSON gracefully).
- **Rationale**: `ManagerHotelProfileAppService` already persists hotel profile descriptions, amenities JSON, and house rules in `Hotel.ExtraProperties`, so zero EF Core migrations are needed and changes made by Hotel Managers appear immediately on the public detail page.
- **Alternatives Considered**:
  - *Add new columns to `AppHotels` table*: Rejected because it would duplicate existing `ExtraProperties` fields managed by RM-009/RM-010 and cause data drift.

---

## 5. Public API Security & Controller Routing

- **Decision**:
  - Create dedicated `BookingHotel.PublicHotels` namespace across `Domain`, `Application.Contracts`, `Application`, and `HttpApi`.
  - Mark `PublicHotelAppService` with `[RemoteService(IsEnabled = false)]` and `[AllowAnonymous]`, and expose explicit REST endpoints via `PublicHotelController` (`[Area("app")]`, `[Route("api/app/public/hotels")]`, `[AllowAnonymous]`).
  - Strictly project entities into purpose-built Public DTOs (`PublicHotelSummaryDto`, `PublicHotelDetailDto`, `PublicRoomTypeAvailabilityDto`, `PublicRatePlanQuoteDto`) that omit `TenantId`, `ManagerName`, `SuspensionRecords`, `RoomNumber`, `Room.Id`, `Booking`, `InternalGuestNote`, and `PricingAuditLog`.
- **Rationale**: Matches existing explicit controller conventions (`FrontdeskRoomRackController`, `HotelController`), avoids ABP Auto-API duplicate routes, guarantees anonymous & authenticated customer access (`FR-001`), and enforces zero internal data leakage (`FR-004`, `SC-006`).
- **Alternatives Considered**:
  - *Expose `HotelAppService` with `[AllowAnonymous]`*: Rejected because `HotelAppService` returns `ManagerName`, `ManagerUserId`, `TenantId`, and allows mutations; separating read-only public contracts prevents accidental privilege/data exposure.

---

## 6. Angular Customer Portal Routing, State & UI Architecture

- **Decision**:
  - Register public discovery routes as children of `CustomerLayoutComponent` in `angular/src/app/app.routes.ts`:
    - `''` → `HomeComponent` (upgraded existing standalone component)
    - `'hotels'` → `HotelListComponent` (lazy-loaded standalone component)
    - `'hotels/:id'` → `HotelDetailComponent` (lazy-loaded standalone component)
  - Update `CustomerLayoutComponent` header (desktop + mobile drawer) and footer quick links to include **Danh sách khách sạn** (`/hotels`) alongside **Trang chủ** (`/`).
  - Create a single strong-typed Angular service `PublicHotelService` (`angular/src/app/public/services/public-hotel.service.ts`) backed by ABP `RestService` + interfaces in `public-hotel.models.ts`.
  - Synchronize all listing/detail criteria (`keyword`, `city`, `minStarRating`, `maxStarRating`, `minPrice`, `maxPrice`, `checkInDate`, `checkOutDate`, `guests`, `sortBy`, `page`) with Angular Router `queryParams` so URLs are bookmarkable, reload-safe, and seamlessly carry stay dates & guest count from Home → Listing → Detail (`FR-005`, `FR-008`, `FR-011`, `FR-013`).
  - Reuse shared components: `<bh-loading-spinner>`, `<bh-empty-state>`, `<bh-modal>` (for the Q2 Stay Selection Summary Modal), and `BhToastrService`.
  - Adhere strictly to Customer Portal theme (`#990000` deep red, `#000000` black, light clean cards, `Booking Hotel` spaced brand name, normal-weight labels with red `*` on required date/guest fields, full bilingual `vi.json` + `en.json` + `fallback-localizations.ts`).
- **Rationale**: Keeps Frontend thin (Constitution IV), avoids duplicating layout shells, ensures zero mock data (Constitution X), and delivers responsive UX matching the existing landing aesthetic.
- **Alternatives Considered**:
  - *Separate feature layout for `/hotels`*: Rejected because `CustomerLayoutComponent` already provides the unified `#990000` / `#000000` topbar, language switcher, auth/user menu, and footer.

# Tasks: 3 Trang Cơ Bản Dành Cho Khách Hàng (Customer Discovery Portal - RM-013)

**Input**: Design documents from `/specs/013-customer-hotel-discovery/`  
**Prerequisites**: [plan.md](./plan.md), [spec.md](./spec.md), [research.md](./research.md), [data-model.md](./data-model.md), [contracts/public-hotel-discovery-api.md](./contracts/public-hotel-discovery-api.md), [quickstart.md](./quickstart.md)  
**Database Migrations**: None required (100% read-only projection over existing EF Core entities & `Hotel.ExtraProperties`)  
**Tests**: Domain unit tests in `test/BookingHotel.Domain.Tests/` are mandatory per Project Constitution Principle V (core availability, pricing, `CTA`/`CTD`, and Standard Base Rate fallback rules).

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies on incomplete tasks)
- **[Story]**: User story label (`[US1]`, `[US2]`, `[US3]`) — applied exclusively to User Story phases
- All file paths are relative to `BookingHotel/` repository root (`d:\DFT\Booking_Hotel\BookingHotel\`)

---

## Phase 1: Setup (Shared Enums & Bilingual Localization Foundation)

**Purpose**: Establish shared enums, domain error codes, and 100% bilingual VI/EN localization keys (Zero Fixed Text — Constitution Principle V) before backend and frontend work begins.

- [X] T001 Create shared discovery enums `PublicHotelSortBy` (`Default = 0`, `PriceAsc = 1`, `PriceDesc = 2`, `StarRatingDesc = 3`) and `PublicRateUnavailableReason` (`None = 0`, `SoldOut = 1`, `ExceedsMaxOccupancy = 2`, `ClosedToArrival = 3`, `ClosedToDeparture = 4`, `ClosedToArrivalAndDeparture = 5`) in `src/BookingHotel.Domain.Shared/PublicHotels/PublicHotelEnums.cs`
- [X] T002 [P] Add all Vietnamese localization keys (`Menu:Hotels`, `PublicDiscovery:*`, and business error codes `BookingHotel:PublicInvalidStayDates`, `BookingHotel:PublicMaxStayNightsExceeded`, `BookingHotel:PublicInvalidGuestCount`, `BookingHotel:PublicInvalidPriceRange`, `BookingHotel:PublicInvalidStarRange`, `BookingHotel:PublicHotelUnavailable`, ensuring brand name is always spaced `Booking Hotel`) in `src/BookingHotel.Domain.Shared/Localization/BookingHotel/vi.json`
- [X] T003 [P] Add matching English localization keys (`Menu:Hotels`, `PublicDiscovery:*`, and business error codes with spaced brand name `Booking Hotel`) in `src/BookingHotel.Domain.Shared/Localization/BookingHotel/en.json`
- [X] T004 [P] Synchronize VI and EN fallback localization entries for `Menu:Hotels` and `PublicDiscovery:*` in `angular/src/app/shared/localization/fallback-localizations.ts`

---

## Phase 2: Foundational (Domain Engine, Unit Tests, Contracts, Public API Shell & Angular Infrastructure)

**Purpose**: Core backend domain logic, public API contracts/controller shell, Angular strong-typed public service, routing, and top-level navigation that ALL 3 user stories depend on.

**⚠️ CRITICAL**: Complete all tasks in Phase 2 before starting User Story 1, 2, or 3 implementation.

- [X] T005 Implement `PublicHotelDiscoveryDomainService` (extending `DomainService`, injecting `RoomPricingDomainService`) with `NormalizeStayWindow` (default `today` → `today + 1 day`, default `guests = 2`, reject `checkIn < today`, `checkOut <= checkIn`, `nights > 60`, `guests < 1 || guests > 20`), `CalculateAvailableRoomCount` (exclude `!IsActive`, `UnderMaintenance`, `OutOfService`, `Blocked`, overlapping `Pending`/`Active` `RoomClosure`, overlapping active `RoomAssignment`, and overlapping unassigned active `Booking` in `{PendingConfirmation, Confirmed, CheckedIn}`, clamp `>= 0`, never expose `RoomNumber`/`Room.Id`), `BuildRatePlanQuotes` (strictly match `masterRatePlan.TenantId == hotel.TenantId` to prevent cross-tenant rate-plan leakage; reuse `RoomPricingDomainService.ResolveBranchBasePrice`, `ResolveDailyEffectivePrice`, `ValidateStayRestrictions`; synthesize `IsStandardBaseRate = true` quote with `RatePlanCode = "STANDARD"` when zero active rate plans exist and `RoomType.BasePrice > 0`; compute `IsAvailableForSelection` & `PublicRateUnavailableReason`), `ComputeStartingNightlyPrice`, and `ParseAmenitiesJson` in `src/BookingHotel.Domain/PublicHotels/PublicHotelDiscoveryDomainService.cs`
- [X] T006 Write comprehensive Domain unit tests covering `NormalizeStayWindow` validation & defaults, `CalculateAvailableRoomCount` exclusions (maintenance, closure, assigned & unassigned bookings, clamping at 0), `BuildRatePlanQuotes` (cross-tenant isolation ensuring `RatePlan.TenantId != hotel.TenantId` is ignored, branch `CustomBasePrice`, daily `RoomPriceOverride`, `CTA`/`CTD` flags, `ExceedsMaxOccupancy`, `SoldOut`, and `Standard Base Rate` fallback when no active `HotelRatePlan`), and `ComputeStartingNightlyPrice` in `test/BookingHotel.Domain.Tests/PublicHotels/PublicHotelDiscoveryDomainServiceTests.cs`
- [X] T007 [P] Create input DTOs `GetPublicHotelsInput` (extending `PagedResultRequestDto` with `[StringLength(100)] Keyword`, `[StringLength(100)] City`, `[Range(1, 5)] MinStarRating`, `[Range(1, 5)] MaxStarRating`, `[Range(0, 1000000000)] MinPrice`, `[Range(0, 1000000000)] MaxPrice`, `CheckInDate`, `CheckOutDate`, `[Range(1, 20)] Guests`, `PublicHotelSortBy SortBy`) and `GetPublicHotelDetailInput` (`CheckInDate`, `CheckOutDate`, `[Range(1, 20)] Guests`) in `src/BookingHotel.Application.Contracts/PublicHotels/Dtos/GetPublicHotelsInput.cs` and `src/BookingHotel.Application.Contracts/PublicHotels/Dtos/GetPublicHotelDetailInput.cs`
- [X] T008 [P] Create output DTOs `PublicHotelSummaryDto`, `PublicFeaturedHotelsDto`, `PublicHotelListResultDto`, `PublicHotelDetailDto`, `PublicRoomTypeDetailDto`, and `PublicRatePlanQuoteDto` (strictly omitting `TenantId`, `ManagerName`, `RoomNumber`, `Room.Id`, `Booking`, `InternalGuestNote`, and `PricingAuditLog`) in `src/BookingHotel.Application.Contracts/PublicHotels/Dtos/`
- [X] T009 Define `IPublicHotelAppService` (`GetFeaturedAsync(int maxCount = 6)`, `GetCitiesAsync()`, `GetListAsync(GetPublicHotelsInput input)`, `GetDetailAsync(Guid id, GetPublicHotelDetailInput input)`) in `src/BookingHotel.Application.Contracts/PublicHotels/IPublicHotelAppService.cs`
- [X] T010 Implement foundational cross-tenant active hotel loader & batched inventory/pricing helper inside `PublicHotelAppService` (`[RemoteService(IsEnabled = false)]`, `[AllowAnonymous]`, executing inside `using (DataFilter.Disable<IMultiTenant>())`, whitelisting non-deleted `Tenant` IDs + `TenantId == null`, enforcing `HotelStatus.Operating`, scoping master `RatePlan` records strictly to `ratePlan.TenantId == hotel.TenantId`, reading `Hotel.ExtraProperties` `Description`/`AmenitiesJson`/`HouseRules`, batched queries with zero N+1) in `src/BookingHotel.Application/PublicHotels/PublicHotelAppService.cs`
- [X] T011 Create explicit `[AllowAnonymous]` REST controller `PublicHotelController` (`[Area("app")]`, `[Route("api/app/public/hotels")]`) exposing `GET featured`, `GET cities`, `GET ""`, and `GET "{id}"` delegating to `IPublicHotelAppService` in `src/BookingHotel.HttpApi/Controllers/PublicHotels/PublicHotelController.cs`
- [X] T012 [P] Create TypeScript interfaces & enums (`PublicHotelSortBy`, `PublicRateUnavailableReason`, `GetPublicHotelsInput`, `GetPublicHotelDetailInput`, `PublicHotelSummaryDto`, `PublicFeaturedHotelsDto`, `PublicHotelListResultDto`, `PublicHotelDetailDto`, `PublicRoomTypeDetailDto`, `PublicRatePlanQuoteDto`, `StaySelectionSummary`) matching Backend DTOs in `angular/src/app/public/models/public-hotel.models.ts`
- [X] T013 [P] Create strong-typed Angular service `PublicHotelService` wrapping `/api/app/public/hotels/featured`, `/api/app/public/hotels/cities`, `/api/app/public/hotels`, and `/api/app/public/hotels/{id}` via ABP `RestService` in `angular/src/app/public/services/public-hotel.service.ts`
- [X] T014 Update `CustomerLayoutComponent` navigation (desktop navbar, mobile drawer menu, and footer quick links) to add the **Danh sách khách sạn** (`/hotels`) link alongside **Trang chủ** (`/`) using `::Menu:Hotels` localization (`FR-020`) in `angular/src/app/layout/customer/customer-layout.component.html`
- [X] T015 Register lazy-loaded public routes `'hotels'` (`HotelListComponent`) and `'hotels/:id'` (`HotelDetailComponent`) alongside `''` (`HomeComponent`) inside `CustomerLayoutComponent` children in `angular/src/app/app.routes.ts`
- [X] T016 Run Backend build and execute `PublicHotelDiscoveryDomainServiceTests` (`dotnet build` + `dotnet test --filter PublicHotelDiscoveryDomainServiceTests`) to verify Phase 2 foundation compiles and all domain tests pass

**Checkpoint**: Domain calculations verified by unit tests, public API shell & Angular service/routes ready. User Stories 1, 2, and 3 can now be implemented cleanly.

---

## Phase 3: User Story 1 - Trang Chủ & Tìm kiếm nhanh Khách sạn (Priority: P1) 🎯 MVP

**Goal**: Deliver the real DB-driven **Booking Hotel** Home Page (`/`) with Customer `#990000`/`#000000` branding, Quick Search Bar (Destination/Keyword, Check-in, Check-out, Guests) navigating to `/hotels` with query params, real Featured Active Hotels cards (up to 6, zero mock data, `<bh-empty-state>` when 0 active hotels), and Platform Amenities section.

**Independent Test**: Visit `/` while signed out; confirm spaced `Booking Hotel` brand & `#990000`/`#000000` styling, confirm Featured Hotels match active DB hotels (or empty state when none exist), enter destination + valid dates + guests and click Search to verify navigation to `/hotels` with exact query params, and click any featured hotel card to verify direct navigation to `/hotels/:id`.

- [X] T017 [US1] Finalize `GetFeaturedAsync(int maxCount = 6)` (clamping `maxCount` to `[1..12]`, ordering by `StarRating` desc → `HasBookableRooms` desc → `CreationTime` desc, returning `TotalActiveHotelsCount`, `TotalCitiesCount`, and default 1-night stay window) in `src/BookingHotel.Application/PublicHotels/PublicHotelAppService.cs`
- [X] T018 [US1] Upgrade `HomeComponent` TypeScript logic to remove legacy `SampleRoom` placeholder, align default stay dates to **1 night (`today` → `today + 1 day`)** matching `spec.md` & Backend defaults, inject `PublicHotelService` & `Router`, load real featured hotels + active cities via Signals (`featuredHotels`, `isLoading`, `hasError`, `totalActiveHotels`), validate Check-in/Check-out dates (auto-adjusting `checkOut` when `checkIn >= checkOut`, showing localized error toast if invalid) and navigate to `/hotels` with `{ keyword, checkIn, checkOut, guests }` query params in `angular/src/app/home/home.component.ts`
- [X] T019 [US1] Update `HomeComponent` template to replace existing fixed `"Booking Hotel Experience"` badge with localized `::PublicDiscovery:HeroBadge`, add required red `*` normal-weight labels (`CheckIn`, `CheckOut`, `Guests`), Destination/Hotel keyword input with city datalist suggestions, real **Khách sạn nổi bật** grid (hotel name, star rating, city, address, available room count badge, starting nightly price or localized `"Đang cập nhật giá"`, direct link to `/hotels/:id`), `"Xem tất cả khách sạn"` CTA to `/hotels`, `<bh-loading-spinner>`, `<bh-empty-state>` when 0 hotels, and bilingual Platform Amenities section (zero fixed text, spaced `Booking Hotel`) in `angular/src/app/home/home.component.html`
- [X] T020 [US1] Refine `HomeComponent` responsive stylesheet with Customer Portal `#990000` / `#000000` aesthetic and architectural brand card headers (no broken or fake stock images) in `angular/src/app/home/home.component.scss`
- [X] T021 [US1] Verify US1 compilation (`npx ngc -p tsconfig.app.json --noEmit`) and confirm zero hardcoded strings or mock arrays remain in `angular/src/app/home/`

**Checkpoint**: User Story 1 (Home Page MVP) is fully functional and independently testable.

---

## Phase 4: User Story 2 - Trang Danh Sách Khách Sạn & Bộ lọc Đa tiêu chí (Priority: P1)

**Goal**: Deliver the public Hotel Listing Page (`/hotels`) with multi-criteria filtering (Keyword, dynamic City list, Star Rating 1–5, Min/Max nightly price, Check-in/Check-out dates, Guests), 4 sort options, pagination, URL query-param synchronization, seamless stay-param handover to `/hotels/:id`, and `<bh-empty-state>` with Reset Filters.

**Independent Test**: Open `/hotels` directly or from Home search; verify only `HotelStatus.Operating` hotels appear; test combining City, Star Rating, Price Range, Dates, Guests, and Sort order; reload browser (`F5`) to confirm URL preserves all filters; click a hotel card to verify `checkIn`/`checkOut`/`guests` carry into `/hotels/:id`; test impossible filter combination to confirm `<bh-empty-state>` + Reset Filters button.

- [X] T022 [US2] Implement `GetCitiesAsync()` and `GetListAsync(GetPublicHotelsInput input)` (validating `MinPrice <= MaxPrice`, `MinStarRating <= MaxStarRating`, stay window via `PublicHotelDiscoveryDomainService`; filtering keyword/city/star/price across active hotels while keeping all matching `Operating` hotels visible even if sold out or missing room types per `spec.md` Edge Case 3; computing `AvailableRoomCount` from room types satisfying `MaxOccupancy >= Guests`; sorting by `Default` with `HasBookableRooms` first, `PriceAsc` with null prices last, `PriceDesc` with null prices last, `StarRatingDesc`; returning paged `PublicHotelListResultDto` + `AvailableCities`) in `src/BookingHotel.Application/PublicHotels/PublicHotelAppService.cs`
- [X] T023 [P] [US2] Create `HotelListComponent` TypeScript logic using Angular Signals (`hotels`, `totalCount`, `availableCities`, `isLoading`, `errorMessage`, filter state, `page`, `pageSize = 9`), reactive `ActivatedRoute.queryParamMap` hydration, URL query-param sync via `Router.navigate`, client-side date/range pre-validation with localized `BhToastrService` feedback, `resetFilters()`, and `viewHotelDetail(hotelId)` forwarding `{ checkIn, checkOut, guests }` in `angular/src/app/public/hotels/hotel-list/hotel-list.component.ts`
- [X] T024 [P] [US2] Create `HotelListComponent` responsive template with top stay-search strip (Check-in `*`, Check-out `*`, Guests `*`), collapsible filter sidebar (Keyword, dynamic City select, Star Rating 1–5 selector, Min/Max price inputs, Apply & Reset buttons), result header with total count & 4-option Sort dropdown, hotel cards (name, star rating, city & address, short description, amenity chips, room type / available room count badge, backend starting nightly price or `"Đang cập nhật giá"`, **"Xem chi tiết & Phòng"** button), pagination controls, `<bh-loading-spinner>`, and `<bh-empty-state>` with **Đặt lại bộ lọc** action in `angular/src/app/public/hotels/hotel-list/hotel-list.component.html`
- [X] T025 [P] [US2] Create `HotelListComponent` stylesheet enforcing Customer Portal `#990000` / `#000000` palette, clean white cards, normal-weight dark labels with red `*`, and responsive desktop/tablet/mobile grid in `angular/src/app/public/hotels/hotel-list/hotel-list.component.scss`
- [X] T026 [US2] Verify Backend build (`BookingHotel.Application`, `BookingHotel.HttpApi`) and Angular type-check (`npx ngc -p tsconfig.app.json --noEmit`) after US2 implementation
- [X] T027 [US2] Verify US2 URL query-param sync edge cases (invalid dates in URL fall back cleanly with warning toast, `page` resets to 1 when filters/sort change, zero `0 ₫` price display) in `angular/src/app/public/hotels/hotel-list/hotel-list.component.ts`

**Checkpoint**: User Stories 1 and 2 work seamlessly together and independently.

---

## Phase 5: User Story 3 - Trang Chi Tiết Khách Sạn & Danh Sách Hạng Phòng / Gói Giá (Priority: P1)

**Goal**: Deliver the public Hotel Detail & Rooms Page (`/hotels/:id`) displaying complete public hotel profile, in-place stay criteria recalculation bar, Room-Type-based room listing (area `m²`, standard & max occupancy, room amenities, real available room count — zero physical room numbers exposed), backend-calculated Rate Plan quotes (plus automatic `Standard Base Rate` fallback per Q3, `CTA`/`CTD`/SoldOut/MaxOccupancy handling), graceful unavailable/not-found handling, and the **Stay Selection Summary Modal** (`<bh-modal>`, Q2 Option A — zero fake bookings).

**Independent Test**: Open `/hotels/:id` for an active hotel; verify full hotel info (`ExtraProperties` description, amenities, house rules, check-in/out times, phone, email) and breadcrumb; verify Room Types show real available counts and zero physical room numbers; verify Rate Plan quotes show accurate nightly & stay totals + `Standard Base Rate` fallback when no `HotelRatePlan` is enabled; change dates/guests inline to confirm immediate recalculation and `CTA`/`CTD`/capacity/sold-out disable states; click **Chọn phòng** to open Stay Summary Modal (with Sign In/Register CTA when anonymous and zero booking creation); open an invalid or suspended hotel ID to verify graceful Not Found state with back button to `/hotels`.

- [X] T028 [US3] Implement `GetDetailAsync(Guid id, GetPublicHotelDetailInput input)` (returning `EntityNotFoundException` when hotel does not exist, belongs to deleted tenant, or `Status != HotelStatus.Operating`; mapping public profile + `ExtraProperties` `Description`/`AmenitiesJson`/`HouseRules`; computing per-`RoomType` availability & rate plan quotes via `PublicHotelDiscoveryDomainService`; strictly excluding all physical `RoomNumber`/`Room.Id` and internal fields) in `src/BookingHotel.Application/PublicHotels/PublicHotelAppService.cs`
- [X] T029 [P] [US3] Create `HotelDetailComponent` TypeScript logic using Angular Signals (`hotel`, `isLoading`, `notFound`, `stayCriteria`, `selectedSummary`, `isSummaryModalOpen`), reading `:id` param and `checkIn`/`checkOut`/`guests` query params, handling inline stay criteria update (validating dates/guests, syncing URL query params, reloading `PublicHotelService.getDetail`), `openSelectionSummary(roomType, quote)`, `closeSelectionSummary()`, and auth state awareness (`AuthService.isAuthenticated`) for Sign In/Register prompt in `angular/src/app/public/hotels/hotel-detail/hotel-detail.component.ts`
- [X] T030 [P] [US3] Create `HotelDetailComponent` template featuring breadcrumb (`Trang chủ / Danh sách khách sạn / <Tên KS>`), Hotel Overview Hero & Info Grid (star rating, address, city, phone, email, standard check-in/out times, description, amenities chips, house rules), sticky Stay Criteria Bar (Check-in `*`, Check-out `*`, Guests `*`, Update button), Room Types section (area `m²`, standard & max occupancy, amenities chips, available count badge `"Còn X phòng"` / `"Hết phòng"`, never showing room numbers), Rate Plan Quote rows per Room Type (plan name or localized `"Giá tiêu chuẩn"`, breakfast & cancellation policy badges, average/night & total stay price for N nights, `CTA`/`CTD`/SoldOut/MaxOccupancy reason badges, **"Chọn phòng"** button disabled when `!isAvailableForSelection`), `<bh-empty-state>` when 0 room types or hotel not found/unavailable (with back to `/hotels` button), and `<bh-modal>` **Tóm tắt lựa chọn lưu trú** (displaying server-calculated summary, next-phase checkout notice, and Sign In/Register links when unauthenticated — zero fake booking creation) in `angular/src/app/public/hotels/hotel-detail/hotel-detail.component.html`
- [X] T031 [P] [US3] Create `HotelDetailComponent` stylesheet with Customer Portal `#990000` / `#000000` styling, clean room-type cards, responsive rate-plan quote table (stacking cleanly on mobile), and polished summary modal layout in `angular/src/app/public/hotels/hotel-detail/hotel-detail.component.scss`
- [X] T032 [US3] Verify Backend build (`BookingHotel.Application`, `BookingHotel.HttpApi`) and Angular strict compile (`npx ngc -p tsconfig.app.json --noEmit`) after US3 implementation
- [X] T033 [US3] Audit `PublicHotelDetailDto` and `PublicHotelAppService.GetDetailAsync` against `SC-006` (confirm zero occurrences of `RoomNumber`, `ManagerName`, `TenantId`, `GuestFullName`, `FrontdeskNotes`, or `PricingAuditLog` in any public response) in `src/BookingHotel.Application/PublicHotels/PublicHotelAppService.cs`
- [X] T034 [US3] Verify graceful handling of `404` / unavailable hotel responses in `HotelDetailComponent` (suppresses generic scary crash, displays clean localized unavailable state + button returning to `/hotels`) in `angular/src/app/public/hotels/hotel-detail/hotel-detail.component.ts`

**Checkpoint**: All 3 Customer Discovery pages (Home, Hotel Listing, Hotel Detail & Rooms) are complete and independently functional.

---

## Phase 6: Polish, Compliance Audit & Final Verification

**Purpose**: Cross-cutting quality gates across all 3 pages (Zero Fixed Text, Zero Mock Data, Brand Naming `Booking Hotel`, Required Field `*` rule, full Backend & Angular production builds, Domain tests, and roadmap status update).

- [X] T035 [P] Audit all RM-013 Angular templates (`home.component.html`, `hotel-list.component.html`, `hotel-detail.component.html`, `customer-layout.component.html`) and TypeScript files for zero fixed text, spaced `Booking Hotel` branding, Customer `#990000`/`#000000` theme compliance, and normal-weight dark labels with red `*` on required inputs
- [X] T036 [P] Verify 100% key parity across `src/BookingHotel.Domain.Shared/Localization/BookingHotel/vi.json`, `src/BookingHotel.Domain.Shared/Localization/BookingHotel/en.json`, and `angular/src/app/shared/localization/fallback-localizations.ts` (zero missing keys or invalid JSON)
- [X] T037 Run full Backend verification: build `BookingHotel.Domain`, `BookingHotel.Application.Contracts`, `BookingHotel.Application`, `BookingHotel.HttpApi`, and execute all tests in `test/BookingHotel.Domain.Tests/BookingHotel.Domain.Tests.csproj`
- [X] T038 Run full Frontend verification: `npx ngc -p tsconfig.app.json --noEmit` and production `npm run build` in `angular/`
- [X] T039 Update RM-013 status in `d:\DFT\Booking_Hotel\docs\roadmap.md` upon full implementation and quickstart verification completion

---

## Dependencies & Execution Order

### Phase Dependencies
- **Phase 1 (Setup)**: Starts immediately; `T002`, `T003`, `T004` run in parallel with/after `T001`.
- **Phase 2 (Foundational)**: Depends on Phase 1. BLOCKS all user stories (`T005` → `T006`, `T007`/`T008` → `T009` → `T010` → `T011`; `T012`/`T013` parallel with Backend; `T014`/`T015` → `T016`).
- **Phase 3 (US1 - Home Page)**, **Phase 4 (US2 - Hotel Listing)**, **Phase 5 (US3 - Hotel Detail & Rooms)**: All depend on Phase 2 completion. Can be delivered sequentially (`US1 → US2 → US3`) or in parallel on separate Angular component folders (`home/`, `public/hotels/hotel-list/`, `public/hotels/hotel-detail/`).
- **Phase 6 (Polish & Verification)**: Depends on Phases 3, 4, and 5 completion.

### Parallel Opportunities
- **Phase 1**: `T002`, `T003`, `T004` (3 different localization files) in parallel.
- **Phase 2**: `T007`, `T008`, `T012`, `T013` in parallel once `T001` completes.
- **Phase 4 (US2)**: `T023`, `T024`, `T025` (TS, HTML, SCSS) written in parallel after `T022`.
- **Phase 5 (US3)**: `T029`, `T030`, `T031` (TS, HTML, SCSS) written in parallel after `T028`.
- **Phase 6**: `T035` and `T036` audits run in parallel before final builds `T037` and `T038`.

### Parallel Example: User Story 2
```text
# After T022 (PublicHotelAppService.GetListAsync + GetCitiesAsync):
T023 [P] [US2] HotelListComponent TS  -> angular/src/app/public/hotels/hotel-list/hotel-list.component.ts
T024 [P] [US2] HotelListComponent HTML -> angular/src/app/public/hotels/hotel-list/hotel-list.component.html
T025 [P] [US2] HotelListComponent SCSS -> angular/src/app/public/hotels/hotel-list/hotel-list.component.scss
```

---

## Implementation Strategy

### MVP First (User Story 1)
1. Complete **Phase 1 (Setup)** + **Phase 2 (Foundational)** → Backend Domain Service verified with unit tests & Public API endpoints live.
2. Complete **Phase 3 (US1 - Home Page)** → Real DB-driven Home Page with featured active hotels and working search redirect.
3. Incrementally add **Phase 4 (US2 - Hotel Listing)** → Multi-criteria filtering, sorting, pagination & URL state.
4. Complete **Phase 5 (US3 - Hotel Detail & Rooms)** → Full hotel profile, Room-Type availability, Rate Plan quotes + Standard Base Rate fallback, and Stay Selection Summary Modal.
5. Finish **Phase 6 (Polish & Verification)** → Bilingual parity, security audit, full Backend tests & Angular production `npm run build`.

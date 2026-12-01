# Tasks: Thanh Tìm Kiếm Khách Sạn Hợp Nhất 3 Ô & Bảo Toàn Phiên Tìm Kiếm (`014-unified-hotel-search-bar`)

**Input**: Design documents from `/specs/014-unified-hotel-search-bar/`  
**Prerequisites**: [plan.md](./plan.md), [spec.md](./spec.md), [research.md](./research.md), [data-model.md](./data-model.md), [contracts/unified-search-bar-contracts.md](./contracts/unified-search-bar-contracts.md), [quickstart.md](./quickstart.md)  
**Database Migrations**: None required (zero EF Core schema changes)  
**Tests**: Domain unit tests in `test/BookingHotel.Domain.Tests/` are mandatory per Project Constitution Principle V for multi-room availability & capacity rules.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies on incomplete tasks)
- **[Story]**: User story label (`[US1]`, `[US2]`, `[US3]`) — applied exclusively to User Story phases
- All file paths are relative to `BookingHotel/` repository root (`d:\DFT\Booking_Hotel\BookingHotel\`)

---

## Phase 1: Setup (Shared Enums & Bilingual Localization)

**Purpose**: Extend shared enums and add 100% bilingual VI/EN localization keys for the 3-box unified search bar, calendar range picker, guest/room stepper, validation toasts, and `InsufficientRooms` reason.

- [X] T001 Add `InsufficientRooms = 6` to `PublicRateUnavailableReason` enum in `src/BookingHotel.Domain.Shared/PublicHotels/PublicHotelEnums.cs`
- [X] T002 [P] Add Vietnamese localization keys (`BookingHotel:PublicInvalidRoomCount`, `PublicDiscovery:SearchDestinationLabel`, `PublicDiscovery:SearchDestinationPlaceholder`, `PublicDiscovery:SearchDateRangeLabel`, `PublicDiscovery:SearchGuestsRoomsLabel`, `PublicDiscovery:SearchHotelsButton`, `PublicDiscovery:DestinationRequiredToast`, `PublicDiscovery:AdultsLabel`, `PublicDiscovery:AdultsSublabel`, `PublicDiscovery:ChildrenLabel`, `PublicDiscovery:ChildrenSublabel`, `PublicDiscovery:RoomsLabel`, `PublicDiscovery:RoomsSublabel`, `PublicDiscovery:AdultsShort`, `PublicDiscovery:ChildrenShort`, `PublicDiscovery:RoomsShort`, `PublicDiscovery:CalendarSelectCheckIn`, `PublicDiscovery:CalendarSelectCheckOut`, `PublicDiscovery:CalendarDone`, `PublicDiscovery:PopularDestinations`, `PublicDiscovery:ReasonInsufficientRooms`, `PublicDiscovery:RoomsCountOption`, `PublicDiscovery:RoomSingleOption`) in `src/BookingHotel.Domain.Shared/Localization/BookingHotel/vi.json`
- [X] T003 [P] Add matching English localization keys (100% key parity with `vi.json`, spaced brand `Booking Hotel`) in `src/BookingHotel.Domain.Shared/Localization/BookingHotel/en.json`
- [X] T004 [P] Synchronize VI and EN fallback localization keys for all 014 search bar keys in `angular/src/app/shared/localization/fallback-localizations.ts`

---

## Phase 2: Foundational (Backend Multi-Room Engine, Unit Tests, DTOs, Session Service & Reusable `<bh-hotel-search-bar>`)

**Purpose**: Core Backend multi-room availability engine + DTOs + Domain unit tests, Angular session lifecycle service, and the reusable 3-box `<bh-hotel-search-bar>` component shared by Home and Hotel Listing.

**⚠️ CRITICAL**: Complete all Phase 2 tasks before integrating User Stories 1, 2, and 3.

- [X] T005 Extend `PublicHotelDiscoveryDomainService` (`NormalizedStayWindow` with `Rooms` `[1..10]` default `1`, invariant `Rooms <= Guests` throwing `BookingHotel:PublicInvalidRoomCount`, and `MinRequiredOccupancyPerRoom = ceil(Guests / Rooms)`; `PublicRoomTypeAvailabilityResult` with `HasEnoughRooms = AvailableRoomCount >= stayWindow.Rooms` and `IsCapacitySufficient = roomType.MaxOccupancy >= MinRequiredOccupancyPerRoom`; `BuildRatePlanQuotes` returning `PublicRateUnavailableReason.InsufficientRooms` when `AvailableRoomCount > 0 && AvailableRoomCount < stayWindow.Rooms`) in `src/BookingHotel.Domain/PublicHotels/PublicHotelDiscoveryDomainService.cs`
- [X] T006 Add Domain unit tests covering `Rooms` validation (`< 1`, `> 10`, `Rooms > Guests`), multi-room occupancy split (`4 guests / 2 rooms` matching `MaxOccupancy = 2` room type), and `PublicRateUnavailableReason.InsufficientRooms` in `test/BookingHotel.Domain.Tests/PublicHotels/PublicHotelDiscoveryDomainServiceTests.cs`
- [X] T007 [P] Add `[Range(1, 10)] public int? Rooms { get; set; }` to `GetPublicHotelsInput` and `GetPublicHotelDetailInput`, and `public int Rooms { get; set; }` to `PublicHotelListResultDto` and `PublicHotelDetailDto` in `src/BookingHotel.Application.Contracts/PublicHotels/Dtos/GetPublicHotelsInput.cs`, `src/BookingHotel.Application.Contracts/PublicHotels/Dtos/GetPublicHotelDetailInput.cs`, and `src/BookingHotel.Application.Contracts/PublicHotels/Dtos/PublicHotelDtos.cs`
- [X] T008 Update `PublicHotelAppService` (`GetListAsync`, `GetDetailAsync`, `BuildHotelSummariesAsync`) to pass `input.Rooms` into `NormalizeStayWindow`, populate `Rooms` on response DTOs, and compute hotel-level `HasBookableRooms` requiring `availableRoomCount >= stayWindow.Rooms` AND combined available room capacity `>= stayWindow.Guests` in `src/BookingHotel.Application/PublicHotels/PublicHotelAppService.cs`
- [X] T009 [P] Extend TypeScript models (`PublicRateUnavailableReason.InsufficientRooms = 6`, `rooms?: number` on inputs/outputs, and new `UnifiedHotelSearchCriteria` interface `{ destination, checkInDate, checkOutDate, adults, children, rooms }`) in `angular/src/app/public/models/public-hotel.models.ts`
- [X] T010 [P] Update `PublicHotelService` (`getList` and `getDetail`) to forward `rooms` query parameter when provided in `angular/src/app/public/services/public-hotel.service.ts`
- [X] T011 [P] Create `ListingSearchSessionService` backed by tab-scoped `window.sessionStorage` (`key = 'bh_hotel_listing_search_session_v1'`) with `save(criteria)`, `load()` (defensive JSON parsing, sanitizing past/invalid dates to `today` → `today + 1 day`, clamping `adults 1..20`, `children 0..10`, `adults + children <= 20`, `rooms 1..min(10, adults)`), `clear()`, and `createDefaultCriteria()` in `angular/src/app/public/services/listing-search-session.service.ts`
- [X] T012 Create reusable standalone component `BhHotelSearchBarComponent` (`<bh-hotel-search-bar>`) TypeScript logic supporting `variant: 'hero' | 'compact'`, `criteria` input, `availableCities` real DB suggestions input, `requireDestination = true` (mandatory Box 1 validation with localized toast + auto-focus), bilingual `Intl.DateTimeFormat` range formatter synced with active ABP language, dual-month interactive calendar range picker (disabling `< today`, enforcing `1..60` nights, hover range preview), Guests & Rooms stepper (`adults 1..20`, `children 0..10`, `adults + children <= 20`, `rooms 1..min(10, adults)`), and `@HostListener` click-outside / `Escape` popover dismissal in `angular/src/app/public/components/hotel-search-bar/bh-hotel-search-bar.component.ts`
- [X] T013 [P] Create `BhHotelSearchBarComponent` HTML template implementing the 3-box unified horizontal layout (`hero` variant matching Screenshot 2 + `compact` variant matching Screenshot 3), crisp **Bootstrap Icons** (`bi bi-geo-alt`, `bi bi-calendar3`, `bi bi-people`, `bi bi-search`, `bi bi-x-lg`), normal-weight dark labels with red `*` (`<span class="text-danger">*</span>`) for all 3 required fields, destination suggestions dropdown + clear button, 2-month calendar range popover, and Guests/Rooms stepper popover in `angular/src/app/public/components/hotel-search-bar/bh-hotel-search-bar.component.html`
- [X] T014 [P] Create `BhHotelSearchBarComponent` SCSS stylesheet styled strictly in Booking Hotel Customer Portal concept (`#990000` Deep Red + `#000000` Black + clean white bar, range selection tint `rgba(153, 0, 0, 0.12)`, normal-weight `#1e293b` labels, responsive stacking on mobile/tablet) in `angular/src/app/public/components/hotel-search-bar/bh-hotel-search-bar.component.scss`
- [X] T015 Build Backend (`BookingHotel.Application`, `BookingHotel.HttpApi`, `BookingHotel.Domain.Tests`) and execute `PublicHotelDiscoveryDomainServiceTests` to verify Phase 2 foundation compiles and passes all unit tests

**Checkpoint**: Multi-room Backend verified by unit tests, `ListingSearchSessionService` and `<bh-hotel-search-bar>` ready for integration.

---

## Phase 3: User Story 1 - Tìm kiếm khách sạn bằng thanh 3 ô hợp nhất trên Trang Chủ (Priority: P1) 🎯 MVP

**Goal**: Replace the old 4-field Home search card (and its broken `[X]` icons) with the unified 3-box `<bh-hotel-search-bar variant="hero">`, enforce mandatory Destination input on Search, persist validated criteria into `ListingSearchSessionService`, and navigate cleanly to `/hotels`.

**Independent Test**: Open `/`; verify unified 3-box bar renders with crisp icons and `#990000`/`#000000` styling; click Search with empty Destination to verify validation toast + focus + no navigation; fill Destination, select a multi-night range in Box 2 calendar, adjust Adults/Children/Rooms in Box 3, click Search, and confirm navigation to clean `/hotels` with all 3 values pre-populated and filtered results loaded.

- [X] T016 [US1] Upgrade `HomeComponent` TypeScript logic to import `BhHotelSearchBarComponent` and `ListingSearchSessionService`, initialize default 3-box `searchCriteria`, handle `onSearchSubmit(criteria)` by calling `listingSearchSession.save(criteria)` and navigating to `/hotels` (clean URL), and forward stay dates/guests/rooms when clicking a featured hotel card in `angular/src/app/home/home.component.ts`
- [X] T017 [US1] Replace the legacy 4-input search card in `HomeComponent` template with `<bh-hotel-search-bar variant="hero" [criteria]="searchCriteria" [availableCities]="availableCities()" [requireDestination]="true" (searchSubmit)="onSearchSubmit($event)">` (keeping Featured Hotels & Platform Amenities sections intact with zero fixed text) in `angular/src/app/home/home.component.html`
- [X] T018 [US1] Refine `HomeComponent` stylesheet for the unified 3-box hero search bar container (`overflow: visible` so calendar & guest popovers render cleanly above the featured hotels section without clipping) in `angular/src/app/home/home.component.scss`
- [X] T019 [US1] Verify US1 compilation (`npx ngc -p tsconfig.app.json --noEmit`) and confirm zero broken FontAwesome icon classes remain in `HomeComponent`

**Checkpoint**: User Story 1 (Home unified 3-box search bar MVP) is complete and independently testable.

---

## Phase 4: User Story 2 - Bảo toàn phiên tìm kiếm khi làm mới trang, tự xóa khi rời/đóng trang & mở Chi tiết ở tab mới (Priority: P1)

**Goal**: Implement the exact persistence lifecycle on Hotel Listing Page (`/hotels`): preserve 100% of all 3 search boxes & results across `F5` reload while on `/hotels`, clear session storage immediately in `ngOnDestroy()` when leaving `/hotels` (or automatically on tab close), keep `/hotels` URL clean of stale search params, and open Hotel Detail (`/hotels/:id`) in a **new browser tab** (`target="_blank"`) when clicking any hotel card on `/hotels`.

**Independent Test**: Submit a search from `/` to `/hotels` → press `F5` and confirm all 3 boxes + results remain intact → click a hotel card and confirm `/hotels/:id` opens in a new tab while `/hotels` tab stays untouched → navigate from `/hotels` to `/` then back to `/hotels` and confirm old search criteria are cleared to clean defaults → close tab and reopen `/hotels` in a new tab and confirm old criteria are gone.

- [X] T020 [US2] Refactor `HotelListComponent` TypeScript lifecycle to load initial 3-box state from `ListingSearchSessionService.load()` (falling back to `createDefaultCriteria()` on direct clean `/hotels` visit), strip search query params from `/hotels` URL, clear `ListingSearchSessionService.clear()` inside `ngOnDestroy()` whenever the user navigates away from `/hotels`, and open Hotel Detail in a **new browser tab** (`window.open(url, '_blank', 'noopener')` with `?checkIn=...&checkOut=...&guests=...&rooms=...`) in `viewHotelDetail(hotelId)` in `angular/src/app/public/hotels/hotel-list/hotel-list.component.ts`
- [X] T021 [US2] Replace the old 4-field search card in `HotelListComponent` header with `<bh-hotel-search-bar variant="compact" [criteria]="searchCriteria()" [availableCities]="availableCities()" [requireDestination]="true" (searchSubmit)="onSearchBarSubmit($event)">` and update hotel cards to display clear `rooms`-aware availability status (`hasBookableRooms`, `availableRoomCount`) in `angular/src/app/public/hotels/hotel-list/hotel-list.component.html`
- [X] T022 [P] [US2] Refine `HotelListComponent` stylesheet to style the compact 3-box search bar container cleanly (`overflow: visible` for popovers, responsive spacing on mobile/tablet) in `angular/src/app/public/hotels/hotel-list/hotel-list.component.scss`
- [X] T023 [US2] Update `resetFilters()` in `HotelListComponent` to call `listingSearchSession.clear()`, reset `searchCriteria` to clean defaults (`destination = ''`, 1 night, `2 adults, 0 children, 1 room`), reset sidebar filters/sort/page, and reload all operating hotels in `angular/src/app/public/hotels/hotel-list/hotel-list.component.ts`
- [X] T024 [US2] Verify US2 compilation (`npx ngc -p tsconfig.app.json --noEmit`) and double-check that `HotelListComponent` never triggers `ngOnDestroy` on filter/sort/page changes (same component instance) while always clearing session on route exit

**Checkpoint**: User Stories 1 and 2 work together with exact reload/leave/close persistence and new-tab Hotel Detail behavior.

---

## Phase 5: User Story 3 - Cập nhật trực tiếp tìm kiếm trên Trang Danh Sách & Đồng bộ Trang Chi Tiết (Priority: P2)

**Goal**: Enable live editing of all 3 boxes directly on `/hotels` (updating `ListingSearchSessionService` and results immediately so subsequent `F5` reloads keep the updated criteria) and ensure the new-tab Hotel Detail page (`/hotels/:id`) reads, displays, and recalculates with the `rooms` parameter and `InsufficientRooms` badge.

**Independent Test**: On `/hotels`, update Destination, Date Range, and Guests/Rooms via the top 3-box bar and click `Tìm khách sạn` → verify results update immediately → press `F5` and verify the newly updated values persist → click a hotel card to open `/hotels/:id` in a new tab and verify `rooms`, `guests`, `checkIn`, `checkOut`, and `InsufficientRooms` messaging work accurately.

- [X] T025 [US3] Implement `onSearchBarSubmit(updated: UnifiedHotelSearchCriteria)` in `HotelListComponent` to update `searchCriteria` signal, persist immediately via `listingSearchSession.save(updated)`, reset `page = 1`, synchronize sidebar `city` if cleared, and re-fetch `PublicHotelService.getList(...)` with `keyword`, `checkInDate`, `checkOutDate`, `guests = adults + children`, and `rooms` in `angular/src/app/public/hotels/hotel-list/hotel-list.component.ts`
- [X] T026 [P] [US3] Update `HotelDetailComponent` TypeScript logic to read/sync optional `rooms` query param (`1..10`, default `1`, `rooms <= guests`), pass `rooms` into `PublicHotelService.getDetail(...)`, and map `PublicRateUnavailableReason.InsufficientRooms` to `::PublicDiscovery:ReasonInsufficientRooms` in `angular/src/app/public/hotels/hotel-detail/hotel-detail.component.ts`
- [X] T027 [P] [US3] Update `HotelDetailComponent` template stay criteria bar to include a **Rooms** selector (`1..min(10, guests)`) with normal-weight dark label & red `*` (`<span class="text-danger">*</span>`) and show requested rooms count in the stay summary badge & modal in `angular/src/app/public/hotels/hotel-detail/hotel-detail.component.html`
- [X] T028 [US3] Verify US3 compilation (`npx ngc -p tsconfig.app.json --noEmit`) and verify bilingual switching (VI ↔ EN) re-formats Box 2 dates and Box 3 guest/room summaries without losing entered values

**Checkpoint**: All 3 user stories are complete and independently testable.

---

## Phase 6: Polish, Compliance Audit & Final Verification

**Purpose**: Final cross-cutting audit (zero fixed text, zero broken icons, zero mock data, 100% VI/EN key parity, Backend build & Domain unit tests, Angular production `npm run build`).

- [X] T029 [P] Audit all modified Angular templates (`bh-hotel-search-bar.component.html`, `home.component.html`, `hotel-list.component.html`, `hotel-detail.component.html`) for zero fixed text, spaced `Booking Hotel` brand, `#990000`/`#000000` theme, normal-weight labels with red `*`, and crisp `bi-*` icons (zero broken `[X]` icons)
- [X] T030 [P] Verify 100% JSON validity and key parity across `vi.json`, `en.json`, and `fallback-localizations.ts`
- [X] T031 Run full Backend build (`BookingHotel.Application`, `BookingHotel.HttpApi`, `BookingHotel.Domain.Tests`) and execute all tests in `test/BookingHotel.Domain.Tests/BookingHotel.Domain.Tests.csproj`
- [X] T032 Run Angular strict type-check (`npx ngc -p tsconfig.app.json --noEmit`) and production bundle build (`npm run build`) in `angular/`

---

## Dependencies & Execution Order

### Phase Dependencies
- **Phase 1 (Setup)**: Starts immediately; `T002`, `T003`, `T004` run in parallel with/after `T001`.
- **Phase 2 (Foundational)**: Depends on Phase 1. BLOCKS all user stories (`T005` → `T006` + `T008`; `T007`, `T009`, `T010`, `T011`, `T013`, `T014` parallelizable).
- **Phase 3 (US1)**, **Phase 4 (US2)**, **Phase 5 (US3)**: Depend on Phase 2 completion (`US2` & `US3` share `HotelListComponent`, so execute `T020`–`T024` then `T025`; `T026`/`T027` on `HotelDetailComponent` can run in parallel!).
- **Phase 6 (Polish & Verification)**: Depends on Phases 3, 4, and 5 completion.

### Parallel Opportunities
- **Phase 1**: `T002`, `T003`, `T004` (all 3 localization files) in parallel.
- **Phase 2**: `T007` (Backend DTOs), `T009`/`T010`/`T011` (Angular models & services), and `T012`/`T013`/`T014` (`<bh-hotel-search-bar>` TS/HTML/SCSS) in parallel.
- **Phase 5**: `T026` & `T027` (`HotelDetailComponent`) in parallel with `T025` (`HotelListComponent`).
- **Phase 6**: `T029` & `T030` audits in parallel before `T031` & `T032`.

---

## Implementation Strategy

### MVP First (User Story 1)
1. Complete **Phase 1 (Setup)** + **Phase 2 (Foundational)** → Multi-room Backend verified + `<bh-hotel-search-bar>` & `ListingSearchSessionService` built.
2. Complete **Phase 3 (US1)** → Unified 3-box search bar live on Home Page.
3. Complete **Phase 4 (US2)** → Exact `F5` persistence, leave/close auto-clear, and new-tab Hotel Detail on `/hotels`.
4. Complete **Phase 5 (US3)** → Live search editing on `/hotels` + `rooms` support on `/hotels/:id`.
5. Complete **Phase 6** → Full Domain tests, Angular production build, and compliance audit.

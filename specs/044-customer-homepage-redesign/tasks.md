# Tasks: Thiết Kế Lại Trang Chủ Khách Hàng (RM-044)

**Input**: Design documents from `/specs/044-customer-homepage-redesign/`  
**Prerequisites**: `plan.md`, `spec.md` (`Q1: B`, `Q2: A`, `Q3: A`), `research.md`, `data-model.md`, `contracts/public-homepage.contract.md`, `quickstart.md`

**Tests**: Included in Phase 7 per `plan.md` & `quickstart.md` (Backend EF Core integration tests + Angular Vitest unit tests).

**Organization**: Tasks are grouped by user story (`US1`–`US4`) with explicit dependency order and parallelizable `[P]` markers.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies on incomplete tasks)
- **[Story]**: User story traceability label (`[US1]`, `[US2]`, `[US3]`, `[US4]`)
- All file paths are exact paths from repository root `d:\DFT\Booking_Hotel\`

---

## Phase 1: Setup (Bilingual Localization Keys)

**Purpose**: Prepare all new Vietnamese & English i18n keys (Zero Hardcoded Text — Constitution Article V; spaced `Booking Hotel` — Article VIII) before building UI sections.

- [X] T001 [P] Add RM-044 Vietnamese localization keys (`Home:DestinationsBadge`, `Home:DestinationsTitle`, `Home:DestinationsSubtitle`, `Home:DestinationHotelCount`, `Home:DestinationPriceFrom`, `Home:CityTabAll`, `Home:FeaturedCityEmpty`, `Home:TrustTitle`, `Home:TrustSubtitle`, `Home:TrustPriceTitle`, `Home:TrustPriceDesc`, `Home:TrustLockTitle`, `Home:TrustLockDesc`, `Home:TrustDealsTitle`, `Home:TrustDealsDesc`, `Home:TrustReviewsTitle`, `Home:TrustReviewsDesc`) in `BookingHotel/src/BookingHotel.Domain.Shared/Localization/BookingHotel/vi.json`
- [X] T002 [P] Add matching RM-044 English localization keys (exact 1–1 parity with `vi.json`, brand name always spaced as `Booking Hotel`) in `BookingHotel/src/BookingHotel.Domain.Shared/Localization/BookingHotel/en.json`
- [X] T003 Run `npm run sync:i18n` in `BookingHotel/angular/` to update `BookingHotel/angular/src/app/shared/localization/fallback-localizations.ts` (depends on `T001`, `T002`)

---

## Phase 2: Foundational (Read-Only Backend DTO Extension & Angular Service Contract)

**Purpose**: Extend `GET /api/app/public/hotels/featured` with backward-compatible `PopularDestinations` real city aggregations, optional `city` query parameter, and `Q3: A` ranking (0 EF Core Migrations).

**⚠️ CRITICAL**: Must complete before User Story 2 city quick-filter tabs & popular destinations UI can consume live data.

- [X] T004 [P] Add `PublicPopularDestinationDto` (`City` non-empty trimmed, `HotelCount >= 1`, `StartingNightlyPrice >= 0 | null`, `ThumbnailUrl`) and `PopularDestinations` (`List<PublicPopularDestinationDto>`) to `PublicFeaturedHotelsDto` in `BookingHotel/src/BookingHotel.Application.Contracts/PublicHotels/Dtos/PublicHotelDtos.cs`
- [X] T005 Extend `IPublicHotelAppService.GetFeaturedAsync(int maxCount = 6, string? city = null)` signature in `BookingHotel/src/BookingHotel.Application.Contracts/PublicHotels/IPublicHotelAppService.cs` (depends on `T004`)
- [X] T006 Implement platform-wide `PopularDestinations` aggregation (grouped case-insensitively by trimmed `City` with canonical display name `g.First().City.Trim()`, ordered `HotelCount DESC`, `City ASC`, max `8` destinations, safe nullable min nightly price returning `null` when unpriced — `F2`, highest-rated primary thumbnail, and explicit empty `PopularDestinations` initialization on `operatingHotels.Count == 0` early return — `F2`), optional case-insensitive `city` filter, and `Q3: A` ranking (`HasBookableRooms DESC → ReviewScore DESC → ReviewCount DESC → StarRating DESC → CreationTime DESC → Name ASC`, `maxCount` clamped `1..12`) in `BookingHotel/src/BookingHotel.Application/PublicHotels/PublicHotelAppService.cs` (depends on `T005`)
- [X] T007 Expose `[FromQuery] string? city = null` on `GET /api/app/public/hotels/featured` in `BookingHotel/src/BookingHotel.HttpApi/Controllers/PublicHotels/PublicHotelController.cs` (depends on `T005`)
- [X] T008 [P] Add `PublicPopularDestinationDto` TypeScript interface and `popularDestinations?: PublicPopularDestinationDto[]` to `PublicFeaturedHotelsDto` in `BookingHotel/angular/src/app/public/models/public-hotel.models.ts`
- [X] T009 Extend `PublicHotelService.getFeatured(maxCount = 6, city?: string | null)` to pass optional trimmed `city` query parameter in `BookingHotel/angular/src/app/public/services/public-hotel.service.ts` (depends on `T008`)

**Checkpoint**: Backend & Angular API contracts ready — zero DB migrations, 100% backward-compatible.

---

## Phase 3: User Story 1 — Compact Conversion-First Hero & Unified Search Bar (Priority: P1) 🎯 MVP

**Goal**: Deliver a sleek, compact Conversion-First OTA Hero (`Q1: B`) in `#990000` / `#111111` / `#FFFFFF` that surfaces real hotel/city stat pills and the elevated 3-box `BhHotelSearchBarComponent` cleanly above the fold on both Desktop and Mobile (`0px` horizontal overflow).

**Independent Test**: Open `/` on Desktop (`1440px`) and Mobile (`375px`) → Hero is compact and high-contrast, search bar submits cleanly to `/hotels` preserving criteria, and `0px` horizontal overflow occurs.

### Implementation for User Story 1

- [X] T010 [US1] Redesign Section 1 (Compact Hero headline, concise subtitle, real `totalActiveHotelsCount`/`totalCitiesCount` stat pills omitted when `0`, and elevated `BhHotelSearchBarComponent[variant="hero"]`) in `BookingHotel/angular/src/app/home/home.component.html`
- [X] T011 [US1] Style Compact Conversion-First Hero (`#111111 → #3b0606 → #7a0000` gradient, tight vertical rhythm on Desktop & `< 992px` Mobile, clean elevated search card, zero overflow) in `BookingHotel/angular/src/app/home/home.component.scss`

**Checkpoint**: User Story 1 (MVP Hero + Search) is visually sharp and ready.

---

## Phase 4: User Story 2 — Popular Destinations & Featured Hotels with City Quick-Filter Tabs (`Q3: A`) (Priority: P1)

**Goal**: Showcase real active cities with exact hotel counts & representative thumbnails (Section 3) and `RM-036`-aligned Featured Hotel cards with City Quick-Filter Tabs, Wishlist heart toggle (`RM-037`), verified guest review badge (`RM-033`), real lowest nightly price (`RM-031`), 3-column Desktop grid, and smooth horizontal `scroll-snap` rails on Mobile (Section 4).

**Independent Test**: Click a Popular Destination card → navigates to `/hotels` pre-filtered to that city; click a City Quick-Filter tab → Featured Hotels updates from API/cache; click Wishlist heart → toggles favorite & updates header badge without opening hotel detail; hotels with 0 reviews never show `0.0/5`.

### Implementation for User Story 2

- [X] T012 [US2] Upgrade `HomeComponent` logic with `popularDestinations`, `selectedCityTab`, `isSwitchingCityTab`, `featuredByCityCache` (`Map<string, PublicHotelSummaryDto[]>` cleared on `loadHomeData()` retry — `F4`), monotonic `cityRequestSeq` race guard in `selectCityTab(city)` (`F3`), graceful error toast keeping destinations/tabs intact on city-tab failure (`F1`), `exploreDestination(city)`, `CustomerWishlistService` (`ensureLoaded()` on `ngOnInit` — `F4`, plus `toggle()` with `$event.stopPropagation()`), `formatShortCityName`, and review rating label helper in `BookingHotel/angular/src/app/home/home.component.ts`
- [X] T013 [US2] Implement Section 3 (Popular Destinations cards auto-hidden when empty) and Section 4 (Featured Hotels with `All` + real city quick-filter tabs, `RM-036`-aligned cards featuring `16:10` image, Wishlist heart button, verified review badge hidden when `reviewCount === 0`, policy micro-badges reusing existing keys `::PublicDiscovery:PolicyFreeCancellation`, `::PublicDiscovery:PolicyBreakfastIncluded`, `::PublicDiscovery:PolicyPayAtHotel` — `F1`, real `RM-031` nightly price, and View All CTA) in `BookingHotel/angular/src/app/home/home.component.html`
- [X] T014 [US2] Style Popular Destinations cards, City Quick-Filter pill bar, `RM-036`-aligned Featured Hotel cards (zero `.text-secondary` purple drift, explicit `#0f172a`/`#64748b` slate palette), 3-column Desktop grid, and `< 768px` native CSS horizontal `scroll-snap` carousels in `BookingHotel/angular/src/app/home/home.component.scss`

**Checkpoint**: Core Homepage discovery journey (Hero + Destinations + City-filtered Featured Hotels + Wishlist) is fully functional.

---

## Phase 5: User Story 3 — Platform Deals Highlight Section (`RM-041`) (Priority: P2)

**Goal**: Present active Platform Promotions (`RM-041`) in crisp voucher-ticket cards with direct claim into Customer Wallet, auto-hiding cleanly when no deals are active, and swiping horizontally on Mobile.

**Independent Test**: With active platform deals, verify discount/cap/date rendering and direct claim (logged-in Customer) or login redirect (Guest); with 0 deals, section is completely hidden.

### Implementation for User Story 3

- [X] T015 [US3] Redesign Section 2 (voucher-ticket Platform Deals cards with `#990000` accent rail, discount & code chips, cap/date via `BhDatePipe`, direct Claim button / Claimed badge, auto-hidden when `platformDeals().length === 0`, and `< 768px` horizontal `scroll-snap` rail) in `BookingHotel/angular/src/app/home/home.component.html` and `BookingHotel/angular/src/app/home/home.component.scss`

**Checkpoint**: Platform Deals highlight seamlessly integrates with Hero, Destinations, and Featured Hotels.

---

## Phase 6: User Story 4 — Service Commitment Band (`Q2: A`), Skeleton Loading & Mobile Responsive Polish (Priority: P2)

**Goal**: Complete Section 5 (4-pillar **Booking Hotel** Service Commitment band), replace spinner with pulsing Skeleton Cards for smooth loading, ensure clean Error/Empty states, and guarantee `0px` horizontal overflow and 100% VI/EN parity across `320px`–`1440px`.

**Independent Test**: Throttle network to verify Skeleton cards render cleanly on initial load and uncached city tab switch; test error retry and empty DB states; switch VI ↔ EN and inspect `360px` mobile viewport for zero overflow and zero purple text.

### Implementation for User Story 4

- [X] T016 [US4] Implement Section 5 (4-pillar **Booking Hotel** Service Commitment band: transparent real pricing, real-time room locking, stackable deals, verified guest reviews), pulsing Skeleton Loading cards (for initial load and city-tab switches), and `BhEmptyStateComponent` error/empty fallbacks in `BookingHotel/angular/src/app/home/home.component.html`
- [X] T017 [US4] Style Section 5 commitment cards (4-column Desktop / `2×2` Mobile), shimmer skeleton card animations, and responsive mobile polish (`320px`–`1440px`, `0px` horizontal overflow, zero `.text-secondary` purple bleed) in `BookingHotel/angular/src/app/home/home.component.scss`

**Checkpoint**: All 5 Homepage sections and responsive states are complete.

---

## Phase 7: Automated Tests, Build Verification & Status Sync

**Purpose**: Verify Backend integration behavior, Angular unit behavior, zero compilation/SCSS errors, live API reload, and roadmap/spec completion.

- [X] T018 [P] Create Backend EF Core integration tests verifying `PublicHotelAppService.GetFeaturedAsync` (`PopularDestinations` real hotel counts/prices/thumbnails, optional `city` filter preserving platform-wide destinations, and `HasBookableRooms → ReviewScore → StarRating` ordering) in `BookingHotel/test/BookingHotel.EntityFrameworkCore.Tests/PublicHotels/PublicHotelFeaturedHomepageTests.cs`
- [X] T019 [P] Create Angular Vitest unit tests verifying `HomeComponent` (5 sections rendered, city quick-filter tab switching & in-memory cache reuse, destination click saving search session & navigating to `/hotels`, wishlist toggle stopping event propagation, review badge hidden when `reviewCount === 0`, skeleton & error retry states) in `BookingHotel/angular/src/app/home/home.component.spec.ts`
- [X] T020 Stop running `BookingHotel.HttpApi.Host` daemon, build `BookingHotel.HttpApi.Host` and `BookingHotel.EntityFrameworkCore.Tests` (`-m:1 -nr:false --no-restore`), run `dotnet test --no-build --filter "FullyQualifiedName~PublicHotelFeaturedHomepageTests"`, and restart `BookingHotel.HttpApi.Host` daemon cleanly
- [X] T021 Run Frontend verification gates (`npm run sync:i18n`, `npx ngc -p tsconfig.app.json --noEmit`, `npx sass "src/app/home/home.component.scss" --no-source-map`, and `npx ng test --watch=false --include="**/home.component.spec.ts"`) in `BookingHotel/angular/` and confirm 0 errors / 100% PASS
- [X] T022 Update final implementation & verification status in `BookingHotel/specs/044-customer-homepage-redesign/spec.md`, `BookingHotel/specs/044-customer-homepage-redesign/tasks.md`, and `docs/roadmap.md` (`RM-044` → `xong`)

---

## Dependencies & Execution Order

### Phase Dependencies
- **Phase 1 (Setup — `T001`–`T003`)**: `T001` & `T002` run in parallel → `T003`.
- **Phase 2 (Foundational — `T004`–`T009`)**: `T004` & `T008` run in parallel; `T005` → `T006` & `T007` (parallel); `T008` → `T009`.
- **Phase 3–6 (`T010`–`T017`)**: Can be authored cohesively across `home.component.ts`, `home.component.html`, and `home.component.scss` once Phase 1 & Phase 2 finish.
- **Phase 7 (`T018`–`T022`)**: `T018` & `T019` run in parallel → `T020` & `T021` verification gates → `T022` status sync.

### Parallel Opportunities
- Localization authoring (`T001`, `T002`), Backend DTO vs Angular model (`T004`, `T008`), Backend AppService vs Controller (`T006`, `T007`), and Backend integration test vs Angular Vitest spec (`T018`, `T019`).

### Implementation Strategy
- **MVP First**: Complete Phase 1–4 (`T001`–`T014`) to deliver Compact Hero + Real Popular Destinations + City-Filtered Featured Hotels.
- **Full Delivery**: Complete Phase 5–7 (`T015`–`T022`) for redesigned Platform Deals, 4-pillar Service Commitment band, Skeletons, Backend + Frontend tests, and live API restart.

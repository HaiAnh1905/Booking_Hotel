# Implementation Plan: Thiết Kế Lại Trang Chủ Khách Hàng (RM-044)

**Branch**: `044-customer-homepage-redesign` | **Date**: 2026-12-23 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `/specs/044-customer-homepage-redesign/spec.md` (`Q1: B`, `Q2: A`, `Q3: A`)

---

## Summary

Redesign the public **Booking Hotel** Customer Homepage (`/`) into a **Compact Conversion-First OTA** experience (`Q1: B`) organized into **5 real-data sections** (`Q2: A`) with **city quick-filter tabs & mobile horizontal snap carousels** (`Q3: A`):

1. **Lightweight Read-Only Backend Extension (0 Migrations)**: Extend `GET /api/app/public/hotels/featured` (`PublicHotelAppService.GetFeaturedAsync`) with an optional `city` query parameter, `PopularDestinations` real city aggregations (city, exact hotel count, lowest real nightly price, representative thumbnail), and `Q3: A` ranking (`HasBookableRooms → ReviewScore → ReviewCount → StarRating → CreationTime`).
2. **Full Homepage Angular Redesign (`BookingHotel/angular/src/app/home/`)**:
   - **Section 1**: Compact `#111111 → #7a0000` Hero + real KPI pills + elevated `BhHotelSearchBarComponent`.
   - **Section 2**: Ticket-style Platform Deals (`RM-041`) with direct claim & mobile horizontal snap rail.
   - **Section 3**: Popular Destinations showcase from real active cities with hotel count + min price & direct `/hotels` deep-link.
   - **Section 4**: Featured Hotels with City Quick-Filter Tabs (cached per city), `RM-036`-aligned cards (Wishlist heart `RM-037`, verified review score `RM-033`, real nightly price `RM-031`, policy micro-badges), 3-column Desktop grid, horizontal snap carousel on Mobile, and pulsing Skeleton Cards.
   - **Section 5**: 4-pillar **Booking Hotel** Service Commitment band (4-col desktop / 2×2 mobile).
3. **Full Bilingual i18n & Automated Tests**: Add all new localization keys to both `vi.json` & `en.json` (`npm run sync:i18n`), add Backend EF Core integration tests for `GetFeaturedAsync` (`PopularDestinations` + `city` filter + ranking), and add Angular Vitest unit tests (`home.component.spec.ts`).

---

## Technical Context

**Language/Version**: Backend .NET 10 / C# (ABP Framework 10.7); Frontend Angular ~22.0.2 / TypeScript ~6.0.3 / SCSS  
**Primary Dependencies**: Existing ABP Core, EF Core, Angular standalone components + signals, `BhHotelSearchBarComponent`, `CustomerWishlistService`, `CustomerPlatformPromotionService`, `PublicHotelService`, `BhDatePipe` (zero new packages)  
**Storage**: Read-only queries over existing SQL Server tables (`AppHotels`, `AppHotelImages`, `AppHotelRatePlans`, `AppRooms`, `AppHotelReviews`) — **0 EF Core Migrations**  
**Testing**: xUnit (`BookingHotel.EntityFrameworkCore.Tests`), Vitest 4 + jsdom (`home.component.spec.ts`), `npx ngc`, `npx sass`  
**Target Platform**: Desktop (`>= 992px`), Tablet (`768px–991px`), Mobile (`320px–767px`)  
**Project Type**: Full-stack web application (minimal read-only Backend DTO extension + Frontend Angular redesign)  
**Performance Goals**: Single initial API call (`getFeatured(6)`) returns both `PopularDestinations` and `Hotels`; instant repeat city-tab switches via in-memory cache; 60fps native CSS `scroll-snap` on mobile  
**Constraints**: 100% real DB data (Zero Mock Data), zero `.text-secondary` purple drift, spaced `Booking Hotel` brand name, 100% VI/EN localization  
**Scale/Scope**: 1 Backend endpoint extended (backward-compatible), 1 Homepage component redesigned (`html`/`scss`/`ts`), 2 localization JSON files + fallback sync, 2 test suites

---

## Constitution Check

*GATE: Evaluated before Phase 0 research and re-verified after Phase 1 design.*

| Article | Requirement | Status | Notes |
| --- | --- | --- | --- |
| **I. DDD & ABP Layered Architecture** | Strict layer separation | **PASS** | DTOs in `Application.Contracts`, read-only query in `Application`, endpoint in `HttpApi`, thin UI in `Angular`. |
| **II. Contract-First & Security** | Typed DTOs & explicit authorization | **PASS** | `[AllowAnonymous]` public read-only catalog endpoint; claim/wishlist actions remain authenticated & role-checked. |
| **III. EF Core Migrations** | Schema via migrations only | **PASS** | Zero DB schema changes (`N/A`). |
| **IV. Angular Standardization** | Strict TS, Signals, Thin Presentation | **PASS** | Signals + strict TypeScript + strong-typed `PublicPopularDestinationDto`; all pricing/counts calculated by Backend. |
| **V. i18n & Zero Hardcoded Text** | No fixed text; VI/EN sync | **PASS** | All new labels added to BOTH `vi.json` and `en.json` and synced via `npm run sync:i18n`. |
| **VI. Backend-Authoritative** | Backend owns calculations & counts | **PASS** | Destination counts, lowest nightly prices, review scores, and availability come 100% from Backend. |
| **VII. Role-Based UI/UX Concepts** | Customer Portal `#990000` / `#000000` / `#FFFFFF` | **PASS** | Strictly adheres to Customer Portal crimson/black/white luxury palette; eliminates `.text-secondary` purple bleed. |
| **VIII. Brand Naming (`Booking Hotel`)** | Spaced brand name everywhere | **PASS** | All headings, trust copy, and i18n strings strictly use `Booking Hotel`. |
| **IX. Auth & Session Security** | Auth rules preserved | **PASS** | Guest deal claim redirects cleanly to `/auth/login?returnUrl=/deals`. |
| **X. Zero Mock Data** | 100% real DB data + proper Empty State | **PASS** | Destinations, stats, deals, prices, and reviews are 100% DB-backed; empty sections hide or render `BhEmptyStateComponent`. |
| **XI. Required Field UI** | Red normal-weight `*` | **PASS** | Reuses `BhHotelSearchBarComponent` without altering required-field styling. |

**Gate Result**: **ALL 11 ARTICLES PASS** — Zero violations (pre-design & post-design).

---

## Project Structure

### Documentation (this feature)

```text
BookingHotel/specs/044-customer-homepage-redesign/
├── spec.md                                   # Clarified spec (Q1: B, Q2: A, Q3: A)
├── plan.md                                   # This implementation plan
├── research.md                               # Phase 0 architecture & UX decisions
├── data-model.md                             # DTO extensions & component signals
├── quickstart.md                             # Verification commands & smoke checklist
├── checklists/
│   └── requirements.md                       # Spec quality checklist (16/16 PASS)
├── contracts/
│   └── public-homepage.contract.md           # Extended API & UI interaction contracts
└── tasks.md                                  # Phase 2 output (/speckit.tasks)
```

### Source Code (repository root: `d:\DFT\Booking_Hotel\`)

```text
BookingHotel/
├── src/
│   ├── BookingHotel.Domain.Shared/Localization/BookingHotel/
│   │   ├── vi.json                                                        # Add RM-044 Vietnamese keys
│   │   └── en.json                                                        # Add RM-044 English keys
│   ├── BookingHotel.Application.Contracts/PublicHotels/
│   │   ├── IPublicHotelAppService.cs                                      # Add optional city param to GetFeaturedAsync
│   │   └── Dtos/PublicHotelDtos.cs                                        # Add PublicPopularDestinationDto & PopularDestinations
│   ├── BookingHotel.Application/PublicHotels/
│   │   └── PublicHotelAppService.cs                                       # Compute PopularDestinations + city filter + Q3:A ranking
│   └── BookingHotel.HttpApi/Controllers/PublicHotels/
│       └── PublicHotelController.cs                                       # Expose [FromQuery] string? city = null
├── test/
│   └── BookingHotel.EntityFrameworkCore.Tests/PublicHotels/
│       └── PublicHotelFeaturedHomepageTests.cs                            # NEW: Integration tests for PopularDestinations, city filter & sorting
└── angular/src/app/
    ├── public/
    │   ├── models/public-hotel.models.ts                                  # Add PublicPopularDestinationDto & PopularDestinations field
    │   └── services/public-hotel.service.ts                               # Add optional city param to getFeatured()
    ├── shared/localization/fallback-localizations.ts                      # Auto-synced via npm run sync:i18n
    └── home/
        ├── home.component.ts                                              # Redesign logic: destinations, city tabs + cache, wishlist, reviews
        ├── home.component.html                                            # 5-section Compact Conversion-First OTA layout + skeletons
        ├── home.component.scss                                            # Brand-faithful Desktop + Mobile horizontal snap CSS
        └── home.component.spec.ts                                         # NEW: Vitest unit tests for HomeComponent
```

**Structure Decision**: Minimal vertical slice — backward-compatible read-only extension on existing `PublicHotelAppService` (0 migrations) paired with a complete redesign of `BookingHotel/angular/src/app/home/` and full automated tests on both Backend and Angular.

---

## Complexity Tracking

No Constitution violations — section intentionally empty.

# Implementation Plan: Tự Động Cuộn Lên Đầu Trang Khi Chuyển Trang Toàn Hệ Thống (RM-043)

**Branch**: `043-global-scroll-restoration` | **Date**: 2026-12-23 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `/specs/043-global-scroll-restoration/spec.md` (`Q1: B`, `Q2: A`)

---

## Summary

Replace the partial `top`-only scroll patch with a dedicated, centrally tested **`ScrollRestorationService`** in `BookingHotel/angular` that acts as the single source of truth for scroll management across all 5 portals (Customer Portal + `SystemAdmin`, `TenantAdmin`, `HotelManager`, `Receptionist`):

1. **Forward navigation (`trigger !== 'popstate'`)**: Instantly scrolls both `window` (`documentElement`/`body`) and internal portal scroll containers (`.page-body`, `.bh-mgmt-content`) to `top: 0` (`behavior: 'auto'`) whenever the route pathname changes (including auth/guard redirects), while preserving `#fragment` anchor navigation (`FR-001`–`FR-003`, `FR-006`, `FR-007`).
2. **Browser Back / Forward (`Q1: B`, `trigger === 'popstate'`)**: Captures per-navigation `ScrollSnapshot`s (`windowY` + `containerY`) in a bounded in-memory map on `NavigationStart` and restores them on `NavigationEnd` — with bounded `MutationObserver` + `requestAnimationFrame` retry (max `2500ms`, instantly cancelled on user scroll intent or new navigation) so async-loaded lists recover their prior scroll position accurately (`FR-004`).
3. **Pagination vs Same-Page Filters (`Q2: A`)**: Keeps scroll position untouched when only same-path query parameters or filters/sort change, while invoking `ScrollRestorationService.scrollToTop()` cleanly inside `BhDataTableComponent` (covering 6+ management screens automatically) and all custom paginated lists/sub-sections (`FR-005`).

---

## Technical Context

**Language/Version**: TypeScript ~6.0.3, Angular ~22.0.2 (standalone components, signals, `inject()`, `takeUntilDestroyed`)  
**Primary Dependencies**: `@angular/router`, `@angular/core`, `rxjs ~7.8.0` (zero new npm packages required)  
**Storage**: N/A — Ephemeral in-memory tab history `Map` (max 100 navigation snapshots + 50 URL fallbacks); zero database/schema changes  
**Testing**: Vitest 4 + jsdom (`npx ng test --watch=false`) and strict Angular compiler (`npx ngc -p tsconfig.app.json --noEmit`)  
**Target Platform**: Modern Desktop & Mobile browsers (Chrome, Edge, Safari iOS, Chrome Android)  
**Project Type**: Web application — Frontend-only enhancement in `BookingHotel/angular`  
**Performance Goals**: `< 100ms` scroll reset on forward navigation (`SC-001`), zero scroll jank, zero memory leaks (bounded `Map` + observer cleanup)  
**Constraints**: Must not conflict with native `history.scrollRestoration`, Angular `RouterScroller`, `#fragment` anchors, SignalR live refreshes (`RM-029`), or inline filter/sort interactions  
**Scale/Scope**: 5 web portals (Customer, Receptionist, Hotel Manager, Tenant Admin, System Admin), 1 shared table component (`BhDataTableComponent`), 9 custom-paginated views/drawers

---

## Constitution Check

*GATE: Evaluated before Phase 0 research and re-verified after Phase 1 design.*

| Article | Requirement | Status | Notes |
| --- | --- | --- | --- |
| **I. DDD & ABP Layered Architecture** | Strict layer separation | **PASS** | Pure Angular presentation/routing UX in `BookingHotel/angular`; zero Domain/Application leakage. |
| **II. Contract-First & Security** | DTO validation & ABP permissions | **PASS** | No API endpoints or permissions modified; existing route guards & redirects remain intact. |
| **III. EF Core Migrations** | Schema via migrations only | **PASS** | Zero DB schema changes (`N/A`). |
| **IV. Angular Standardization** | Strict TS, Signals/RxJS, Thin Presentation | **PASS** | Standalone root service with strict TypeScript, RxJS `Router.events` + `takeUntilDestroyed`, zero business calculations. |
| **V. i18n & Zero Hardcoded Text** | No fixed text; VI/EN sync | **PASS** | Zero new user-facing text strings added. |
| **VI. Backend-Authoritative** | Backend owns state/financials | **PASS** | Scroll position is purely client-side viewport UX; zero business state mutated. |
| **VII. Role-Based UI/UX Concepts** | Portal color concepts preserved | **PASS** | Zero visual/theme changes; supports all 5 portal layouts seamlessly. |
| **VIII. Brand Naming (`Booking Hotel`)** | Spaced brand name | **PASS** | No brand text altered. |
| **IX. Auth & Session Security** | Zero credential pre-fill, session rules | **PASS** | Auth redirects continue to work cleanly and reset to top (`FR-007`). |
| **X. Zero Mock Data** | 100% real data | **PASS** | Zero mock data; async restoration specifically supports real API-loaded lists. |
| **XI. Required Field UI** | Red normal-weight `*` | **PASS** | No form labels modified. |

**Gate Result**: **ALL 11 ARTICLES PASS** — Zero violations (pre-design & post-design).

---

## Project Structure

### Documentation (this feature)

```text
BookingHotel/specs/043-global-scroll-restoration/
├── spec.md                              # Feature specification (Clarified: Q1: B, Q2: A)
├── plan.md                              # This implementation plan
├── research.md                          # Phase 0 architectural decisions & audit findings
├── data-model.md                        # Ephemeral client state & transition lifecycle
├── quickstart.md                        # Automated & manual validation scenarios
├── checklists/
│   └── requirements.md                  # Spec quality checklist (16/16 PASS)
├── contracts/
│   └── scroll-restoration.contract.md   # Service, router & pagination integration contracts
└── tasks.md                             # Phase 2 output (/speckit.tasks)
```

### Source Code (repository root: `BookingHotel/angular/`)

```text
BookingHotel/angular/src/app/
├── app.config.ts                                                                           # Update withInMemoryScrolling(disabled + anchorScrolling enabled)
├── app.component.ts                                                                        # Delegate scroll lifecycle to ScrollRestorationService.initialize()
├── shared/
│   ├── services/
│   │   ├── scroll-restoration.service.ts                                                   # NEW: Central forward reset + Back/Forward async restore + pagination scrollToTop()
│   │   └── scroll-restoration.service.spec.ts                                              # NEW: Comprehensive Vitest unit test suite
│   └── components/
│       ├── data-table/
│       │   ├── bh-data-table.component.ts                                                  # Wire scrollToTop() in goToPage() (covers 6+ admin/frontdesk screens)
│       │   └── bh-data-table.component.spec.ts                                             # NEW: Verify pagination scrolls & sorting does NOT scroll
│       └── role-notifications/
│           └── bh-role-notification-list.component.ts                                      # Wire scrollToTop() on explicit pagination clicks only
├── public/
│   ├── hotels/
│   │   ├── hotel-list/hotel-list.component.ts                                              # Replace smooth window.scrollTo with scrollRestoration.scrollToTop()
│   │   └── hotel-detail/hotel-detail.component.ts                                          # Wire targeted scrollToTop('#hotel-reviews-section') in goToReviewPage()
│   └── notifications/
│       └── customer-notifications-page/customer-notifications-page.component.ts            # Wire scrollToTop() in goToPage()
└── admin/
    ├── frontdesk/folios/frontdesk-folios.component.ts                                      # Wire scrollToTop() in goToPage()
    ├── manager/
    │   ├── bookings/booking-list/booking-list.component.ts                                 # Wire scrollToTop() in goToPage()
    │   ├── promotions/promotion-list.component.ts                                          # Wire scrollToTop() in goToPage()
    │   └── rates/components/pricing-audit-log-drawer/pricing-audit-log-drawer.component.ts # Wire targeted drawer scrollToTop() in goToPage()
    └── system/promotions/platform-promotion-list.component.ts                              # Wire scrollToTop() in goToPage()
```

**Structure Decision**: Frontend-only vertical slice placed under `BookingHotel/angular/src/app/shared/services/` (following existing global services such as `realtime-connection.service.ts` and `realtime-session-handler.service.ts`) with minimal 1–2 line integration hooks in `BhDataTableComponent` and the 9 custom-paginated components.

---

## Complexity Tracking

No Constitution violations — section intentionally empty.

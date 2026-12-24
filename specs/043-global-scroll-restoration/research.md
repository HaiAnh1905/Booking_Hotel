# Phase 0 Research: Global Route Scroll Restoration (RM-043)

**Feature**: `043-global-scroll-restoration` (`RM-043`)  
**Date**: 2026-12-23  
**Decisions Locked from Spec**: `Q1: B` (Forward → top; Back/Forward → restore saved scroll position), `Q2: A` (Route path change & Pagination → top; Same-page filters/sort/search → preserve current scroll)

---

## Research 1: Angular Built-in `withInMemoryScrolling` vs Dedicated `ScrollRestorationService`

- **Decision**: Configure Angular Router with `withInMemoryScrolling({ scrollPositionRestoration: 'disabled', anchorScrolling: 'enabled' })` in `app.config.ts`, set `window.history.scrollRestoration = 'manual'` on startup, and centralize all scroll reset + Back/Forward history restoration inside a dedicated root service `ScrollRestorationService` (`angular/src/app/shared/services/scroll-restoration.service.ts`).
- **Rationale**:
  1. **Dual Scroll Containers**: In `BookingHotel/angular`, the Customer Portal scrolls `window` (`documentElement`/`body`), whereas all 4 management portals (`SystemAdmin`, `TenantAdmin`, `HotelManager`, `Receptionist`) define `.page-body { overflow-y: auto; }` (and legacy `ManagementLayout` uses `.bh-mgmt-content`). Angular's built-in `RouterScroller` only reads/writes `ViewportScroller` (`window`), completely ignoring internal scroll containers.
  2. **Async Page Height on `popstate` (`Q1: B`)**: Screens like `/hotels`, `/my-bookings`, and `/frontdesk/reservations` render a short loading state first and expand asynchronously after HTTP responses resolve. Angular's built-in `scrollPositionRestoration: 'enabled'` fires once synchronously after `NavigationEnd` when `scrollHeight` is still small, causing the browser to clamp `scrollY` near `0` and lose the saved position.
  3. **Zero Race Conditions**: Disabling Angular's built-in position restoration (while keeping `anchorScrolling: 'enabled'` for `#fragment` links) and setting `history.scrollRestoration = 'manual'` prevents two competing scrollers from fighting over `window.scrollY`.
- **Alternatives Considered**:
  - *Keep `scrollPositionRestoration: 'enabled'` + supplemental `.page-body` handler in `AppComponent`*: Rejected because Angular's `RouterScroller` conflicts with custom async restoration on `window` and fails when Back navigation returns to async-loaded lists.
  - *Per-component scroll listeners*: Rejected because it violates DRY, cannot guarantee uniform coverage across 5 portals, and easily misses redirects or new routes.

---

## Research 2: Tracking Navigation History & Distinguishing Forward vs Back/Forward (`Q1: B`)

- **Decision**: Subscribe to Angular `Router.events` (`NavigationStart`, `NavigationEnd`, `NavigationCancel`, `NavigationError`) inside `ScrollRestorationService`:
  - Track `activeNavigationId` (the `id` of the currently displayed route) and `activeRoutePath` (pathname without query string or `#fragment`).
  - On `NavigationStart`:
    - Save a `ScrollSnapshot` (`windowY`, `containerY`, `url`) for the *outgoing* `activeNavigationId` (only when a previous navigation is active) into an in-memory bounded `Map<number, ScrollSnapshot>` (capped at 100 entries, FIFO eviction) plus a secondary URL fallback map (`Map<string, ScrollSnapshot>`, capped at 50 entries).
    - Record `pendingNavigation = { id, trigger: evt.navigationTrigger, restoredId: evt.restoredState?.navigationId ?? null, outgoingPath: activeRoutePath }`.
    - Cancel any in-flight async restoration observer/timer from a previous `popstate` navigation.
  - On `NavigationEnd`:
    - Determine `nextPath` (pathname without `?query` / `#fragment`) and `fragment` (after `#`).
    - Update `activeNavigationId = evt.id` and `activeRoutePath = nextPath`.
    - **Branch A — Anchor fragment present (`#fragment`)**: Do NOT reset to `0`. Let Angular `anchorScrolling: 'enabled'` handle window scroll, and if the element resides inside `.page-body` / `.bh-mgmt-content`, invoke `scrollIntoView({ behavior: 'auto', block: 'start' })` once rendered (`FR-003`).
    - **Branch B — Browser Back/Forward (`trigger === 'popstate'`)**: Look up snapshot by `restoredId` (fallback: `urlAfterRedirects`). If a snapshot with `windowY > 0 || containerY > 0` exists, execute bounded async restoration; otherwise scroll to `0` (`FR-004`).
    - **Branch C — Forward / Imperative navigation (`trigger !== 'popstate'`)**:
      - If `nextPath !== outgoingPath` (including redirects like auth guard → `/auth/login` → target route): immediately scroll `window`, `documentElement`, `body`, and `.page-body, .bh-mgmt-content` to `0` (`behavior: 'auto'`), and re-confirm on `requestAnimationFrame` (`FR-001`, `FR-002`, `FR-006`, `FR-007`).
      - If `nextPath === outgoingPath` (same route path, e.g. query param changes from inline filters/sort): do NOT scroll (`Q2: A`, `FR-005`).
- **Rationale**: Uses Angular Router's native `navigationTrigger` and `restoredState.navigationId`, which cleanly handles redirects (`NavigationEnd.urlAfterRedirects`), multi-step Back/Forward stacks, and repeated visits to the same URL at different scroll positions.
- **Alternatives Considered**:
  - *Listening to raw `window.onpopstate`*: Rejected because it fires out of sync with Angular route guards, resolvers, and redirects.
  - *Keying snapshots only by URL*: Rejected because visiting `/hotels` twice in the same history stack at different scroll offsets would overwrite the earlier entry; keying by `navigationId` (with URL fallback) is exact.

---

## Research 3: Async Content Height Resilience on Back/Forward Restoration

- **Decision**: When restoring a non-zero `ScrollSnapshot` on `popstate`:
  1. Apply the target scroll immediately on `NavigationEnd` and on the next `requestAnimationFrame`.
  2. Check whether `window` (`documentElement.scrollHeight - window.innerHeight >= targetWindowY - 24`) and the active `.page-body`/`.bh-mgmt-content` (`scrollHeight - clientHeight >= targetContainerY - 24`) have reached sufficient scrollable height.
  3. If NOT yet reachable (async API data still loading), attach a lightweight `MutationObserver` on `document.body` (`childList: true, subtree: true`) throttled via `requestAnimationFrame`, plus a hard ceiling timeout of `2500ms`.
  4. Immediately disconnect and abort restoration on ANY of:
     - Target height reached and applied cleanly.
     - User manual scroll intent (`wheel`, `touchstart`, `pointerdown`, or scroll `keydown`: `ArrowUp`, `ArrowDown`, `PageUp`, `PageDown`, `Home`, `End`, `Space`).
     - A new `NavigationStart` begins.
     - `2500ms` ceiling elapses (final best-effort clamp to bottom of currently rendered height).
- **Rationale**: Solves the exact edge case in `spec.md` where returning to `/hotels` or `/frontdesk/reservations` via browser Back initially renders a short loading skeleton and loads cards/rows 200–800ms later. Aborting on user interaction guarantees the UI never hijacks control from a user who already started scrolling.
- **Alternatives Considered**:
  - *Fixed `setTimeout(300ms)`*: Rejected because slow responses (>300ms) miss the restore and fast responses (<50ms) show visible jump latency.
  - *Infinite polling until height matches*: Rejected because if the list now has fewer items (shorter page), it would leak observers and hijack user scrolling later.

---

## Research 4: Pagination Scroll-to-Top Coverage Across All Portals (`Q2: A`)

- **Decision**: Expose `ScrollRestorationService.scrollToTop(options?: ScrollToTopOptions)` and wire it at the pagination boundary across ALL paginated views in the codebase (audited via full `skipCount` / `totalPages` / `bh-data-table` scan):
  1. **Shared Table Component (covers 6+ screens automatically in one place)**:
     - `shared/components/data-table/bh-data-table.component.ts` (`goToPage`) → calls `scrollRestoration.scrollToTop()`.
     - Automatically covers: `frontdesk-guests`, `frontdesk-reservations`, `room-rack`, `tenant-list`, `user-list`, `ui-showcase`, and all future `<bh-data-table>` pages.
  2. **Custom Paginated Pages (7 full-page lists)**:
     - `public/hotels/hotel-list/hotel-list.component.ts` (`goToPage` — replaces legacy `window.scrollTo({ top: 0, behavior: 'smooth' })` with `scrollRestoration.scrollToTop()` for consistent instant `behavior: 'auto'` per `FR-006`).
     - `public/notifications/customer-notifications-page/customer-notifications-page.component.ts` (`goToPage`).
     - `shared/components/role-notifications/bh-role-notification-list.component.ts` (`loadPage` — when triggered by pagination controls, NOT initial load or filter changes!).
     - `admin/frontdesk/folios/frontdesk-folios.component.ts` (`goToPage`).
     - `admin/manager/bookings/booking-list/booking-list.component.ts` (`goToPage`).
     - `admin/manager/promotions/promotion-list.component.ts` (`goToPage`).
     - `admin/system/promotions/platform-promotion-list.component.ts` (`goToPage`).
  3. **Targeted Section / Drawer Pagination (2 scoped sub-views)**:
     - `public/hotels/hotel-detail/hotel-detail.component.ts` (`goToReviewPage` → calls `scrollRestoration.scrollToTop({ target: '#hotel-reviews-section' })` so switching review pages scrolls to the top of the Reviews section rather than jumping all the way above the hotel gallery).
     - `admin/manager/rates/components/pricing-audit-log-drawer/pricing-audit-log-drawer.component.ts` (`goToPage` → resets the drawer's internal scroll body via `scrollRestoration.scrollToTop({ target: '.audit-drawer-body' })` or element ref).
  4. **Same-page filter / sort / search isolation (`Q2: A`)**:
     - None of the filter/search/sort handlers invoke `scrollToTop()`, preserving scroll position cleanly when users toggle checkboxes or type search terms.
- **Rationale**: Covers 100% of paginated views discovered in the full codebase audit while respecting sub-section context (Hotel Detail reviews & Pricing Audit drawer) and keeping filter/sort interactions completely jitter-free.
- **Alternatives Considered**:
  - *Scrolling on every query-param change*: Rejected because it violates `Q2: A` (would jump to top on every filter checkbox toggle on `/hotels`).
  - *Scrolling inside every `fetch*()` method*: Rejected because `fetch*()` is also called by filter changes, SignalR realtime refreshes (`RM-029`), and initial loads — scrolling there would disrupt users mid-page during live updates!

---

## Research 5: Verification & Automated Testing Strategy

- **Decision**: Add dedicated Vitest 4 + jsdom unit tests (matching `RM-026` / `RM-027` / `RM-029` test conventions):
  - `angular/src/app/shared/services/scroll-restoration.service.spec.ts`: tests Forward path-change reset (both `window` and `.page-body`), Same-path query-param preservation, `#fragment` anchor preservation, `popstate` Back/Forward scroll restoration (immediate + async DOM growth + user-scroll abort + short-page clamp), redirect handling, LRU cap, and `scrollToTop()` (global + targeted element/selector).
  - `angular/src/app/shared/components/data-table/bh-data-table.component.spec.ts`: verifies clicking Next/Prev pagination triggers `ScrollRestorationService.scrollToTop()` while clicking column sort (`onSort`) does NOT scroll.
- **Rationale**: Zero backend changes; deterministic fast headless tests (`npx ng test --watch=false`) plus full strict Angular compiler check (`npx ngc -p tsconfig.app.json --noEmit`).

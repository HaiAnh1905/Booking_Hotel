# UI & Service Contracts: Global Route Scroll Restoration (RM-043)

**Feature**: `043-global-scroll-restoration` (`RM-043`)  
**Date**: 2026-12-23  
**Backend API Changes**: None (client-side Angular service & router contracts only).

---

## 1. Router Configuration Contract (`app.config.ts`)

```ts
provideRouter(
  APP_ROUTES,
  withInMemoryScrolling({
    scrollPositionRestoration: 'disabled', // Managed exclusively by ScrollRestorationService
    anchorScrolling: 'enabled',            // Preserves native #fragment anchor navigation (FR-003)
  }),
)
```

- `window.history.scrollRestoration` MUST be set to `'manual'` during `ScrollRestorationService.initialize()` (guarded for SSR/non-browser environments and feature-detected via `'scrollRestoration' in window.history`).

---

## 2. `ScrollRestorationService` Public Interface

**Location**: `BookingHotel/angular/src/app/shared/services/scroll-restoration.service.ts`  
**Registration**: `@Injectable({ providedIn: 'root' })`

```ts
export interface ScrollSnapshot {
  windowY: number;
  containerY: number;
  url: string;
  capturedAt: number;
}

export interface ScrollToTopOptions {
  target?: HTMLElement | string | null;
  behavior?: ScrollBehavior; // default: 'auto'
}

export class ScrollRestorationService {
  /**
   * Idempotently binds Angular Router event listeners and sets history.scrollRestoration = 'manual'.
   * Called once from AppComponent constructor.
   */
  initialize(): void;

  /**
   * Immediately scrolls the active page/portal container (or a targeted sub-section/drawer)
   * back to its top edge. Used by pagination controls (Q2: A).
   * - When `target` resolves to an internal scroll container (`overflowY` is `auto` or `scroll`
   *   and `scrollHeight > clientHeight`), resets `el.scrollTop = 0`.
   * - When `target` resolves to a non-scrollable in-page section (e.g. `#hotel-reviews-section`),
   *   calls `el.scrollIntoView({ behavior, block: 'start' })`.
   */
  scrollToTop(options?: ScrollToTopOptions): void;

  /**
   * Cancels any active async Back/Forward restoration observer/timers.
   */
  cancelPendingRestore(): void;
}
```

### Behavioral Invariants
1. **Idempotent `initialize()`**: Calling `initialize()` more than once MUST NOT register duplicate subscriptions.
2. **Portal Scroll Container Selector**: Queries `.page-body, .bh-mgmt-content` across all 4 admin/frontdesk layouts (`SystemAdminLayoutComponent`, `TenantAdminLayoutComponent`, `HotelManagerLayoutComponent`, `ReceptionistLayoutComponent`, plus `ManagementLayoutComponent`).
3. **Instant Default (`FR-006`)**: All route-change resets and default pagination scrolls use `behavior: 'auto'`.
4. **Fragment Respect (`FR-003`)**: Any `NavigationEnd` whose `urlAfterRedirects` contains `#<id>` MUST NOT reset scroll to `0`; if `#<id>` is inside an internal scrollable container (`.page-body`), the element is scrolled into view cleanly.
5. **Back/Forward Async Safety (`FR-004`, `Q1: B`)**: Restoration watcher disconnects immediately on success, user scroll intent (`wheel`, `touchstart`, `pointerdown`, scroll keys), next `NavigationStart`, service destroy, or after `2500ms` max ceiling.
6. **Same-Page Query Isolation (`FR-005`, `Q2: A`)**: Imperative navigation where `pathname` is unchanged MUST NOT trigger any scroll reset.

---

## 3. Pagination Integration Contract (`Q2: A`)

| Integration Point | File Path (under `BookingHotel/angular/src/app/`) | Trigger Method | Invocation |
| --- | --- | --- | --- |
| Shared Data Table (covers 6+ pages: Frontdesk Guests, Frontdesk Reservations, Room Rack, Tenant List, User List, UI Showcase) | `shared/components/data-table/bh-data-table.component.ts` | `goToPage(page)` | `this.scrollRestoration.scrollToTop()` |
| Public Hotel Listing | `public/hotels/hotel-list/hotel-list.component.ts` | `goToPage(targetPage)` | `this.scrollRestoration.scrollToTop()` |
| Customer Notifications | `public/notifications/customer-notifications-page/customer-notifications-page.component.ts` | `goToPage(page)` | `this.scrollRestoration.scrollToTop()` |
| Role Notifications (4 Admin/Staff Portals) | `shared/components/role-notifications/bh-role-notification-list.component.ts` | Pagination button click (`goToPage(index)` wrapper or `loadPage(index, true)`) | `this.scrollRestoration.scrollToTop()` (ONLY on explicit page change, NOT filter/initial load) |
| Frontdesk Folios | `admin/frontdesk/folios/frontdesk-folios.component.ts` | `goToPage(page)` | `this.scrollRestoration.scrollToTop()` |
| Manager Bookings | `admin/manager/bookings/booking-list/booking-list.component.ts` | `goToPage(page)` | `this.scrollRestoration.scrollToTop()` |
| Manager Promotions | `admin/manager/promotions/promotion-list.component.ts` | `goToPage(index)` | `this.scrollRestoration.scrollToTop()` |
| System Platform Promotions | `admin/system/promotions/platform-promotion-list.component.ts` | `goToPage(index)` | `this.scrollRestoration.scrollToTop()` |
| Hotel Detail Reviews (sub-section) | `public/hotels/hotel-detail/hotel-detail.component.ts` | `goToReviewPage(pageIndex)` | `this.scrollRestoration.scrollToTop({ target: '#hotel-reviews-section' })` |
| Pricing Audit Log Drawer (sub-container) | `admin/manager/rates/components/pricing-audit-log-drawer/pricing-audit-log-drawer.component.ts` | `goToPage(nextPage)` | `this.scrollRestoration.scrollToTop({ target: '.bh-modal-backdrop' })` |

### Explicit Non-Triggers (MUST NOT Scroll)
- Filter/tab/checkbox/dropdown/search keyword handlers on `/hotels`, `/my-bookings`, `/notifications`, `/frontdesk/*`, `/manager/*`, `/tenant/*`, `/admin/*`.
- SignalR live-refresh callbacks (`bindRealtimeRefresh` from `RM-029`).
- Column sorting (`BhDataTableComponent.onSort`).

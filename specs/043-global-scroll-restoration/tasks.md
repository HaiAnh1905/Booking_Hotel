# Tasks: Tự Động Cuộn Lên Đầu Trang Khi Chuyển Trang Toàn Hệ Thống (RM-043)

**Input**: Design documents from `/specs/043-global-scroll-restoration/`  
**Prerequisites**: `plan.md`, `spec.md` (`Q1: B`, `Q2: A`), `research.md`, `data-model.md`, `contracts/scroll-restoration.contract.md`, `quickstart.md`

**Tests**: Included in Phase 7 per `plan.md` & `quickstart.md` (Vitest 4 + jsdom unit tests for `ScrollRestorationService` and `BhDataTableComponent`).

**Organization**: Tasks are grouped by user story (`US1`–`US4`) to enable independent implementation and verification.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies on incomplete tasks)
- **[Story]**: User story traceability label (`[US1]`, `[US2]`, `[US3]`, `[US4]`)
- All file paths are exact paths from repository root `d:\DFT\Booking_Hotel\`

---

## Phase 1: Setup (Router Configuration)

**Purpose**: Ensure Angular Router delegates scroll position restoration cleanly to our centralized service while preserving native anchor fragment scrolling.

- [X] T001 Update `withInMemoryScrolling` in `BookingHotel/angular/src/app/app.config.ts` to `{ scrollPositionRestoration: 'disabled', anchorScrolling: 'enabled' }` so Angular's built-in `RouterScroller` does not race with `ScrollRestorationService` on `popstate` or `.page-body` containers

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Create the core `ScrollRestorationService` scaffold and wire it once from `AppComponent`.

**⚠️ CRITICAL**: All user story implementations depend on this foundational service and root initialization.

- [X] T002 Create `ScrollRestorationService` (`@Injectable({ providedIn: 'root' })`) with `ScrollSnapshot` (`windowY >= 0`, `containerY >= 0`, non-empty normalized `url`, `capturedAt` epoch ms), `PendingNavigationContext` (`id`, `trigger: 'imperative' | 'popstate' | 'hashchange'`, `restoredId: number | null`, `outgoingPath`), `ScrollToTopOptions` (`target?: HTMLElement | string | null`, `behavior?: ScrollBehavior` defaulting to `'auto'`), bounded in-memory maps (max `100` navigation snapshots + max `50` URL fallbacks), idempotent `initialize()` setting `window.history.scrollRestoration = 'manual'`, and `cancelPendingRestore()` in `BookingHotel/angular/src/app/shared/services/scroll-restoration.service.ts`
- [X] T003 Refactor `BookingHotel/angular/src/app/app.component.ts` to remove inline `bindGlobalScrollToTop()` and invoke `ScrollRestorationService.initialize()` once in the constructor

**Checkpoint**: Foundation ready — `ScrollRestorationService` is initialized at application startup without competing scroll managers.

---

## Phase 3: User Story 1 — Khách Hàng Chuyển Giữa Các Trang Đặt Phòng Luôn Bắt Đầu Từ Đầu Trang (Priority: P1) 🎯 MVP

**Goal**: Every forward/imperative route change (including auth/guard redirects) on the Customer Portal immediately resets the viewport to `top: 0` (`behavior: 'auto'`), while same-path query parameter updates keep the current scroll position.

**Independent Test**: Scroll halfway down `/hotels` or `/hotels/:id` and navigate forward to `/booking`, `/my-bookings`, `/wishlist`, or `/profile` → viewport lands instantaneously at `scrollY = 0`; changing only query parameters on the same path preserves scroll offset.

### Implementation for User Story 1

- [X] T004 [US1] Implement forward/imperative pathname-change detection (`nextPath !== outgoingPath` on `NavigationEnd`, including `urlAfterRedirects` redirects) with instant `window.scrollTo({ top: 0, left: 0, behavior: 'auto' })`, `document.documentElement.scrollTop = 0`, `document.body.scrollTop = 0`, and next-frame `requestAnimationFrame` re-confirmation (no-op when pathname is unchanged) in `BookingHotel/angular/src/app/shared/services/scroll-restoration.service.ts`

**Checkpoint**: User Story 1 (MVP) is complete and independently verifiable on all Customer Portal routes.

---

## Phase 4: User Story 2 — Nhân Sự Quản Trị & Lễ Tân Chuyển Giữa Các Màn Hình Vận Hành Luôn Bắt Đầu Từ Đầu Trang (Priority: P1)

**Goal**: Every forward navigation across all 4 admin/frontdesk portals (`SystemAdmin`, `TenantAdmin`, `HotelManager`, `Receptionist`) resets internal scroll containers (`.page-body`, `.bh-mgmt-content`) to `scrollTop = 0` alongside `window`.

**Independent Test**: Scroll down inside any long admin/frontdesk screen (e.g. `/frontdesk/reservations` or `/manager/bookings`) and switch to another sidebar menu route → `.page-body` resets immediately to `scrollTop = 0`.

### Implementation for User Story 2

- [X] T005 [US2] Extend `ScrollRestorationService` container utilities to read and reset all active `.page-body, .bh-mgmt-content` scroll containers alongside `window` on every forward route transition in `BookingHotel/angular/src/app/shared/services/scroll-restoration.service.ts`

**Checkpoint**: Both P1 user stories (Customer Portal + all 4 Admin/Frontdesk portals) work seamlessly on forward navigation.

---

## Phase 5: User Story 3 — Điều Hướng Tới Mục Neo Cụ Thể Trong Trang Vẫn Đến Đúng Mục Đích (Priority: P2)

**Goal**: Routes containing `#fragment` preserve anchor navigation instead of being overwritten back to `0`, including anchors located inside internal `.page-body` scroll containers.

**Independent Test**: Navigate to a URL with `#rooms-section` or `#hotel-reviews-section` → target element scrolls into view and is not overridden back to `scrollY = 0`.

### Implementation for User Story 3

- [X] T006 [US3] Implement `#fragment` detection on `NavigationEnd` to skip top reset when a fragment exists and scroll internal-container anchor targets into view (`scrollIntoView({ behavior: 'auto', block: 'start' })`) in `BookingHotel/angular/src/app/shared/services/scroll-restoration.service.ts`

**Checkpoint**: Anchor links work reliably without conflicting with global scroll-to-top.

---

## Phase 6: User Story 4 — Quay Lại Trang Trước Bằng Nút Trình Duyệt (`Q1: B`) & Chuyển Trang Phân Trang Tiện Lợi (`Q2: A`) (Priority: P2)

**Goal**:
1. Browser Back/Forward (`popstate`) restores the saved scroll offset (`windowY` + `containerY`), retrying cleanly via bounded `MutationObserver` + `requestAnimationFrame` (max `2500ms`) for async-loaded lists and aborting immediately on manual user scroll or next navigation.
2. All pagination controls across the entire application scroll back to the top (full page/portal container or targeted sub-section/modal), while inline filters, search inputs, sorting, and SignalR refreshes leave scroll untouched.

**Independent Test**:
1. Scroll halfway down `/hotels` or `/frontdesk/reservations`, navigate to another page, then press Browser Back → saved scroll offset is restored even after async data renders.
2. Scroll to the bottom of any paginated list and click Page 2 → scrolls immediately to top; toggling filters/sort keeps scroll position intact.

### Implementation for User Story 4

- [X] T007 [US4] Implement `NavigationStart` outgoing snapshot capture (`windowY` + active `.page-body`/`.bh-mgmt-content` `containerY`), `popstate` restoration with bounded `MutationObserver` + `requestAnimationFrame` retry (max `2500ms`, immediate abort on `wheel`/`touchstart`/`pointerdown`/scroll `keydown` or new `NavigationStart`, safe bottom clamping, and no-snapshot fallback `pathChanged ? resetTop() : keepCurrent` — `F3`), and public `scrollToTop(options?: ScrollToTopOptions)` distinguishing scrollable `target` containers (`overflowY` is `auto`/`scroll` & `scrollHeight > clientHeight` → `el.scrollTop = 0`) vs in-page sections (`el.scrollIntoView({ behavior, block: 'start' })` — `F1`) in `BookingHotel/angular/src/app/shared/services/scroll-restoration.service.ts`
- [X] T008 [P] [US4] Inject `ScrollRestorationService` and call `scrollToTop()` inside `goToPage()` (keeping `onSort()` untouched) in `BookingHotel/angular/src/app/shared/components/data-table/bh-data-table.component.ts`
- [X] T009 [P] [US4] Replace `window.scrollTo({ top: 0, behavior: 'smooth' })` with `ScrollRestorationService.scrollToTop()` inside `goToPage()` in `BookingHotel/angular/src/app/public/hotels/hotel-list/hotel-list.component.ts`
- [X] T010 [P] [US4] Inject `ScrollRestorationService` and call `scrollToTop()` inside `goToPage()` in `BookingHotel/angular/src/app/public/notifications/customer-notifications-page/customer-notifications-page.component.ts`
- [X] T011 [P] [US4] Inject `ScrollRestorationService` and invoke `scrollToTop()` exclusively on explicit pagination button clicks (not initial load, SignalR refresh, or filter changes) in `BookingHotel/angular/src/app/shared/components/role-notifications/bh-role-notification-list.component.ts`
- [X] T012 [P] [US4] Inject `ScrollRestorationService`, add same-page guard (`page === this.currentPage()`, `F2`), and call `scrollToTop()` inside `goToPage()` in `BookingHotel/angular/src/app/admin/frontdesk/folios/frontdesk-folios.component.ts`
- [X] T013 [P] [US4] Inject `ScrollRestorationService` and call `scrollToTop()` inside `goToPage()` in `BookingHotel/angular/src/app/admin/manager/bookings/booking-list/booking-list.component.ts`
- [X] T014 [P] [US4] Inject `ScrollRestorationService`, add same-page guard (`index === this.pageIndex()`, `F2`), and call `scrollToTop()` inside `goToPage()` in `BookingHotel/angular/src/app/admin/manager/promotions/promotion-list.component.ts`
- [X] T015 [P] [US4] Inject `ScrollRestorationService`, add same-page guard (`index === this.pageIndex()`, `F2`), and call `scrollToTop()` inside `goToPage()` in `BookingHotel/angular/src/app/admin/system/promotions/platform-promotion-list.component.ts`
- [X] T016 [P] [US4] Inject `ScrollRestorationService` and call `scrollToTop({ target: '#hotel-reviews-section' })` inside `goToReviewPage()` in `BookingHotel/angular/src/app/public/hotels/hotel-detail/hotel-detail.component.ts`
- [X] T017 [P] [US4] Inject `ScrollRestorationService`, add same-page guard (`nextPage === this.page()`, `F2`), and call `scrollToTop({ target: '.bh-modal-backdrop' })` inside `goToPage()` in `BookingHotel/angular/src/app/admin/manager/rates/components/pricing-audit-log-drawer/pricing-audit-log-drawer.component.ts`

**Checkpoint**: All 4 user stories are complete — forward navigation, 4 admin/frontdesk containers, anchor links, Back/Forward async restoration, and 100% pagination coverage work cohesively.

---

## Phase 7: Automated Tests, Polish & Validation

**Purpose**: Lock down behavior with deterministic Vitest unit tests, verify zero TypeScript/build regressions, and update roadmap/spec status.

- [X] T018 [P] Create Vitest unit test suite covering forward top reset (`window` + `.page-body`), redirect reset, same-path query preservation, `#fragment` preservation, `popstate` immediate + async DOM growth restoration + user-scroll abort + short-page clamp, bounded LRU eviction, and global/targeted `scrollToTop()` in `BookingHotel/angular/src/app/shared/services/scroll-restoration.service.spec.ts`
- [X] T019 [P] Create Vitest unit test suite verifying `BhDataTableComponent.goToPage()` triggers `ScrollRestorationService.scrollToTop()` while `onSort()` does not trigger scroll in `BookingHotel/angular/src/app/shared/components/data-table/bh-data-table.component.spec.ts`
- [X] T020 Run strict Angular compiler verification (`npx ngc -p tsconfig.app.json --noEmit`) and full Vitest suite (`npx ng test --watch=false`) in `BookingHotel/angular/` per `BookingHotel/specs/043-global-scroll-restoration/quickstart.md` and confirm 0 errors / 100% PASS
- [X] T021 Update final verification status in `BookingHotel/specs/043-global-scroll-restoration/spec.md`, `BookingHotel/specs/043-global-scroll-restoration/tasks.md`, and `docs/roadmap.md` (`RM-043` → `xong`)

---

## Dependencies & Execution Order

### Phase Dependencies
- **Phase 1 (Setup — `T001`)**: No dependencies — start immediately.
- **Phase 2 (Foundational — `T002`–`T003`)**: Depends on `T001` — blocks all user story work.
- **Phase 3–5 (`T004` → `T005` → `T006`)**: Sequential enhancements inside `scroll-restoration.service.ts` (can be written cohesively in one pass when implementing `ScrollRestorationService`).
- **Phase 6 (`T007`, then `T008`–`T017` in parallel)**: `T007` completes `ScrollRestorationService`; then all 10 pagination hookups (`T008`–`T017`) touch completely disjoint component files and run fully in parallel.
- **Phase 7 (`T018`–`T019` in parallel → `T020` → `T021`)**: Unit tests run in parallel after `T007` & `T008`, followed by full compiler + Vitest gate (`T020`) and final status sync (`T021`).

### Parallel Opportunities
- **Pagination Hookups (10 parallel tasks)**: `T008`, `T009`, `T010`, `T011`, `T012`, `T013`, `T014`, `T015`, `T016`, `T017` edit 10 distinct files with zero shared conflicts.
- **Unit Test Authoring (2 parallel tasks)**: `T018` and `T019` create two independent `*.spec.ts` files.

### Implementation Strategy
- **MVP First**: Complete `T001`–`T005` to deliver instant forward scroll-to-top across Customer Portal and all 4 Admin/Frontdesk portals.
- **Full Spec Delivery**: Complete `T006`–`T021` to deliver `#fragment` preservation, `Q1: B` Back/Forward async scroll restoration, `Q2: A` complete pagination coverage, and 100% passing Vitest + `ngc` verification gates.

# Quickstart & Validation Guide: Global Route Scroll Restoration (RM-043)

**Feature**: `043-global-scroll-restoration` (`RM-043`)  
**Date**: 2026-12-23

---

## 1. Prerequisites

- Workspace: `d:\DFT\Booking_Hotel\BookingHotel\angular`
- Node / npm dependencies already installed (`node_modules` present).
- Backend (`BookingHotel.HttpApi.Host`) running at `https://localhost:44386` (only needed for optional live browser smoke test; automated unit tests & `ngc` require no backend).

---

## 2. Automated Verification Commands

Run in PowerShell from `d:\DFT\Booking_Hotel\BookingHotel\angular`:

### A. Strict Angular TypeScript Compilation (Zero Errors)
```powershell
Set-Location "d:\DFT\Booking_Hotel\BookingHotel\angular"
npx ngc -p tsconfig.app.json --noEmit
```
**Expected**: Exit code `0`, `0` errors.

### B. Automated Vitest Unit Test Suite (100% Pass)
```powershell
Set-Location "d:\DFT\Booking_Hotel\BookingHotel\angular"
npx ng test --watch=false
```
**Expected**:
- `scroll-restoration.service.spec.ts`: all tests PASS (Forward top reset on `window` + `.page-body`, Same-path query preservation, `#fragment` preservation, `popstate` Back/Forward immediate + async DOM growth restoration + user-scroll abort + short-page clamp, redirect handling, `scrollToTop()` global & targeted).
- `bh-data-table.component.spec.ts`: all tests PASS (`goToPage` invokes `scrollToTop()`, `onSort` does NOT invoke `scrollToTop()`).
- All pre-existing Angular test suites remain 100% PASS (zero regressions).

---

## 3. Manual End-to-End Smoke Scenarios (Desktop & Mobile)

Verify against `http://localhost:4200` (see detailed contract in [scroll-restoration.contract.md](./contracts/scroll-restoration.contract.md)):

1. **Customer Portal Forward Navigation (Desktop + Mobile `< 992px`)**:
   - Open `/hotels/:id`, scroll down to the room types list at the bottom, click **Chọn phòng** to navigate to `/booking`.
   - **Expected**: `/booking` opens instantly at `scrollY = 0` (top header, 3-step stepper, and room hold banner clearly visible).
2. **Browser Back / Forward Scroll Restoration (`Q1: B`)**:
   - Open `/hotels`, scroll halfway down the hotel cards, open a hotel detail in the same tab (or navigate `/my-bookings` → `/notifications`), then click Browser **Back**.
   - **Expected**: The list returns to the previous scroll offset (even after async hotel/booking cards finish loading). Scrolling manually during load immediately yields control to the user.
3. **Pagination Scroll-to-Top vs Filter Isolation (`Q2: A`)**:
   - On `/hotels`, scroll down and toggle a star/amenity filter checkbox → scroll position stays put (no jump).
   - Scroll to the bottom of `/hotels` (or `/frontdesk/reservations`, `/manager/bookings`, `/admin/promotions`) and click **Page 2** → screen jumps instantly to top of the page/content area.
   - On `/hotels/:id`, scroll to Customer Reviews and click **Page 2** of reviews → scrolls instantly (`behavior: 'auto'`) to the top of `#hotel-reviews-section` (not above the hero gallery).
4. **4 Admin / Frontdesk Portals Internal `.page-body` Container**:
   - Log in as `Receptionist`, `HotelManager`, `TenantAdmin`, or `SystemAdmin`.
   - Scroll down inside a long table (e.g. `/frontdesk/reservations` or `/manager/bookings`), then click a different sidebar menu item (e.g. `/frontdesk/folios` or `/manager/promotions`).
   - **Expected**: `.page-body` resets immediately to `scrollTop = 0`. Clicking Browser **Back** restores the previous `.page-body` scroll offset.
5. **Anchor Fragment Preservation (`FR-003`)**:
   - Navigate to a route containing `#fragment` (e.g. `#rooms-section` or `#hotel-reviews-section`).
   - **Expected**: Browser lands on the target section and is NOT overwritten back to `0`.

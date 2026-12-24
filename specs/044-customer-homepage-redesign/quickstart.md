# Quickstart & Validation Guide: Thiết Kế Lại Trang Chủ Khách Hàng (RM-044)

**Feature**: `044-customer-homepage-redesign` (`RM-044`)  
**Date**: 2026-12-23

---

## 1. Automated Verification Commands

### A. Backend Build & Integration Verification
```powershell
Set-Location "d:\DFT\Booking_Hotel\BookingHotel"
dotnet build "src\BookingHotel.HttpApi.Host\BookingHotel.HttpApi.Host.csproj" -m:1 -nr:false --no-restore
dotnet build "test\BookingHotel.EntityFrameworkCore.Tests\BookingHotel.EntityFrameworkCore.Tests.csproj" -m:1 -nr:false --no-restore
```
Run Public Hotel tests (outside sandbox for `vstest` TCP loopback):
```powershell
Set-Location "d:\DFT\Booking_Hotel\BookingHotel"
dotnet test "test\BookingHotel.EntityFrameworkCore.Tests\BookingHotel.EntityFrameworkCore.Tests.csproj" --no-build --filter "FullyQualifiedName~PublicHotel"
```
**Expected**: Build `0 Errors`, tests **100% PASS** (verifying `PopularDestinations` aggregation, `city` filter, and review/bookable-first sorting).

### B. i18n Sync & Angular Build + Unit Tests
```powershell
Set-Location "d:\DFT\Booking_Hotel\BookingHotel\angular"
npm run sync:i18n
npx ngc -p tsconfig.app.json --noEmit
npx sass "src/app/home/home.component.scss" --no-source-map | Out-Null
npx ng test --watch=false --include="**/home.component.spec.ts"
```
**Expected**:
- `sync:i18n`: VI key count === EN key count.
- `ngc`: **0 Errors**.
- `sass`: exit code `0`.
- `home.component.spec.ts`: **100% PASS** (city quick-filter tabs + caching, destination click navigation, wishlist toggle without card navigation, skeleton/error/empty states).

---

## 2. Manual Visual & Responsive Smoke Checklist (`http://localhost:4200`)

1. **Desktop (`1440px`) & Mobile (`375px`) First Fold (`Q1: B`)**:
   - Open `/` → Hero is compact and crisp (`#990000` / `#111111` / `#ffffff`), search bar is immediately usable, `0px` horizontal page overflow.
2. **All 5 Sections Rendered with 100% Real Data (`Q2: A`)**:
   - Platform Deals show real active vouchers; clicking **Nhận ưu đãi** claims into wallet (or routes guests to login).
   - Popular Destinations list real cities with exact hotel counts & photos; clicking a city opens `/hotels` pre-filtered to that city.
   - Featured Hotels show real prices (`RM-031`), review scores (`RM-033`, hidden if 0 reviews), availability badges, and working Wishlist hearts (`RM-037`).
   - Service Commitment Band shows 4 pillars (4 columns on desktop, 2×2 on mobile).
3. **City Quick-Filter Tabs & Mobile Horizontal Snap (`Q3: A`)**:
   - Click a city tab above Featured Hotels → list updates to that city's hotels; clicking back to **Tất cả** restores instantly from cache.
   - On mobile (`375px`), deals, destinations, and featured hotels swipe smoothly horizontally (`scroll-snap`) with next card peeking cleanly.
4. **VI ↔ EN Switch & Zero Purple Drift**:
   - Switch header language `VI` ↔ `EN` → 100% of labels, dates, and badges translate cleanly; zero raw keys and zero purple `text-secondary` text.

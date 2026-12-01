# Quickstart Validation Guide: Unified 3-Field Hotel Search Bar (014)

**Feature**: `014-unified-hotel-search-bar`  
**Prerequisites**:
- .NET 10 SDK & Node.js / Angular CLI installed
- `BookingHotel.HttpApi.Host` and Angular dev server running (no new EF Core migrations required)

---

## 1. Automated Verification Commands

### 1.1 Backend Build & Domain Unit Tests
```powershell
Set-Location 'd:\DFT\Booking_Hotel\BookingHotel'

dotnet build src\BookingHotel.Application\BookingHotel.Application.csproj -m:1 --no-restore
dotnet build src\BookingHotel.HttpApi\BookingHotel.HttpApi.csproj -m:1 --no-restore
dotnet test test\BookingHotel.Domain.Tests\BookingHotel.Domain.Tests.csproj --filter "FullyQualifiedName~PublicHotelDiscoveryDomainServiceTests"
```
**Expected Outcome**:
- 0 build errors across all Backend projects.
- All `PublicHotelDiscoveryDomainServiceTests` pass, including `Rooms` validation (`1..10`, `Rooms <= Guests`), multi-room occupancy calculation (`ceil(Guests / Rooms)`), and `PublicRateUnavailableReason.InsufficientRooms`.

### 1.2 Frontend Type-Check & Production Build
```powershell
Set-Location 'd:\DFT\Booking_Hotel\BookingHotel\angular'

npx ngc -p tsconfig.app.json --noEmit
npm run build
```
**Expected Outcome**:
- 0 strict TypeScript / Angular template errors; clean production bundle.

---

## 2. Manual End-to-End Validation Scenarios

### Scenario 1 — Home Page Unified 3-Box Search Bar & Mandatory Destination (US1)
1. Open `/` and verify the unified 3-box search bar in Booking Hotel `#990000` / `#000000` styling with crisp icons (zero `[X]` squares).
2. Leave Box 1 empty and click Search → confirm localized toast prompts for destination, Box 1 receives focus + red highlight, and page does NOT navigate.
3. Type a city/destination in Box 1 (verify real DB city suggestions appear), click Box 2 to pick a 2-night range in the interactive calendar popover (verify past dates are disabled and summary displays e.g. `Thứ 4, 25 thg 11 - Thứ 6, 27 thg 11 (2 đêm)`), click Box 3 to set `3 người lớn, 1 trẻ em, 2 phòng` (verify summary updates live), then click Search.
4. Confirm browser navigates cleanly to `/hotels` (without stale query params), top compact 3-box bar displays all 3 entered values, and hotels load matching destination, dates, 4 guests & 2 rooms.

### Scenario 2 — Reload Survival, Leave Clearing & Tab Close Clearing (US2)
1. On `/hotels` after Scenario 1, press **`F5` (Reload)** → confirm all 3 search boxes (`destination`, 2-night range, `3 người lớn, 1 trẻ em, 2 phòng`) and filtered hotel results remain **100% intact**.
2. Click a hotel card on `/hotels` → confirm **Hotel Detail (`/hotels/:id`) opens in a NEW browser tab** with `checkIn`, `checkOut`, `guests=4`, `rooms=2` applied, while the original `/hotels` tab stays open with its search state untouched.
3. Back in the `/hotels` tab, click **Trang chủ (`/`)** in the navbar, then click **Khách sạn (`/hotels`)** → confirm old search criteria were completely cleared and the search bar displays clean defaults (empty destination, 1 night, `2 người lớn, 0 trẻ em, 1 phòng`).
4. Repeat a search, then **close the tab** and open `/hotels` in a brand-new tab → confirm old search criteria are completely gone.

### Scenario 3 — Live Search Update on Hotel Listing Page & Bilingual Switch (US3)
1. On `/hotels`, modify Box 1 (new destination), Box 2 (3 nights), and Box 3 (`2 người lớn, 0 trẻ em, 1 phòng`), then click **Tìm khách sạn** → confirm results refresh immediately.
2. Press **`F5`** → confirm the **newly updated** criteria persist (not the previous ones).
3. Switch language **VI ↔ EN** in the topbar → confirm date format, `người lớn/trẻ em/phòng` ↔ `adults/children/rooms`, and labels switch cleanly without clearing user input.

---

## 3. References
- Specification: [spec.md](./spec.md)
- Data Model: [data-model.md](./data-model.md)
- Component, Session & API Contracts: [unified-search-bar-contracts.md](./contracts/unified-search-bar-contracts.md)

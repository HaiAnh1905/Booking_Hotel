# Quickstart Validation Guide: Customer Hotel Discovery Portal (RM-013)

**Feature**: `013-customer-hotel-discovery` (`RM-013`)  
**Prerequisites**:
- .NET 10 SDK & Node.js / Angular CLI installed
- Database migrated via `BookingHotel.DbMigrator` (no new EF Core migrations required for RM-013)
- At least 1 active `Hotel` (`Status = Operating`) with `RoomType` (`BasePrice > 0`) and active `Room` records in the database (plus optionally 1 suspended/closed hotel to verify exclusion)

---

## 1. Automated Verification Commands

### 1.1 Backend Build & Domain Unit Tests
```powershell
Set-Location 'd:\DFT\Booking_Hotel\BookingHotel'

# Build core backend projects
dotnet build src\BookingHotel.Application\BookingHotel.Application.csproj -m:1 --no-restore
dotnet build src\BookingHotel.HttpApi\BookingHotel.HttpApi.csproj -m:1 --no-restore

# Run Domain unit tests (including PublicHotelDiscoveryDomainServiceTests)
dotnet test test\BookingHotel.Domain.Tests\BookingHotel.Domain.Tests.csproj --filter "FullyQualifiedName~PublicHotelDiscoveryDomainServiceTests"
```
**Expected Outcome**:
- Build succeeds with 0 errors.
- All unit tests pass:
  - Stay window normalization & validation (default 1 night, past check-in rejected, `checkOut <= checkIn` rejected, `> 60` nights rejected, invalid guests rejected).
  - Room availability counting excludes inactive, maintenance, out-of-service, blocked, closure-overlapping, assigned overlapping rooms, and unassigned overlapping bookings; clamps at `0`.
  - Rate plan quoting applies branch `CustomBasePrice`, daily `RoomPriceOverride`, `CTA`/`CTD` flags, and falls back to **Standard Base Rate** (`RoomType.BasePrice`) when no active `HotelRatePlan` exists.
  - Unavailable reason precedence (`SoldOut`, `ExceedsMaxOccupancy`, `ClosedToArrival`, `ClosedToDeparture`, `ClosedToArrivalAndDeparture`).

### 1.2 Frontend Type-Check & Production Build
```powershell
Set-Location 'd:\DFT\Booking_Hotel\BookingHotel\angular'

# Strict Angular template + TypeScript compile check
npx ngc -p tsconfig.app.json --noEmit

# Production bundle verification
npm run build
```
**Expected Outcome**:
- `ngc` exits with code 0 (zero strict-mode or template errors).
- `npm run build` succeeds with zero errors.

---

## 2. End-to-End Functional Verification Scenarios

Start Backend (`BookingHotel.HttpApi.Host`) and Frontend (`npm start` in `angular/`), then test **while signed out (anonymous visitor)** and **while signed in (Customer)**:

### Scenario 1 — Home Page (`/`) & Quick Search Handover (US1)
1. Open `/` without logging in.
2. Verify Customer Portal styling (`#990000` deep red, `#000000` black, light clean cards, spaced brand name `Booking Hotel`), Topbar links (`Trang chủ`, `Danh sách khách sạn`), and Vietnamese/English language toggle.
3. Verify **Khách sạn nổi bật** displays real active hotels from DB (or `<bh-empty-state>` if DB has 0 operating hotels — zero fake/mock items).
4. Enter a destination/keyword, pick valid Check-in & Check-out dates, select Guests = `2`, and click **Tìm kiếm**.
5. Confirm browser navigates to `/hotels?keyword=...&checkIn=...&checkOut=...&guests=2` with filters automatically applied.

### Scenario 2 — Hotel Listing Page (`/hotels`) Filters, Sort & Security (US2)
1. Confirm **only** `HotelStatus.Operating` hotels appear (suspended/maintenance/closed hotels are completely absent).
2. Test combining filters: City dropdown (populated from active DB cities), Star Rating (`1–5`), Min/Max Price, Dates, and Guests.
3. Reload the browser (`F5`) and verify URL query parameters restore the exact same filters and results.
4. Change Sort order (`Mặc định`, `Giá thấp đến cao`, `Giá cao đến thấp`, `Hạng sao cao nhất`) and verify card ordering updates accurately (hotels without pricing show `"Đang cập nhật giá"` instead of `0 ₫`).
5. Apply an impossible filter combination → confirm `<bh-empty-state>` renders with working **Đặt lại bộ lọc** button.

### Scenario 3 — Hotel Detail & Rooms Page (`/hotels/:id`) & Stay Summary Modal (US3)
1. Click a hotel card from `/hotels` → verify `/hotels/:id` retains `checkIn`, `checkOut`, and `guests` query parameters.
2. Verify public hotel profile (name, star rating, address, city, phone, email, check-in/out times, description, amenities, house rules) and breadcrumb navigation.
3. Inspect the **Danh sách hạng phòng** section:
   - Confirm Room Types display area (`m²`), standard/max occupancy, amenities, and real available count (`"Còn X phòng"` / `"Hết phòng"`).
   - Confirm **zero** internal physical room numbers (e.g., `201`, `202`) appear anywhere in UI or network JSON response (`GET /api/app/public/hotels/{id}`).
   - Confirm active `HotelRatePlan` rows reflect RM-011 base price + daily overrides + `CTA`/`CTD` flags; for a hotel without configured `HotelRatePlan`s, confirm automatic **Giá tiêu chuẩn** (`Standard Base Rate`) renders from `RoomType.BasePrice`.
4. Change dates or increase Guests above a Room Type's `MaxOccupancy` right on the detail page and click **Cập nhật** → verify instant recalculation and disabled button + clear reason badge on ineligible quotes.
5. Click **Chọn phòng** on an available rate quote → confirm the **Stay Selection Summary Modal** opens with backend-calculated total price, Sign In/Register CTA (when anonymous), and next-phase checkout notice (verify zero rows inserted into `AppBookings`).
6. Navigate directly to `/hotels/<suspended-or-invalid-guid>` → confirm graceful Not Found / Unavailable state with button back to `/hotels`.

---

## 3. References
- API & Route Contracts: [public-hotel-discovery-api.md](./contracts/public-hotel-discovery-api.md)
- Entities, DTOs & Invariants: [data-model.md](./data-model.md)
- Feature Specification: [spec.md](./spec.md)

# Implementation Plan: Hoàn Thiện Bộ Kiểm Thử Tự Động Backend & Angular (RM-026)

**Branch**: `026-automated-test-suite` | **Date**: 2026-12-09 | **Spec**: [spec.md](./spec.md)  
**Input**: Feature specification from `/specs/026-automated-test-suite/spec.md`

---

## Summary

Thiết lập bộ kiểm thử tự động thực chất cho cả 2 tầng:
1. **Backend Integration Tests (ABP EF Core SQLite In-Memory)**:
   - Theo đúng kiến trúc 2 lớp của ABP (`BookingHotel.Application.Tests` abstract tests + `BookingHotel.EntityFrameworkCore.Tests` concrete `EfCore*Tests`), bao phủ 5 nhóm dịch vụ trọng yếu chưa có test:
     1. `BookingPaymentAppServiceTests` (luồng tiền trực tuyến, callback HMAC-SHA512, idempotency, chặn chữ ký giả, chặn đơn `Cancelled`/`NoShow`).
     2. `CustomerBookingAppServiceTests` (tạo đơn + snapshot, `IdempotencyKey`, chặn hết phòng, hủy đơn tính hoàn tiền, chống IDOR).
     3. `ManagerBookingAppServiceTests` (tạo đơn trực tiếp, xác nhận/từ chối, No-Show & `WaivePenalty`, chặn thao tác chéo khách sạn).
     4. `HotelAppServiceTests` (CRUD khách sạn, chặn trùng mã, tạm ngưng & kích hoạt lại).
     5. `TenantServicesTests` (`TenantRatePlanAppService`, `TenantOrganizationAppService`, `TenantDashboardAppService`, `TenantReportAppService`).
2. **Frontend Angular Unit Tests (Vitest 4 + jsdom headless)**:
   - Thiết lập bộ lõi **8 file `*.spec.ts`** chạy nhanh qua `npx ng test --watch=false` không cần Chrome:
     1. `angular/src/app/shared/pipes/bh-date.pipe.spec.ts`
     2. `angular/src/app/shared/components/date-input/bh-date-input.component.spec.ts`
     3. `angular/src/app/shared/components/searchable-select/bh-searchable-select.component.spec.ts`
     4. `angular/src/app/admin/guards/role-guards.spec.ts`
     5. `angular/src/app/admin/services/folio/folio.service.spec.ts`
     6. `angular/src/app/admin/services/frontdesk/frontdesk.service.spec.ts`
     7. `angular/src/app/public/services/booking-payment.service.spec.ts`
     8. `angular/src/app/public/services/customer-booking.service.spec.ts`

---

## Technical Context

- **Backend Test Harness**: xUnit + Shouldly + ABP `BookingHotelApplicationTestBase<TStartupModule>` + EF Core SQLite In-Memory (`BookingHotelEntityFrameworkCoreTestModule`).
- **Frontend Test Harness**: Angular CLI 22 `@angular/build:unit-test` với `vitest` 4.0 và `jsdom` 27 (đã cài sẵn trong `angular/package.json`).
- **Database Schema Impact**: **Không thay đổi** (0 migrations).
- **Production Code Impact**: Chỉ viết test; không sửa đổi hành vi sản phẩm trừ khi test phát hiện bug thực sự.

---

## Project Structure (Test Files to Create)

### Backend (`BookingHotel/test/`)
- `BookingHotel.Application.Tests/Payments/BookingPaymentAppServiceTests.cs`
- `BookingHotel.Application.Tests/PublicBookings/CustomerBookingAppServiceTests.cs`
- `BookingHotel.Application.Tests/Manager/ManagerBookingAppServiceTests.cs`
- `BookingHotel.Application.Tests/Hotels/HotelAppServiceTests.cs`
- `BookingHotel.Application.Tests/Tenant/TenantServicesTests.cs`
- `BookingHotel.EntityFrameworkCore.Tests/EntityFrameworkCore/Applications/EfCoreBookingPaymentAppServiceTests.cs`
- `BookingHotel.EntityFrameworkCore.Tests/EntityFrameworkCore/Applications/EfCoreCustomerBookingAppServiceTests.cs`
- `BookingHotel.EntityFrameworkCore.Tests/EntityFrameworkCore/Applications/EfCoreManagerBookingAppServiceTests.cs`
- `BookingHotel.EntityFrameworkCore.Tests/EntityFrameworkCore/Applications/EfCoreHotelAppServiceTests.cs`
- `BookingHotel.EntityFrameworkCore.Tests/EntityFrameworkCore/Applications/EfCoreTenantServicesTests.cs`

### Frontend (`BookingHotel/angular/src/app/`)
- `shared/pipes/bh-date.pipe.spec.ts`
- `shared/components/date-input/bh-date-input.component.spec.ts`
- `shared/components/searchable-select/bh-searchable-select.component.spec.ts`
- `admin/guards/role-guards.spec.ts`
- `admin/services/folio/folio.service.spec.ts`
- `admin/services/frontdesk/frontdesk.service.spec.ts`
- `public/services/booking-payment.service.spec.ts`
- `public/services/customer-booking.service.spec.ts`

---

## Verification Plan
1. Build `BookingHotel.EntityFrameworkCore.Tests` (`--no-restore -nr:false -m:1`, 0 Errors).
2. Run `dotnet test test/BookingHotel.Domain.Tests/BookingHotel.Domain.Tests.csproj --no-build` → 100% PASS.
3. Run `dotnet test test/BookingHotel.EntityFrameworkCore.Tests/BookingHotel.EntityFrameworkCore.Tests.csproj --no-build` → 100% PASS (toàn bộ test cũ + 5 bộ Integration Tests mới).
4. Run `npx ng test --watch=false` trong `BookingHotel/angular/` → 8 file `*.spec.ts` chạy headless 100% PASS.
5. Run `npx ngc -p tsconfig.app.json --noEmit` trong `BookingHotel/angular/` → 0 Errors.

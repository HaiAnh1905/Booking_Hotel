# Tasks: Hoàn Thiện Bộ Kiểm Thử Tự Động Backend & Angular (RM-026)

**Input**: Design documents from `/specs/026-automated-test-suite/`  
**Prerequisites**: [plan.md](./plan.md), [spec.md](./spec.md)

---

## Phase 1: Backend Integration Tests — Luồng Tiền & Đặt Phòng Khách Hàng (`US1`, `US2`)

- [x] T001 [P] [US1] Create `BookingPaymentAppServiceTests<TStartupModule>` in `test/BookingHotel.Application.Tests/Payments/BookingPaymentAppServiceTests.cs` (initiate online payment, valid HMAC simulated callback → `Succeeded`/`Paid`/`Confirmed`, idempotent duplicate callback, invalid HMAC rejection, block payment on `Cancelled`/`NoShow` booking)
- [x] T002 [P] [US1] Create `EfCoreBookingPaymentAppServiceTests` in `test/BookingHotel.EntityFrameworkCore.Tests/EntityFrameworkCore/Applications/EfCoreBookingPaymentAppServiceTests.cs`
- [x] T003 [P] [US2] Create `CustomerBookingAppServiceTests<TStartupModule>` in `test/BookingHotel.Application.Tests/PublicBookings/CustomerBookingAppServiceTests.cs` (create booking + pricing snapshot, `IdempotencyKey` deduplication, sold-out room blocking, flexible cancellation + refund calculation, cross-customer IDOR rejection)
- [x] T004 [P] [US2] Create `EfCoreCustomerBookingAppServiceTests` in `test/BookingHotel.EntityFrameworkCore.Tests/EntityFrameworkCore/Applications/EfCoreCustomerBookingAppServiceTests.cs`

---

## Phase 2: Backend Integration Tests — Quản Trị Khách Sạn & Chuỗi Tenant (`US3`, `US4`)

- [x] T005 [P] [US3] Create `ManagerBookingAppServiceTests<TStartupModule>` in `test/BookingHotel.Application.Tests/Manager/ManagerBookingAppServiceTests.cs` (create direct booking, confirm/reject booking, mark No-Show with & without `WaivePenalty` + room release + audit log, block cross-hotel access)
- [x] T006 [P] [US3] Create `EfCoreManagerBookingAppServiceTests` in `test/BookingHotel.EntityFrameworkCore.Tests/EntityFrameworkCore/Applications/EfCoreManagerBookingAppServiceTests.cs`
- [x] T007 [P] [US3] Create `HotelAppServiceTests<TStartupModule>` in `test/BookingHotel.Application.Tests/Hotels/HotelAppServiceTests.cs` (create/get/update hotel, duplicate code rejection, suspend & resume hotel status transitions)
- [x] T008 [P] [US3] Create `EfCoreHotelAppServiceTests` in `test/BookingHotel.EntityFrameworkCore.Tests/EntityFrameworkCore/Applications/EfCoreHotelAppServiceTests.cs`
- [x] T009 [P] [US4] Create `TenantServicesTests<TStartupModule>` in `test/BookingHotel.Application.Tests/Tenant/TenantServicesTests.cs` (`TenantRatePlanAppService` CRUD + duplicate code check, `TenantOrganizationAppService` get/update, `TenantDashboardAppService` & `TenantReportAppService` KPI/revenue aggregation)
- [x] T010 [P] [US4] Create `EfCoreTenantServicesTests` in `test/BookingHotel.EntityFrameworkCore.Tests/EntityFrameworkCore/Applications/EfCoreTenantServicesTests.cs`

---

## Phase 3: Frontend Angular Unit Tests — Vitest + jsdom (`US5`)

- [x] T011 [P] [US5] Create `angular/src/app/shared/pipes/bh-date.pipe.spec.ts` (Vietnamese `DD/MM/YYYY` & `DD/MM/YYYY HH:mm`, English `MM/DD/YYYY` & `MM/DD/YYYY HH:mm`, null/empty/invalid handling)
- [x] T012 [P] [US5] Create `angular/src/app/shared/components/date-input/bh-date-input.component.spec.ts` (CVA `writeValue`, localized display VI/EN, custom popover open/select/clear/today, `min`/`max` range disabling)
- [x] T013 [P] [US5] Create `angular/src/app/shared/components/searchable-select/bh-searchable-select.component.spec.ts` (options rendering, search filtering, selection emit, clear button)
- [x] T014 [P] [US5] Create `angular/src/app/admin/guards/role-guards.spec.ts` (allow/block routing for `Customer`, `Receptionist`, `HotelManager`, `TenantAdmin`, `SystemAdmin`)
- [x] T015 [P] [US5] Create HTTP Service unit tests:
  - `angular/src/app/admin/services/folio/folio.service.spec.ts`
  - `angular/src/app/admin/services/frontdesk/frontdesk.service.spec.ts`
  - `angular/src/app/public/services/booking-payment.service.spec.ts`
  - `angular/src/app/public/services/customer-booking.service.spec.ts`

---

## Phase 4: Full Verification & Roadmap Closure

- [x] T016 Build `BookingHotel.EntityFrameworkCore.Tests` (`--no-restore -nr:false -m:1`) and run `dotnet test` on both `BookingHotel.Domain.Tests` and `BookingHotel.EntityFrameworkCore.Tests` verifying 100% PASS
- [x] T017 Run `npx ng test --watch=false` and `npx ngc -p tsconfig.app.json --noEmit` inside `angular/` verifying 100% PASS and 0 TypeScript errors
- [x] T018 Mark all tasks `[x]` and update `RM-026` status to `xong` with full test counts in `../docs/roadmap.md`

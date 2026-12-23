# Tasks: Tự Động Hóa Xử Lý No-Show, Giải Phóng Phòng & Khôi Phục Có Kiểm Soát (RM-025)

**Input**: Design documents from `/specs/025-auto-noshow-management/`  
**Prerequisites**: [plan.md](./plan.md), [spec.md](./spec.md), [data-model.md](./data-model.md), [contracts/noshow-api.md](./contracts/noshow-api.md)

**Tests**: Bao gồm Domain Unit Tests (`BookingHotel.Domain.Tests`) cho `NoShowDomainService` (tính giờ cắt cùng ngày / ngày hôm sau, `LateArrivalHoldUntil`, quyền xác nhận thủ công sau `StandardCheckInTime` + cảnh báo trước giờ cắt, tính phí phạt theo Rate Plan snapshot `IsRefundable = false/true` + fallback, tính `RefundDueAmount`, và đánh giá điều kiện `Reinstate`).

**Organization**: Các task được nhóm theo 5 User Stories (`US1`–`US5`) theo đúng thứ tự DDD của ABP Framework (`Domain.Shared` → `Domain` → `EntityFrameworkCore` → `Application.Contracts` → `Application` → `HttpApi` → `Angular`).

---

## Phase 1: Setup (Permissions, Enums & Localization VI/EN)

- [x] T001 [P] Add `BookingHotelPermissions.Bookings.MarkNoShow` in `src/BookingHotel.Domain.Shared/Permissions/BookingHotelPermissions.cs`, register it in `src/BookingHotel.Application.Contracts/Permissions/BookingHotelPermissionDefinitionProvider.cs`, and grant it to `Receptionist`, `HotelManager`, `TenantAdmin`, `SystemAdmin` in `src/BookingHotel.Domain/Data/BookingHotelDataSeedContributor.cs`
- [x] T002 [P] Extend `StayOperationActionType` with `ManualNoShow`, `AutoNoShow`, `LateArrivalHoldRecorded`, `NoShowReinstated` in `src/BookingHotel.Domain.Shared/Bookings/BookingEnums.cs` and extend `ApprovalTicketType` with `NoShowReinstate = 9` in `src/BookingHotel.Domain.Shared/Approvals/ApprovalEnums.cs`
- [x] T003 [P] Add complete bilingual localization keys `NoShow:*`, `Approvals:Type:NoShowReinstate`, and `BookingHotel:*` No-Show error messages in `src/BookingHotel.Domain.Shared/Localization/BookingHotel/vi.json`, `en.json`, and `angular/src/app/shared/localization/fallback-localizations.ts`

---

## Phase 2: Foundational (Entities, Domain Service, Migration & Unit Tests)

- [x] T004 [P] Extend `Hotel` entity with `AutoNoShowEnabled` (default `true`), `NoShowCutoffTime` (default `23:59:00`), `NoShowCutoffNextDay` (default `false`) in `src/BookingHotel.Domain/Hotels/Hotel.cs`
- [x] T005 [P] Extend `Booking` entity with `NoShowProcessedAt`, `NoShowReason`, `IsAutoNoShow`, `IsLateArrivalGuaranteed`, `LateArrivalHoldUntil`, `LateArrivalNotes`, `NoShowReinstatedAt` in `src/BookingHotel.Domain/Bookings/Booking.cs`
- [x] T006 Implement pure `NoShowDomainService` (`CalculateHotelCutoffLocal`, `CalculateEffectiveCutoffLocal`, `EvaluateManualNoShowEligibility`, `CalculateNoShowPenaltyFromSnapshot`, `CanReinstateOnDate`) in `src/BookingHotel.Domain/Bookings/NoShowDomainService.cs`
- [x] T007 Configure new columns and index `IX_AppBookings_Hotel_Status_CheckInDate` in `src/BookingHotel.EntityFrameworkCore/EntityFrameworkCore/BookingHotelDbContext.cs`, generate EF Core migration `Add_Auto_NoShow_And_Late_Arrival`, and apply via `BookingHotel.DbMigrator`
- [x] T008 [P] Write comprehensive Domain Unit Tests in `test/BookingHotel.Domain.Tests/Bookings/NoShowDomainServiceTests.cs` covering same-day/next-day cutoffs, Late Arrival Hold extension, manual eligibility + before-cutoff warning, Non-Refundable vs Refundable Rate Plan penalty calculation, RefundDue, and Reinstate date guards

---

## Phase 3: User Story 1 — Hotel Manager cấu hình giờ No-show Cut-off (`/manager/hotel-profile`) (Priority: P1)

- [x] T009 [US1] Extend `HotelProfileDto` and `UpdateHotelProfileDto` with `AutoNoShowEnabled`, `NoShowCutoffTime`, `NoShowCutoffNextDay` in `src/BookingHotel.Application.Contracts/Manager/HotelProfile/HotelProfileDtos.cs` and wire persistence in `src/BookingHotel.Application/Manager/HotelProfile/ManagerHotelProfileAppService.cs`
- [x] T010 [US1] Update `angular/src/app/admin/services/manager/manager-hotel-profile.service.ts` and `angular/src/app/admin/manager/hotel-profile/hotel-profile.component.{ts,html,scss}` to add the **No-Show Cut-off Policy** configuration card (toggle `AutoNoShowEnabled`, time picker, same-day vs next-day `BhSearchableSelectComponent`, bilingual helper summary)

---

## Phase 4: User Stories 2, 3 & 5 — Shared No-Show Engine, AutoNoShowWorker, Rate Plan Penalty, Audit & Email (Priority: P1)

- [x] T011 [P] [US2] Create Frontdesk No-Show, Late Arrival Hold, and Reinstate DTOs (`FrontdeskNoShowPreviewDto`, `FrontdeskMarkNoShowInput`, `NoShowExecutionResultDto`, `SetLateArrivalHoldInput`, `ReinstateNoShowPreviewDto`, `ReinstateNoShowInput`, `ReinstateNoShowResultDto`) in `src/BookingHotel.Application.Contracts/Frontdesk/Dtos/FrontdeskNoShowDtos.cs`
- [x] T012 [US2] [US3] [US5] Implement `NoShowProcessingService` (`PreviewNoShowAsync`, `ExecuteNoShowAsync` under `AcquireBookingLockAsync` checking `Confirmed && ActualCheckInTime == null`, releasing all active `RoomAssignment`s + recalculating `Room.OccupancyStatus`, calculating Rate Plan penalty via `NoShowDomainService`, syncing `FolioSyncService`, writing `StayOperationAuditLog`, publishing `BookingMarkedNoShow` In-App + Email notification) in `src/BookingHotel.Application/Bookings/NoShowProcessingService.cs`
- [x] T013 [US3] Implement `AutoNoShowWorker` (`BackgroundService`, configurable interval default 5m, cross-tenant scan with `IDataFilter.Disable<IMultiTenant>()`, per-hotel `Hotel.TimeZoneId` cutoff evaluation respecting `LateArrivalHoldUntil`, isolated per-booking UoW + lock) in `src/BookingHotel.Application/Bookings/AutoNoShowWorker.cs` and register it in `src/BookingHotel.HttpApi.Host/BookingHotelHttpApiHostModule.cs`
- [x] T014 [US5] Refactor `ManagerBookingAppService.MarkNoShowAsync` in `src/BookingHotel.Application/Manager/Bookings/ManagerBookingAppService.cs` to delegate to `NoShowProcessingService` (preserving Manager `WaivePenalty` & `PenaltyAmountOverride` capabilities with full `StayOperationAuditLog` trail)
- [x] T015 [US2] Expose `PreviewNoShowAsync`, `MarkNoShowAsync`, and `SetLateArrivalHoldAsync` in `src/BookingHotel.Application/Frontdesk/FrontdeskReservationAppService.cs` and `src/BookingHotel.HttpApi/Controllers/Frontdesk/FrontdeskReservationController.cs` (and expose `NoShowProcessedAt`, `IsAutoNoShow`, `NoShowReason`, `IsLateArrivalGuaranteed`, `LateArrivalHoldUntil` on reservation detail/list DTOs)

---

## Phase 5: User Story 4 — Chặn Check-in đơn `NoShow` & Quy trình Khôi phục Booking có Kiểm soát (`Reinstate`) (Priority: P1)

- [x] T016 [US4] Enforce strict `BookingHotel:CannotCheckInNoShowBooking` guard in `FrontdeskReservationAppService.CheckInAsync` (`src/BookingHotel.Application/Frontdesk/FrontdeskReservationAppService.cs`)
- [x] T017 [US4] Implement `PreviewReinstateNoShowAsync`, `ReinstateNoShowAsync` (direct execution for `Bookings.ApproveException` or creating `OperationalApprovalTicket` with `ApprovalTicketType.NoShowReinstate = 9`), and `ApplyApprovedReinstateTicketAsync` (re-verifying real room inventory under lock for `max(hotelToday, CheckInDate) → CheckOutDate`, restoring `Confirmed` + original dates/total, resetting `PenaltyAmount = 0`, `RoomAssignmentStatus = Unassigned`, reopening `Folio`, writing `StayOperationAuditLog(NoShowReinstated)`) in `src/BookingHotel.Application/Bookings/NoShowProcessingService.cs`
- [x] T018 [US4] Expose `PreviewReinstateNoShowAsync` and `ReinstateNoShowAsync` endpoints in `FrontdeskReservationAppService.cs` & `FrontdeskReservationController.cs`, and hook `OperationalApprovalAppService.ApproveAsync` (`src/BookingHotel.Application/Approvals/OperationalApprovalAppService.cs`) to execute `ApplyApprovedReinstateTicketAsync` when approving `NoShowReinstate` tickets

---

## Phase 6: Frontend UI (Frontdesk Reservations & Manager Approvals)

- [x] T019 [P] [US2] [US4] Extend `angular/src/app/admin/services/frontdesk/frontdesk-reservation.service.ts` with typed DTOs and methods (`previewNoShow`, `markNoShow`, `setLateArrivalHold`, `previewReinstateNoShow`, `reinstateNoShow`)
- [x] T020 [US2] [US4] Update `angular/src/app/admin/frontdesk/reservations/frontdesk-reservations.component.{ts,html,scss}` to add:
  - **Đánh dấu No-Show** button + modal with Rate Plan penalty preview, before-cutoff warning banner, and mandatory reason (for `Confirmed` bookings)
  - **Báo đến muộn (Late Arrival Hold)** button + modal with `BhDateInputComponent` + time selection & notes, plus visual badge on rows with active hold
  - **Kiểm tra & Khôi phục No-Show (Reinstate)** button + modal on `NoShow` bookings showing live remaining-stay inventory check, direct Reinstate / submit approval ticket, or clear "hết phòng — cần tạo đơn mới" guidance (and hide/disable Check-in button for `NoShow`)
- [x] T021 [P] [US4] Update `angular/src/app/admin/services/operational-approval.service.ts` and `angular/src/app/admin/manager/manager-approvals/manager-approvals.component.ts` to render `ApprovalTicketType.NoShowReinstate = 9` (`Approvals:Type:NoShowReinstate`)

---

## Phase 7: Verification, Restart & Roadmap Closure

- [x] T022 Build `BookingHotel.HttpApi.Host` and `BookingHotel.Domain.Tests` (`--no-restore -nr:false -m:1`, 0 Errors / 0 Warnings in RM-025 code)
- [x] T023 Run `dotnet test test/BookingHotel.Domain.Tests/BookingHotel.Domain.Tests.csproj --no-build` verifying 100% PASS (existing 113 + new `NoShowDomainServiceTests`)
- [x] T024 Run `npx ngc -p tsconfig.app.json --noEmit` inside `angular/` verifying 0 Errors and 0 native `<select>` elements in modified templates
- [x] T025 Restart `BookingHotel.HttpApi.Host` (confirming `AutoNoShowWorker` starts cleanly) and update `RM-025` status to `xong` in `../docs/roadmap.md`

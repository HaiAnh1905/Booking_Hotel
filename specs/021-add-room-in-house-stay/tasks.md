---
description: "Task list for RM-021 Add Room to In-House Stay implementation"
---

# Tasks: Đặt Thêm Phòng Trong Thời Gian Đang Lưu Trú (RM-021)

**Input**: Design documents from `/specs/021-add-room-in-house-stay/`  
**Prerequisites**: [plan.md](plan.md), [spec.md](spec.md), [research.md](research.md), [data-model.md](data-model.md), [contracts/add-room-in-house-api.yaml](contracts/add-room-in-house-api.yaml), [quickstart.md](quickstart.md)

**Organization**: Tasks are grouped by User Story (`US1`–`US4`) so each increment is independently testable and follows strict DDD + Constitution v1.6.0.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies)
- **[Story]**: Which user story this task belongs to (`US1`, `US2`, `US3`, `US4`)
- Paths are relative to `BookingHotel/` repository root.

---

## Phase 1: Setup & Localization Contracts

**Purpose**: Prepare shared enums and bilingual VI/EN localization keys required across Backend & Frontend.

- [X] T001 Add `BookingRoomAdditionMode` enum (`SameBookingMerge = 1`, `LinkedBooking = 2`) and `StayOperationAuditActionType.AddRoomInHouse = 17` in `src/BookingHotel.Domain.Shared/Bookings/BookingEnums.cs`
- [X] T002 [P] Add full Vietnamese RM-021 localization keys (UI labels, mode badges, error codes, audit action, checkout reminder) in `src/BookingHotel.Domain.Shared/Localization/BookingHotel/vi.json`
- [X] T003 [P] Add full English RM-021 localization keys (100% parity with `vi.json`) in `src/BookingHotel.Domain.Shared/Localization/BookingHotel/en.json`
- [X] T004 [P] Add matching VI/EN RM-021 fallback localization keys in `angular/src/app/shared/localization/fallback-localizations.ts`

---

## Phase 2: Foundational (Domain Entities, Domain Service, EF Core Migration & Contracts)

**Purpose**: Core database schema, domain invariants, unit tests, and API contracts that block all User Stories.

**⚠️ CRITICAL**: No User Story work can begin until this phase is complete.

- [X] T005 Add nullable `ParentBookingId` (`Guid?`) property to `Booking` in `src/BookingHotel.Domain/Bookings/Booking.cs`
- [X] T006 [P] Create `BookingRoomAddition` entity (`FullAuditedAggregateRoot<Guid>, IMultiTenant`) in `src/BookingHotel.Domain/Bookings/BookingRoomAddition.cs`
- [X] T007 Create `BookingRoomAdditionDomainService` with `ResolveAdditionMode`, `ValidateAdditionInputs`, `ValidatePhysicalRoomSelection`, and `ValidatePriceConsistency` (no Early Check-in fee applied) in `src/BookingHotel.Domain/Bookings/BookingRoomAdditionDomainService.cs`
- [X] T008 Register `DbSet<BookingRoomAddition> BookingRoomAdditions`, map `AppBookingRoomAdditions` table/indexes, and map `Booking.ParentBookingId` + filtered index in `src/BookingHotel.EntityFrameworkCore/EntityFrameworkCore/BookingHotelDbContext.cs`
- [X] T009 Generate EF Core migration `Add_Booking_Room_Additions_And_Parent_Link` in `src/BookingHotel.EntityFrameworkCore/Migrations/` and apply via `BookingHotel.DbMigrator.exe` (Host + Tenant DBs)
- [X] T010 [P] Create `FrontdeskAddRoomDtos.cs` (`PreviewAddRoomInputDto`, `PreviewAddRoomResultDto`, `AddRoomRoomTypeOptionDto`, `AddRoomPhysicalRoomOptionDto`, `AddRoomGuestInputDto`, `ConfirmAddRoomInputDto`, `ConfirmAddRoomResultDto`, `BookingRoomAdditionDto`, `LinkedStayBookingSummaryDto`) in `src/BookingHotel.Application.Contracts/Frontdesk/FrontdeskAddRoomDtos.cs`
- [X] T011 [P] Extend `IFrontdeskReservationAppService` with `PreviewAddRoomAsync`, `ConfirmAddRoomAsync`, `GetRoomAdditionsAsync` in `src/BookingHotel.Application.Contracts/Frontdesk/IFrontdeskReservationAppService.cs`
- [X] T012 [P] Write comprehensive unit tests for `BookingRoomAdditionDomainService` (SameBookingMerge vs LinkedBooking for mid-stay/diff-type/diff-dates/diff-rateplan, zero Early Check-in fee, immediate clean-room validation, price mismatch guard, date/count bounds) in `test/BookingHotel.Domain.Tests/Bookings/BookingRoomAdditionDomainServiceTests.cs`

**Checkpoint**: Migration applied, Domain unit tests PASS, contracts ready.

---

## Phase 3: User Story 1 — Xem trước Khả dụng & Báo giá Đặt thêm Phòng (Priority: P1) 🎯 MVP

**Goal**: Frontdesk opens the Add Room modal from any `CheckedIn` booking, selects room type, dates, rate plan, and rooms count, and receives 100% server-computed availability, mode (`SameBookingMerge` vs `LinkedBooking`), dynamic nightly breakdown, and selectable physical rooms.

**Independent Test**: Open Add Room modal on a `CheckedIn` booking → verify default values, nightly breakdown, room-type switching, physical room clean/conflict filtering, and mode switching between Merge and Linked Booking.

- [X] T013 [US1] Implement `PreviewAddRoomAsync` in `src/BookingHotel.Application/Frontdesk/FrontdeskReservationAppService.cs` (validate `CheckedIn` + hotel access, compute hotel timezone today, room type availability & CTA/CTD, dynamic nightly pricing via `RM-011` without Early Check-in fee, physical room cleanliness + `RM-018` turnover buffer conflicts, and `ResolveAdditionMode`)
- [X] T014 [US1] Add `[HttpPost("{id:guid}/add-room/preview")]` endpoint in `src/BookingHotel.HttpApi/Controllers/Frontdesk/FrontdeskReservationController.cs`
- [X] T015 [P] [US1] Add TypeScript DTO interfaces and `previewAddRoom`, `confirmAddRoom`, `getRoomAdditions` methods in `angular/src/app/admin/services/frontdesk/frontdesk.service.ts`
- [X] T016 [US1] Create `FrontdeskAddRoomModalComponent` (`.ts`, `.html`, `.scss`) with `<bh-searchable-select>` for Room Type & Rate Plan, date range & rooms count inputs, live Preview loading, mode badge, nightly breakdown table, selectable physical room cards with unavailable reasons, guest-per-room inputs, and red non-bold `*` required indicators in `angular/src/app/admin/frontdesk/components/frontdesk-add-room-modal/`

**Checkpoint**: US1 Preview works end-to-end with zero client-side financial calculation.

---

## Phase 4: User Story 2 — Xác nhận Đặt thêm Phòng Cùng Hạng & Gộp trực tiếp vào Đơn Hiện tại (Priority: P1)

**Goal**: Atomically merge newly added rooms into the existing `CheckedIn` booking when same room type + same check-in date (`== today`) + same check-out date + same rate plan, with concurrency locking, price-drift guard, physical room `Occupied` update, `BookingRoomAddition` history, and `StayOperationAuditLog`.

**Independent Test**: Add 1 clean same-type room on check-in day → verify `RoomsCount` increments, new `RoomAssignment` & `BookingRoomGuest` created, room becomes `Occupied`, `TotalAmount` & `OutstandingAmount` updated with `0` payment transactions created, and audit/history persisted.

- [X] T017 [US2] Implement atomic `ConfirmAddRoomAsync` (branch `BookingRoomAdditionMode.SameBookingMerge`) with `IStayInventoryLockProvider.AcquireRoomTypeAndBookingLockAsync`, transactional UoW, re-validation of inventory/clean rooms/price consistency (`ExpectedAdditionalAmount`), new `RoomAssignment` & `BookingRoomGuest` rows, `Booking.RoomsCount` + `TotalAmount` + `PaymentStatus` update (0 auto payments), `BookingRoomAddition` insert, `StayOperationAuditLog` insert, and `RecalculateRoomOccupancyStatusAsync` in `src/BookingHotel.Application/Frontdesk/FrontdeskReservationAppService.cs`
- [X] T018 [US2] Add `[HttpPost("{id:guid}/add-room")]` and `[HttpGet("{id:guid}/room-additions")]` endpoints in `src/BookingHotel.HttpApi/Controllers/Frontdesk/FrontdeskReservationController.cs`
- [X] T019 [US2] Wire confirm submission, price-changed auto-reload handling, and success toast in `angular/src/app/admin/frontdesk/components/frontdesk-add-room-modal/frontdesk-add-room-modal.component.ts`

**Checkpoint**: SameBookingMerge works atomically with full concurrency protection.

---

## Phase 5: User Story 3 — Đặt thêm Phòng Khác Hạng hoặc Khác Ngày (Tạo Đơn Liên kết) (Priority: P1)

**Goal**: Atomically create a `LinkedBooking` attached to `ParentBookingId` (inheriting `GuestId` & identity verification) when adding mid-stay (`CheckInDate > parent.CheckInDate`), different room type, different check-out date, or different rate plan — setting `CheckedIn`/`Occupied` if immediate today or `Confirmed`/`Reserved` if future date.

**Independent Test**: Add a different room type (or tomorrow's check-in) from a `CheckedIn` booking → verify new `Booking` created with `ParentBookingId`, inherited `GuestId`, correct status (`CheckedIn` vs `Confirmed`), room occupancy (`Occupied` vs `Reserved`), `0` auto payments, and dual audit logs.

- [X] T020 [US3] Implement `BookingRoomAdditionMode.LinkedBooking` branch inside `ConfirmAddRoomAsync` in `src/BookingHotel.Application/Frontdesk/FrontdeskReservationAppService.cs` (create linked `Booking` inheriting `GuestId`, booker info & identity verification; build pricing snapshot; assign rooms & guests; set `CheckedIn`+`Occupied` if immediate or `Confirmed`+`Reserved` if future; insert `BookingRoomAddition` and dual `StayOperationAuditLog` for parent + linked booking)
- [X] T021 [US3] Implement `GetRoomAdditionsAsync` and populate `ParentBookingId`, `ParentBookingCode`, `LinkedBookings`, and `RoomAdditions` in `BuildDetailDtoAsync` and `LinkedGroupBookings` in `PreviewCheckOutAsync` in `src/BookingHotel.Application/Frontdesk/FrontdeskReservationAppService.cs`
- [X] T022 [P] [US3] Extend `FrontdeskReservationDetailDto` (`ParentBookingId`, `ParentBookingCode`, `LinkedBookings`, `RoomAdditions`) in `src/BookingHotel.Application.Contracts/Frontdesk/FrontdeskReservationDtos.cs` and `FrontdeskCheckOutPreviewDto` (`LinkedGroupBookings`) in `src/BookingHotel.Application.Contracts/Frontdesk/Dtos/FrontdeskCheckOutDtos.cs`
- [X] T023 [US3] Add non-blocking linked-group reminder banner (showing linked booking codes, status, and remaining balance) to `angular/src/app/admin/frontdesk/components/frontdesk-checkout-modal/frontdesk-checkout-modal.component.html` and `.ts`

**Checkpoint**: Both `SameBookingMerge` and `LinkedBooking` modes work end-to-end, including Check-out non-blocking group reminder.

---

## Phase 6: User Story 4 — Minh bạch Lịch sử Thêm phòng, Kiểm toán & Hiển thị Xuyên suốt 3 Cổng (Priority: P2)

**Goal**: Expose the **Đặt thêm phòng** action across Frontdesk Reservations, Room Rack, and Room Timeline; display room addition history & two-way linked bookings on Frontdesk, Manager, and Customer (`/my-bookings`) portals while strictly hiding internal notes/staff names from customers.

**Independent Test**: After executing both Merge and Linked Booking additions, verify synchronized display across `/frontdesk/reservations`, `/frontdesk/room-rack`, `/frontdesk/room-timeline`, `/manager/bookings`, and `/my-bookings` with zero internal data leakage.

- [X] T024 [P] [US4] Integrate **Đặt thêm phòng** button, `FrontdeskAddRoomModalComponent`, **Lịch sử đặt thêm phòng**, **Đơn liên kết cùng nhóm lưu trú** (with quick-jump click handler), and `alertsRefresh.triggerRefresh()` on success in `angular/src/app/admin/frontdesk/reservations/frontdesk-reservations.component.ts` and `.html`
- [X] T025 [P] [US4] Integrate **Đặt thêm phòng** action button, `FrontdeskAddRoomModalComponent`, and `alertsRefresh.triggerRefresh()` on `Occupied`/`CheckedIn` room drawer in `angular/src/app/admin/frontdesk/room-rack/room-rack.component.ts` and `.html`
- [X] T026 [P] [US4] Integrate **Đặt thêm phòng** action button, `FrontdeskAddRoomModalComponent`, and `alertsRefresh.triggerRefresh()` on `CheckedIn` booking drawer in `angular/src/app/admin/frontdesk/room-timeline/room-timeline.component.ts` and `.html`
- [X] T027 [P] [US4] Extend `ManagerBookingDetailDto` (`ParentBookingId`, `ParentBookingCode`, `LinkedBookings`, `RoomAdditions`) in `src/BookingHotel.Application.Contracts/Manager/Bookings/ManagerBookingDtos.cs` and map in `src/BookingHotel.Application/Manager/Bookings/ManagerBookingAppService.cs`
- [X] T028 [P] [US4] Display **Lịch sử đặt thêm phòng** and **Đơn liên kết** in `angular/src/app/admin/manager/bookings/booking-detail-modal/booking-detail-modal.component.ts`
- [X] T029 [P] [US4] Create dedicated sanitized `CustomerBookingRoomAdditionDto` & `CustomerLinkedBookingSummaryDto` (strictly omitting `Notes`, `ProcessedByUserId`, `ProcessedByUserName`), extend `CustomerBookingSummaryDto`/`CustomerBookingDetailDto` in `src/BookingHotel.Application.Contracts/PublicBookings/Dtos/CustomerBookingDtos.cs`, and map in `src/BookingHotel.Application/PublicBookings/CustomerBookingAppService.cs`
- [X] T030 [US4] Update `angular/src/app/public/models/customer-booking.models.ts` and `angular/src/app/public/booking/my-bookings/my-bookings.component.html` to display linked booking badge, linked group summary, and sanitized room addition history

**Checkpoint**: All 3 portals (Frontdesk, Manager, Customer) synchronized with 0 internal data leakage.

---

## Phase 7: Polish, Verification & Deployment

**Purpose**: Full build, unit test verification, Angular typecheck, live server restart, and roadmap update.

- [X] T031 Run `BookingHotel.Domain.Tests` (all tests including `BookingRoomAdditionDomainServiceTests` must PASS)
- [X] T032 Build `BookingHotel.HttpApi.Host` (`--no-restore /nr:false -m:1`, 0 errors) and run Angular `ngc -p tsconfig.app.json --noEmit` (0 errors, verify 0 native `<select>` in RM-021 templates)
- [X] T033 Restart live `BookingHotel.HttpApi.Host` server on `https://localhost:44386`, verify Swagger exposes `add-room/preview`, `add-room`, `room-additions` endpoints, and update `docs/roadmap.md` status for `RM-021` to `xong`

---

## Dependencies & Execution Order

- **Phase 1 (Setup)** → **Phase 2 (Foundational)** → **Phase 3 (US1)** → **Phase 4 (US2)** → **Phase 5 (US3)** → **Phase 6 (US4)** → **Phase 7 (Polish)**.
- Parallel opportunities:
  - Phase 1: `T002`, `T003`, `T004` run in parallel.
  - Phase 2: `T006`, `T010`, `T011`, `T012` run in parallel after `T005`/`T007`.
  - Phase 6: `T024`, `T025`, `T026`, `T027`, `T028`, `T029` operate on distinct files and can be executed in parallel.

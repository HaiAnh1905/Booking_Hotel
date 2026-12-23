# Tasks: Quản Lý Folio, Phụ Thu Dịch Vụ & Hóa Đơn Lễ Tân (RM-024)

**Input**: Design documents from `/specs/024-frontdesk-folio-billing/`  
**Prerequisites**: [plan.md](./plan.md), [spec.md](./spec.md), [research.md](./research.md), [data-model.md](./data-model.md), [contracts/folio-billing-api.md](./contracts/folio-billing-api.md), [quickstart.md](./quickstart.md)

**Tests**: Bao gồm Domain Unit Tests (`BookingHotel.Domain.Tests`) cho `FolioDomainService` (tính tổng tiền phòng/dịch vụ/phụ thu/giảm trừ, quy tắc `Confirmed`/`CheckedIn`, bất biến kế toán không xóa dòng, xử lý `Void` & `OverpaidAmount`, và mã hóa đơn `FL-YYYYMMDD-XXXXXX`).

**Organization**: Các task được nhóm theo 5 User Stories (`US1`–`US5`) theo đúng thứ tự DDD của ABP Framework (`Domain.Shared` → `Domain` → `Application.Contracts` → `Application` → `EntityFrameworkCore` → `HttpApi` → `Angular`).

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Có thể thực hiện song song (khác file, không phụ thuộc task chưa xong)
- **[Story]**: Ánh xạ User Story (`[US1]`–`[US5]`)
- Mọi đường dẫn tính từ thư mục gốc repository `BookingHotel/`

---

## Phase 1: Setup (Shared Enums & Localization VI/EN)

**Purpose**: Khởi tạo các enum dùng chung và bộ khóa bản địa hóa song ngữ Việt – Anh cho Folio, Dịch vụ gia tăng và Hóa đơn.

- [x] T001 [P] Create `ExtraServiceCategory` (`Minibar = 1..Other = 6`), `FolioStatus` (`Open = 1`, `Settled = 2`, `Void = 3`), and `FolioLineItemType` (`RoomCharge = 1..ManualAdjustment = 8`) enums in `src/BookingHotel.Domain.Shared/Folios/FolioEnums.cs`
- [x] T002 [P] Extend `ApprovalTicketType` enum with `FolioLineItemVoid = 7` and `FolioAdjustment = 8` in `src/BookingHotel.Domain.Shared/Approvals/ApprovalEnums.cs`
- [x] T003 [P] Add complete Vietnamese localization keys `Folio:*`, `ExtraService:*`, `Menu:FrontdeskFolios`, `Menu:ManagerServices`, `Approvals:Type:FolioLineItemVoid`, `Approvals:Type:FolioAdjustment` in `src/BookingHotel.Domain.Shared/Localization/BookingHotel/vi.json`
- [x] T004 [P] Add matching English localization keys (100% parity with `vi.json`) in `src/BookingHotel.Domain.Shared/Localization/BookingHotel/en.json`
- [x] T005 [P] Sync VI/EN fallback localization entries for `Folio:*`, `ExtraService:*`, and new menu keys in `angular/src/app/shared/localization/fallback-localizations.ts`

---

## Phase 2: Foundational (Entities, Domain Service, EF Core Migration & Sync Engine)

**Purpose**: Xây dựng 3 thực thể cốt lõi (`HotelExtraService`, `Folio`, `FolioLineItem`), Domain Service, EF Core Migration và dịch vụ Auto-Sync / Lazy Backfill 1–1 với `Booking`.

**⚠️ CRITICAL**: Toàn bộ User Stories (`US1`–`US5`) đều phụ thuộc hoàn tất Phase 2.

- [x] T006 [P] Create `HotelExtraService` Aggregate Root (`FullAuditedAggregateRoot<Guid>, IMultiTenant`; constraints: `NameVi` max 160 required, `NameEn` max 160 required, `UnitVi` max 40 required, `UnitEn` max 40 required, `UnitPrice >= 0`, `Description` max 500 nullable, `IsActive` default `true`) in `src/BookingHotel.Domain/Folios/HotelExtraService.cs`
- [x] T007 [P] Create `Folio` Aggregate Root (`FullAuditedAggregateRoot<Guid>, IMultiTenant`; constraints: `BookingId` required, `FolioNumber` max 64 required, `Status` default `Open`, `RoomChargesTotal`, `ServiceChargesTotal`, `FeeChargesTotal`, `AdjustmentTotal`, `GrandTotal`, `SettledAt`) in `src/BookingHotel.Domain/Folios/Folio.cs`
- [x] T008 [P] Create `FolioLineItem` immutable entity (`CreationAuditedEntity<Guid>, IMultiTenant`, NO soft delete; constraints: `DescriptionVi` max 256 required, `DescriptionEn` max 256 required, `Quantity >= 1`, `UnitPrice`, `Amount`, `InternalNotes` max 500 nullable, `IsVoided` default `false`, `VoidReason` max 500 nullable, `VoidedAt`, `VoidedByUserId`, `ApprovalTicketId`, domain method `MarkVoided`) in `src/BookingHotel.Domain/Folios/FolioLineItem.cs`
- [x] T009 Implement `FolioDomainService` (`GenerateFolioNumber`, `ValidateCanAddServiceCharge` allowing only `Open` Folio on `Confirmed`/`CheckedIn` bookings, `RecalculateFolioTotals`, `ResolveFolioStatus`, `CalculateOverpaidAmount`) in `src/BookingHotel.Domain/Folios/FolioDomainService.cs`
- [x] T010 Register `DbSet<HotelExtraService>`, `DbSet<Folio>`, `DbSet<FolioLineItem>` and Fluent API tables (`AppHotelExtraServices`, `AppFolios`, `AppFolioLineItems`) with unique filtered index `UX_AppFolios_BookingId` and reporting index `IX_AppFolioLineItems_Hotel_ServiceDate` in `src/BookingHotel.EntityFrameworkCore/EntityFrameworkCore/BookingHotelDbContext.cs`
- [x] T011 Generate EF Core migration `Add_Frontdesk_Folios_And_Extra_Services` in `src/BookingHotel.EntityFrameworkCore/Migrations/` and apply it via `BookingHotel.DbMigrator`
- [x] T012 [P] Create Folio & Extra Service DTOs (`HotelExtraServiceDto`, `CreateUpdateHotelExtraServiceDto` with `[Range(0, 1000000000)]`, `GetFrontdeskFoliosInput`, `FrontdeskFolioListItemDto`, `FrontdeskFolioDetailDto`, `FolioLineItemDto`, `AddFolioServiceChargeDto` with `[Range(1, 99)]`, `VoidFolioLineItemDto`, `RequestFolioAdjustmentDto`, `SettleFolioPaymentDto`, `FolioActionResultDto`) in `src/BookingHotel.Application.Contracts/Folios/Dtos/FolioDtos.cs`
- [x] T013 [P] Create `IManagerExtraServiceAppService` and `IFrontdeskFolioAppService` contracts in `src/BookingHotel.Application.Contracts/Folios/IManagerExtraServiceAppService.cs` and `src/BookingHotel.Application.Contracts/Folios/IFrontdeskFolioAppService.cs`
- [x] T014 Implement `FolioSyncService` (`EnsureAndSyncFolioForBookingAsync` supporting lazy backfill for existing bookings + idempotent auto-posting of RoomCharge, StayExtension, AddedRoom, EarlyCheckInFee, LateCheckOutFee, EarlyCheckOutPenalty, and syncing `Booking.TotalAmount`/`PaymentStatus`) in `src/BookingHotel.Application/Folios/FolioSyncService.cs`
- [x] T015 [P] Write Domain Unit Tests verifying `FolioDomainService` total recalculation, `Confirmed`/`CheckedIn` add-charge guard, `Void` immutability, `OverpaidAmount` calculation, and `FolioStatus` transitions in `test/BookingHotel.Domain.Tests/Folios/FolioDomainServiceTests.cs`

**Checkpoint**: Lược đồ CSDL, thực thể Folio/Dịch vụ, Domain Service, Auto-Sync và Domain Unit Tests sẵn sàng.

---

## Phase 3: User Story 1 — Quản lý Danh mục Dịch vụ Gia tăng tại Chi nhánh (`/manager/services`) (Priority: P1) 🎯 MVP

**Goal**: Cho phép Hotel Manager tạo, sửa, bật/tắt danh mục dịch vụ gia tăng của chi nhánh (Minibar, Giặt là, Đưa đón…), chặn Lễ tân chỉnh sửa bảng giá (`403 Forbidden`).

**Independent Test**: Đăng nhập `HotelManager` → mở `/manager/services` → tạo 2 dịch vụ → sửa giá & tắt mở bán → xác nhận dữ liệu lưu đúng chi nhánh và Receptionist không có quyền gọi API tạo/sửa.

### Implementation for User Story 1

- [x] T016 [US1] Implement `ManagerExtraServiceAppService` (`[Authorize(BookingHotelPermissions.Hotels.Default)]`, `CheckHotelManagerAccessAsync`, `GetListAsync`, `CreateAsync`, `UpdateAsync`, `ToggleActiveAsync`) in `src/BookingHotel.Application/Folios/ManagerExtraServiceAppService.cs`
- [x] T017 [US1] Create `ManagerExtraServiceController` exposing `/api/app/manager/extra-services` (`GET`, `POST`, `PUT /{id}`, `POST /{id}/toggle-active`) in `src/BookingHotel.HttpApi/Controllers/Folios/ManagerExtraServiceController.cs`
- [x] T018 [P] [US1] Create typed Angular `FolioService` covering both `/api/app/manager/extra-services` and `/api/app/frontdesk/folios` endpoints in `angular/src/app/admin/services/folio/folio.service.ts`
- [x] T019 [US1] Build `ManagerExtraServicesComponent` (TS/HTML/SCSS, Standalone, `OnPush`, Signals, Concept Quản lý `#00FFFF`/`#000000`, `BhSearchableSelectComponent` for category filter & form, `BhModalComponent` create/edit with non-bold red `*` required markers, `BhEmptyStateComponent`, toggle active switch) in `angular/src/app/admin/manager/services/manager-extra-services.component.ts`, `.html`, and `.scss`
- [x] T020 [US1] Register `/manager/services` route in `angular/src/app/admin/manager/manager.routes.ts` and add sidebar item `Menu:ManagerServices` in `angular/src/app/admin/manager/hotel-manager-layout/hotel-manager-layout.component.ts`

---

## Phase 4: User Story 2 & 4 — Trang Quản lý Folio (`/frontdesk/folios`), Ghi Phụ thu Dịch vụ, Quyết toán & In Hóa đơn (Priority: P1)

**Goal**: Thay thế redirect `/frontdesk/folios` bằng trang Quản lý Folio & Hóa đơn hoàn chỉnh cho Lễ tân: xem danh sách/chi tiết Folio, thêm phụ thu dịch vụ (Backend tự tính giá), thu tiền quyết toán tái sử dụng `PaymentTransaction` (`RM-016`), và In/Xuất Hóa đơn chuẩn thương hiệu `Booking Hotel`.

**Independent Test**: Mở `/frontdesk/folios` → mở Folio đơn `CheckedIn` → thêm `2` Minibar + `1` Giặt là → kiểm tra tổng tiền & công nợ khớp 100% với Booking → bấm **Thu tiền** thu đủ `BalanceDue` → bấm **In hóa đơn** kiểm tra bản in sạch, ẩn ghi chú nội bộ & đúng chuẩn ngày VI/EN.

### Implementation for User Stories 2 & 4

- [x] T021 [US2] Implement `FrontdeskFolioAppService` (`[Authorize(BookingHotelPermissions.Folios.View)]`, `CheckFrontdeskHotelAccessAsync`, `GetListAsync` with auto-ensure for active bookings, `GetAsync`, `GetByBookingAsync`, `GetActiveServicesAsync`, `AddServiceChargeAsync` under `BookingLock` with `Folios.AddCharge`, `SettlePaymentAsync` under `BookingLock` with `Folios.Settle` delegating to `BookingPaymentDomainService`) in `src/BookingHotel.Application/Folios/FrontdeskFolioAppService.cs`
- [x] T022 [US2] Create `FrontdeskFolioController` exposing `/api/app/frontdesk/folios` endpoints in `src/BookingHotel.HttpApi/Controllers/Folios/FrontdeskFolioController.cs`
- [x] T023 [US4] Build `FolioInvoicePrintModalComponent` (TS/HTML/SCSS, print-ready `@media print` HTML invoice with spaced `Booking Hotel` brand header `#990000`/`#000000`, hotel info, FolioNumber/BookingCode, non-voided line items only, zero internal notes, `BhDatePipe` VI/EN date format, `window.print()` button) in `angular/src/app/admin/frontdesk/folios/folio-invoice-print-modal/folio-invoice-print-modal.component.ts`, `.html`, and `.scss`
- [x] T024 [US2] Build `FrontdeskFoliosComponent` (TS/HTML/SCSS, Concept Lễ tân `#99FF99`/`#808080`, filter bar with `BhSearchableSelectComponent` & search, Folio table + Detail Drawer showing Charges table & Payments table, Add Extra Service modal, Void/Adjustment request modal, Settle Payment modal, and Print Invoice trigger) in `angular/src/app/admin/frontdesk/folios/frontdesk-folios.component.ts`, `.html`, and `.scss`
- [x] T025 [US2] Replace `{ path: 'folios', redirectTo: 'dashboard' }` with `FrontdeskFoliosComponent` in `angular/src/app/admin/frontdesk/frontdesk.routes.ts` and add sidebar item `Menu:FrontdeskFolios` in `angular/src/app/admin/frontdesk/receptionist-layout/receptionist-layout.component.ts`

---

## Phase 5: User Story 3 — Hủy dòng Phụ thu & Giảm trừ có Phê duyệt Ngoại lệ gắn `FolioId` (Priority: P2)

**Goal**: Cho phép Lễ tân gửi phiếu yêu cầu hủy dòng (`FolioLineItemVoid = 7`) hoặc giảm trừ (`FolioAdjustment = 8`) gắn `OperationalApprovalTicket.FolioId`; khi Hotel Manager duyệt tại `/manager/approvals` hệ thống tự động áp dụng lên Folio và cập nhật lại công nợ.

**Independent Test**: Lễ tân gửi yêu cầu hủy dòng dịch vụ `80.000 ₫` → phiếu xuất hiện tại `/manager/approvals` → Hotel Manager duyệt → dòng chuyển `IsVoided = true` và `BalanceDue` giảm `80.000 ₫`.

### Implementation for User Story 3

- [x] T026 [US3] Implement `VoidLineItemAsync` and `RequestAdjustmentAsync` in `FrontdeskFolioAppService` (direct execution if `Bookings.ApproveException` granted; otherwise create `OperationalApprovalTicket` with `FolioId` and structured payload) in `src/BookingHotel.Application/Folios/FrontdeskFolioAppService.cs`
- [x] T027 [US3] Hook `OperationalApprovalAppService.ApproveAsync` to automatically execute `FolioSyncService.ApplyApprovedFolioTicketAsync` when approving `FolioLineItemVoid` (`7`) or `FolioAdjustment` (`8`) tickets in `src/BookingHotel.Application/Approvals/OperationalApprovalAppService.cs`

---

## Phase 6: User Story 5 — Minh bạch `/my-bookings` & Báo cáo Doanh thu Dịch vụ Thật 100% (Priority: P2)

**Goal**: Hiển thị bảng kê phụ thu dịch vụ công khai (ẩn ghi chú nội bộ & dòng đã `Void`) trên `/my-bookings` và thay thế công thức ước tính `12%` trong `ManagerReportAppService` bằng tổng doanh thu dịch vụ thật từ `AppFolioLineItems`.

**Independent Test**: Ghi `130.000 ₫` phụ thu dịch vụ → Customer mở `/my-bookings` thấy đúng `130.000 ₫` và công nợ mới; Manager mở `/manager/reports` thấy doanh thu dịch vụ đúng `130.000 ₫` (và `0 ₫` nếu chưa có dịch vụ).

### Implementation for User Story 5

- [x] T028 [P] [US5] Extend `CustomerBookingDetailDto` with `List<CustomerBookingServiceChargeDto> ServiceCharges` (public fields only — zero internal notes) and populate non-voided `ServiceCharge` items in `src/BookingHotel.Application.Contracts/PublicBookings/Dtos/CustomerBookingDtos.cs` and `src/BookingHotel.Application/PublicBookings/CustomerBookingAppService.cs`
- [x] T029 [P] [US5] Replace estimated `roomRevenue * 0.12m` in `ManagerReportAppService` with actual sum of non-voided `FolioLineItem` (`ItemType == ServiceCharge`) in `src/BookingHotel.Application/Manager/Reports/ManagerReportAppService.cs`
- [x] T030 [US5] Update `angular/src/app/public/models/customer-booking.models.ts` and `angular/src/app/public/booking/my-bookings/my-bookings.component.html` to display public Extra Service Charges table inside the booking detail modal using `BhDatePipe`

---

## Phase 7: Polish & Verification

**Purpose**: Kiểm chứng build Backend, Domain Unit Tests, Angular Strict Type-Check, khởi động lại BE và cập nhật roadmap.

- [x] T031 Run `dotnet test test/BookingHotel.Domain.Tests/BookingHotel.Domain.Tests.csproj` verifying 100% PASS (existing + new `FolioDomainServiceTests`)
- [x] T032 Rebuild `BookingHotel.HttpApi.Host` verifying 0 Errors and 0 Warnings in RM-024 code, and restart Backend server
- [x] T033 Run `npx ngc -p tsconfig.app.json --noEmit` inside `angular/` verifying 0 Errors and 0 native `<select>` elements in new RM-024 templates
- [x] T034 Update `RM-024` status to `xong` with verification summary in `../docs/roadmap.md`

---

## Dependencies & Execution Order

- **Phase 1 (T001–T005)** chạy song song 100%.
- **Phase 2 (T006–T015)** chặn các Phase 3–6 (`T006`/`T007`/`T008` và `T012`/`T013`/`T015` chạy song song).
- **Phase 3 (US1)**, **Phase 4 (US2 & US4)**, **Phase 5 (US3)**, **Phase 6 (US5)** triển khai nối tiếp/song song sau Phase 2.
- **Phase 7 (T031–T034)** chạy sau cùng để nghiệm thu.

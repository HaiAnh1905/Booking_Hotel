# Tasks: RM-020 — Quản lý Trả phòng Tiêu chuẩn, Early Check-out, Late Check-out & Cảnh báo Sắp hết giờ Trả phòng

**Input**: Design documents from `/specs/020-early-late-checkout-management/`  
**Prerequisites**: `plan.md`, `spec.md`, `research.md`, `data-model.md`, `contracts/early-late-checkout-api.yaml`, `quickstart.md`

**Tests**: Unit tests tầng Domain được bao gồm theo Hiến pháp Mục V và `SC-007` (`test/BookingHotel.Domain.Tests/Bookings/CheckOutPolicyDomainServiceTests.cs`).

**Organization**: Các tác vụ được tổ chức theo từng User Story (`US1`–`US6`) để có thể triển khai và kiểm thử độc lập theo trình tự ưu tiên (P1 → P2).

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Có thể chạy song song (khác tệp, không phụ thuộc tác vụ chưa hoàn tất)
- **[Story]**: Nhãn User Story (`[US1]`..`[US6]`) — chỉ gắn trong các phase User Story
- Mọi tác vụ đều chỉ rõ đường dẫn tệp chính xác tính từ `BookingHotel/`

---

## Phase 1: Setup (Shared Enums & Localization Foundation)

**Purpose**: Khai báo các enum dùng chung và đồng bộ khóa song ngữ Việt – Anh làm nền tảng cho cả Backend và Angular

- [X] T001 [P] Add `FrontdeskCheckOutMode` (`Standard=0`, `EarlyCheckOut=1`, `LateCheckOut=2`), `LateCheckOutFeeType` (`Free=0`, `PercentageOfLastNight=1`, `FixedPerRoom=2`), `EarlyCheckOutPenaltyType` (`Free=0`, `PercentageOfUnusedNights=1`, `OneUnusedNight=2`), `BookingRefundStatus` (`None=0`, `PendingRefund=1`, `Refunded=2`), `FrontdeskStayAlertType` (`OverdueCheckOut=1`, `UpcomingCheckOut=2`, `NoShowRisk=3`), `FrontdeskStayAlertSeverity` (`Info=0`, `Warning=1`, `High=2`, `Critical=3`), and extend `StayOperationAuditActionType` (`EarlyCheckOut=9`, `EarlyCheckOutPenaltyWaived=10`, `EarlyCheckOutRefundConfirmed=11`, `LateCheckOutApproved=12`, `LateCheckOutCancelled=13`, `LateCheckOutCompleted=14`, `LateCheckOutFeeWaived=15`) in `src/BookingHotel.Domain.Shared/Bookings/BookingEnums.cs`
- [X] T002 [P] Add `ApprovalTicketType.EarlyCheckOut = 6` (alongside existing `LateCheckOut = 4`) in `src/BookingHotel.Domain.Shared/Approvals/ApprovalEnums.cs`
- [X] T003 [P] Add all RM-020 Vietnamese localization keys (check-out modes, early/late check-out policies, tiers, penalties, refund status, conflict warnings, stay alert bell labels, audit actions, validation errors) in `src/BookingHotel.Domain.Shared/Localization/BookingHotel/vi.json`
- [X] T004 [P] Add matching RM-020 English localization keys in `src/BookingHotel.Domain.Shared/Localization/BookingHotel/en.json`
- [X] T005 [P] Sync all RM-020 Vietnamese and English fallback localization keys in `angular/src/app/core/i18n/fallback-localizations.ts`

---

## Phase 2: Foundational (Entities, Pure Domain Service, EF Core Migration & Shared Contracts)

**Purpose**: Hạ tầng lõi chặn trước toàn bộ User Stories — mở rộng `Hotel` và `Booking`, viết `CheckOutPolicyDomainService`, tạo Migration + SQL backfill và chạy `DbMigrator`

**⚠️ CRITICAL**: Không triển khai các User Story trước khi hoàn tất Phase 2 và áp dụng Migration thành công

- [X] T006 Extend `Hotel` entity with `CheckOutGraceMinutes` (`int`, default `15`, range `0..60`), `CheckOutAlertLeadMinutes` (`int`, default `60`, range `15..180`), `AllowLateCheckOut` (`bool`, default `true`), `LatestAllowedCheckOutTime` (`TimeSpan`, default `21:00:00`), `LateCheckOutTiersJson` (`string?`, max length `4000`), `EarlyCheckOutPenaltyType` (default `Free`), `EarlyCheckOutPenaltyValue` (`decimal(18,2)`, default `0`), and initialize default policy via `CheckOutPolicyDomainService.BuildDefaultPolicy(StandardCheckOutTime)` in `src/BookingHotel.Domain/Hotels/Hotel.cs`
- [X] T007 [P] Extend `Booking` entity with Early Check-out & Manual Refund fields (`IsEarlyCheckOut`, `OriginalCheckOutDate`, `EarlyCheckOutReleasedNights`, `EarlyCheckOutPenaltyAmount`, `EarlyCheckOutOriginalPenaltyAmount`, `EarlyCheckOutPenaltyWaived`, `EarlyCheckOutPenaltyWaivedReason` max 500, `EarlyCheckOutPenaltyWaivedByUserId`, `EarlyCheckOutPenaltyWaivedByUserName` max 256, `EarlyCheckOutApprovalTicketId`, `EarlyCheckOutRefundDueAmount`, `EarlyCheckOutRefundStatus` default `None`, `EarlyCheckOutRefundedAt`, `EarlyCheckOutRefundedByUserId`, `EarlyCheckOutRefundedByUserName` max 256, `EarlyCheckOutRefundMethod` max 128, `EarlyCheckOutRefundNotes` max 500) and Late Check-out fields (`IsLateCheckOut`, `ApprovedLateCheckOutTime`, `LateCheckOutMinutes`, `LateCheckOutFee`, `LateCheckOutOriginalFee`, `LateCheckOutWaived`, `LateCheckOutWaivedReason` max 500, `LateCheckOutWaivedByUserId`, `LateCheckOutWaivedByUserName` max 256, `LateCheckOutApprovalTicketId`) in `src/BookingHotel.Domain/Bookings/Booking.cs`
- [X] T008 Implement pure `CheckOutPolicyDomainService` (default policy builder, strict multi-tier policy validation covering `[StandardCheckOutTime, LatestAllowedCheckOutTime)` with no gaps/overlaps, checkout mode classification with grace minutes, `PricingSnapshotJson` daily-rate extraction with fallback, Early Check-out Flexible vs Non-Refundable penalty & refund calculation preserving `EarlyCheckInFee`, Late Check-out tiered fee + delta fee + multi-day overdue calculation per Q3 rounded to 1,000 VND, and next-booking + `TurnoverBufferMinutes` + `RoomClosure` conflict checker) in `src/BookingHotel.Domain/Bookings/CheckOutPolicyDomainService.cs`
- [X] T009 [P] Write comprehensive unit tests covering all business rules and edge cases (`EC-01`–`EC-08`, Q1–Q5) in `test/BookingHotel.Domain.Tests/Bookings/CheckOutPolicyDomainServiceTests.cs`
- [X] T010 Configure EF Core Fluent API column constraints (`HasPrecision(18, 2)`, max lengths `4000/500/256/128`, defaults) for new `Hotel` and `Booking` properties in `src/BookingHotel.EntityFrameworkCore/EntityFrameworkCore/BookingHotelDbContextModelCreatingExtensions.cs`
- [X] T011 Generate EF Core Migration `Add_Early_Late_CheckOut_Policy_And_Booking_Fields` with SQL backfill populating default 3-tier `LateCheckOutTiersJson` (`Standard–15:00: 30%`, `15:00–18:00: 50%`, `18:00–21:00: 100%`, with safe fallback when `StandardCheckOutTime >= 15:00`) for existing `AppHotels` in `src/BookingHotel.EntityFrameworkCore/Migrations/` and run `BookingHotel.DbMigrator`
- [X] T012 [P] Create Backend DTOs (`FrontdeskCheckOutPreviewDto`, `FrontdeskCheckOutInputDto`, `FrontdeskLateCheckOutPreviewInputDto`, `FrontdeskLateCheckOutPreviewDto`, `LateCheckOutRoomConflictDto`, `FrontdeskApproveLateCheckOutInputDto`, `ConfirmEarlyCheckOutRefundInputDto`, `CheckOutApprovalTicketSummaryDto`, `FrontdeskStayAlertsDto`, `FrontdeskStayAlertItemDto`) with validation attributes matching `contracts/early-late-checkout-api.yaml` in `src/BookingHotel.Application.Contracts/Frontdesk/Dtos/FrontdeskCheckOutDtos.cs`
- [X] T013 [P] Create Manager policy DTOs (`LateCheckOutFeeTierDto`, `HotelCheckOutPolicyDto`, `UpdateHotelCheckOutPolicyDto`) with `[Range]`/`[Required]` attributes in `src/BookingHotel.Application.Contracts/Manager/Hotels/HotelCheckOutPolicyDtos.cs`
- [X] T014 [P] Extend `FrontdeskReservationDetailDto`, `FrontdeskReservationListItemDto`, `ManagerBookingDetailDto`, and `CustomerBookingDetailDto` with Early Check-out, Late Check-out, and Refund Status metadata (excluding internal staff reason/user fields from `CustomerBookingDetailDto`) in `src/BookingHotel.Application.Contracts/Frontdesk/Dtos/`, `src/BookingHotel.Application.Contracts/Manager/Bookings/Dtos/`, and `src/BookingHotel.Application.Contracts/Bookings/Dtos/`

**Checkpoint**: Domain, Migration, `DbMigrator`, Domain Unit Tests (`dotnet test` PASS), và toàn bộ Contracts đã sẵn sàng — có thể triển khai từng User Story độc lập.

---

## Phase 3: User Story 1 — Xem trước & Thực hiện Trả phòng Sớm (Early Check-out) & Xác nhận Hoàn tiền thủ công (Priority: P1) 🎯 MVP

**Goal**: Cho phép Lễ tân xem trước và hoàn tất Trả phòng sớm nguyên tử (tính lại tiền phòng/phạt theo gói giá, rút ngắn `RoomAssignment` giải phóng tồn kho tức thời, ghi nhận `RefundDueAmount` + `PendingRefund`, và xác nhận đã hoàn tiền thủ công kèm Audit Log).

**Independent Test**: Thực hiện Early Check-out cho 1 đơn 3 đêm gói Linh hoạt đã thanh toán đủ (`Paid`) và 1 đơn gói Không hoàn hủy → xác nhận đơn Linh hoạt cập nhật `TotalAmount`, ghi `PendingRefund` + giải phóng tồn kho ngay lập tức, sau đó xác nhận hoàn tiền thủ công chuyển `Refunded` + ghi Audit Log; đơn Không hoàn hủy giữ nguyên `TotalAmount` nhưng vẫn giải phóng tồn kho các đêm còn lại.

### Implementation for User Story 1

- [X] T015 [US1] Extend `IFrontdeskReservationAppService` with `PreviewCheckOutAsync(Guid id)` and `ConfirmEarlyCheckOutRefundAsync(Guid id, ConfirmEarlyCheckOutRefundInputDto input)` and updated `CheckOutAsync(Guid id, FrontdeskCheckOutInputDto input)` in `src/BookingHotel.Application.Contracts/Frontdesk/IFrontdeskReservationAppService.cs`
- [X] T016 [US1] Implement `PreviewCheckOutAsync` (Early Check-out mode detection, stayed/unused nights pricing, Flexible vs Non-Refundable penalty, preserved `EarlyCheckInFee`, projected `RefundDueAmount`, hybrid waiver & latest `EarlyCheckOut` approval ticket summary) and upgrade `CheckOutAsync` for atomic Early Check-out under `StayInventoryLockProvider` (anti-mismatch check, shorten `RoomAssignment.ToDate`/`PlannedCheckOutDateTime`, mark rooms `Dirty`, update `PaymentStatus`/`EarlyCheckOutRefundStatus`, write `StayOperationAuditLog`) in `src/BookingHotel.Application/Frontdesk/FrontdeskReservationAppService.cs`
- [X] T017 [US1] Implement `ConfirmEarlyCheckOutRefundAsync` (validate `Completed` + `PendingRefund` + `EarlyCheckOutRefundDueAmount > 0`, persist refund method/notes/confirmer/timestamp, transition `EarlyCheckOutRefundStatus = Refunded`, write `StayOperationAuditLog (EarlyCheckOutRefundConfirmed)`) in `src/BookingHotel.Application/Frontdesk/FrontdeskReservationAppService.cs`
- [X] T018 [US1] Expose `POST /api/app/frontdesk/reservations/{id}/check-out/preview` and `POST /api/app/frontdesk/reservations/{id}/confirm-refund` (and update `POST /api/app/frontdesk/reservations/{id}/check-out`) in `src/BookingHotel.HttpApi/Controllers/Frontdesk/FrontdeskReservationController.cs`
- [X] T019 [P] [US1] Add typed Angular models and methods (`previewCheckOut`, `checkOut`, `confirmEarlyCheckOutRefund`) in `angular/src/app/admin/services/frontdesk/frontdesk.service.ts`
- [X] T020 [US1] Upgrade `FrontdeskCheckoutModalComponent` to call `previewCheckOut` on open, render Early Check-out summary (stayed/released nights, rate plan policy badge, penalty, preserved early check-in fee, projected total & refund due), enforce guest confirmation & anti-mismatch reload, and respect Frontdesk concept (`#99FF99/#808080`) + red non-bold `*` labels in `angular/src/app/admin/frontdesk/components/frontdesk-checkout-modal/`
- [X] T021 [US1] Add **Xác nhận đã hoàn tiền** action modal/trigger for `PendingRefund` bookings in `angular/src/app/admin/frontdesk/reservations/frontdesk-reservations.component.ts` and `.html`

**Checkpoint**: User Story 1 (MVP) hoạt động độc lập và kiểm thử hoàn chỉnh từ Preview → Confirm Early Check-out → Inventory Release → Confirm Manual Refund.

---

## Phase 4: User Story 2 — Đăng ký Trả phòng Muộn (Late Check-out) & Điều phối Xung đột Booking Kế tiếp (Priority: P1)

**Goal**: Cho phép Lễ tân xem trước, kiểm tra xung đột với Booking kế tiếp (+ `TurnoverBufferMinutes`) và `RoomClosure` trên tất cả phòng của đơn, chuyển phòng đơn kế tiếp ngay trong hộp thoại (Q2), duyệt Late Check-out nguyên tử (cộng phụ thu vào công nợ không tạo `PaymentTransaction`, kéo dài Timeline), và hủy đăng ký trước giờ chuẩn + ân hạn.

**Independent Test**: Bố trí phòng `201` có đơn A trả hôm nay (`12:00`) và đơn B nhận hôm nay (`14:00`), phòng `202` trống → mở đăng ký Late Check-out `15:00` cho đơn A thấy cảnh báo xung đột đơn B + gợi ý `202` → bấm chuyển phòng đơn B sang `202` ngay trong modal → Preview tự tải lại hết xung đột → duyệt Late Check-out thành công, công nợ tăng đúng bậc phí, thanh đơn A trên Timeline kéo dài đến `15:00`.

### Implementation for User Story 2

- [X] T022 [US2] Extend `IFrontdeskReservationAppService` with `PreviewLateCheckOutAsync(Guid id, FrontdeskLateCheckOutPreviewInputDto input)`, `ApproveLateCheckOutAsync(Guid id, FrontdeskApproveLateCheckOutInputDto input)`, and `CancelLateCheckOutAsync(Guid id)` in `src/BookingHotel.Application.Contracts/Frontdesk/IFrontdeskReservationAppService.cs`
- [X] T023 [US2] Implement `PreviewLateCheckOutAsync` (check `AllowLateCheckOut` & `LatestAllowedCheckOutTime`, evaluate all active `RoomAssignment` records against same-day next bookings + `TurnoverBufferMinutes` and `RoomClosure`, query same-`RoomTypeId` available replacement rooms for each conflicting `Confirmed` next booking, calculate tiered & delta fee + hybrid waiver ticket summary) in `src/BookingHotel.Application/Frontdesk/FrontdeskReservationAppService.cs`
- [X] T024 [US2] Implement `ApproveLateCheckOutAsync` (atomic under `StayInventoryLockProvider`, re-verify zero conflicts & anti-mismatch delta fee, update `Booking.IsLateCheckOut`/`ApprovedLateCheckOutTime`/`LateCheckOutFee`/`TotalAmount`/`PaymentStatus` with zero `PaymentTransaction`, extend `RoomAssignment.PlannedCheckOutDateTime`, write `StayOperationAuditLog`) and `CancelLateCheckOutAsync` (allowed only before `StandardCheckOutTime + GraceMinutes`, revert fee & Timeline, write `StayOperationAuditLog`) in `src/BookingHotel.Application/Frontdesk/FrontdeskReservationAppService.cs`
- [X] T025 [US2] Expose `POST /api/app/frontdesk/reservations/{id}/late-check-out/preview`, `POST /api/app/frontdesk/reservations/{id}/late-check-out/approve`, and `POST /api/app/frontdesk/reservations/{id}/late-check-out/cancel` in `src/BookingHotel.HttpApi/Controllers/Frontdesk/FrontdeskReservationController.cs`
- [X] T026 [P] [US2] Add typed Angular methods (`previewLateCheckOut`, `approveLateCheckOut`, `cancelLateCheckOut`) in `angular/src/app/admin/services/frontdesk/frontdesk.service.ts`
- [X] T027 [US2] Create `FrontdeskLateCheckoutModalComponent` (time selector, live Preview, conflict list with inline `<bh-searchable-select>` replacement room picker + 1-click **Chuyển phòng cho đơn kế tiếp** calling existing `reassignRoom` + auto-refresh Preview, fee/delta summary, guest confirmation checkbox, hybrid waiver/ticket request, and Cancel Late Check-out button) in `angular/src/app/admin/frontdesk/components/frontdesk-late-checkout-modal/`
- [X] T028 [US2] Wire **Đăng ký / Quản lý Trả phòng muộn** trigger button on `CheckedIn` bookings in `angular/src/app/admin/frontdesk/reservations/`, `angular/src/app/admin/frontdesk/check-in-out/`, and `angular/src/app/admin/frontdesk/room-timeline/`

**Checkpoint**: User Stories 1 & 2 đều hoạt động độc lập và đồng bộ đầy đủ với Lịch phân bổ phòng Timeline (`RM-018`).

---

## Phase 5: User Story 3 — Tự động Nhận diện Quá giờ khi Trả phòng Thực tế (Unplanned Overdue Check-out) (Priority: P1)

**Goal**: Tự động phát hiện quá giờ trả phòng (vượt `StandardCheckOutTime + GraceMinutes` hoặc vượt `ApprovedLateCheckOutTime + GraceMinutes`, hoặc quá sang ngày hôm sau theo Q3) ngay trong Unified Check-out Preview & Confirm, chỉ tính phần chênh lệch tăng thêm (không tính trùng), và giữ nguyên kiểm soát công nợ `RM-017`.

**Independent Test**: Mở Check-out lúc `12:10` (trong ân hạn `15p`) → phụ thu `0 ₫`; mở lúc `16:30` cho đơn đã duyệt Late `15:00` (`30%`) → chỉ cộng chênh lệch `20%`; mở cho đơn quá hạn 2 ngày → tính đủ `2 × 100%` đêm cuối × số phòng và hoàn tất trả phòng không bị kẹt.

### Implementation for User Story 3

- [X] T029 [US3] Complete `LateCheckOut` overdue branch inside `PreviewCheckOutAsync` and `CheckOutAsync` (grace period boundary `EC-01`, delta surcharge calculation over `ExistingLateCheckOutFee`, multi-day overdue formula per Q3 & `EC-03`, policy-disabled fallback `EC-06`, guest confirmation & anti-mismatch check, RM-017 `AllowCheckoutWithOutstandingBalance` enforcement, write `StayOperationAuditLog (LateCheckOutCompleted / LateCheckOutFeeWaived)`) in `src/BookingHotel.Application/Frontdesk/FrontdeskReservationAppService.cs`
- [X] T030 [US3] Enhance `FrontdeskCheckoutModalComponent` to display Overdue Check-out banner (overdue minutes/days, existing approved late fee vs delta surcharge, hybrid waiver/ticket request, and RM-017 outstanding balance override section) in `angular/src/app/admin/frontdesk/components/frontdesk-checkout-modal/`

**Checkpoint**: Toàn bộ 3 chế độ Trả phòng (Standard / Early / Overdue Late) vận hành trơn tru trong cùng 1 luồng Check-out thống nhất.

---

## Phase 6: User Story 4 — Chuông Thông báo Chủ động Quầy Lễ tân (Priority: P1)

**Goal**: Bổ sung biểu tượng chuông thông báo kèm badge đếm trên thanh công cụ Cổng Lễ tân (`ReceptionistLayoutComponent`), tự động đồng bộ mỗi 60 giây (và làm mới ngay sau mọi thao tác Check-out / Late Check-out / Extend Stay / No-Show), không có nút ẩn thủ công (Q4), liệt kê 3 nhóm cảnh báo theo thứ tự ưu tiên (`Critical` → `High` → `Warning` → `Info`) với ngưỡng No-Show `StandardCheckInTime + 4h` & quá ngày nhận (Q5) kèm nút điều hướng nhanh.

**Independent Test**: Đăng nhập Lễ tân tại khách sạn có 1 đơn quá giờ kèm đơn kế tiếp cùng ngày, 1 đơn sắp hết giờ trong 60 phút, 1 đơn `Confirmed` quá `StandardCheckInTime + 4h` → badge hiện `3`, thứ tự ưu tiên đúng (đỏ lên đầu), bấm hành động nhanh điều hướng đúng đơn và sau khi xử lý xong cảnh báo tự biến mất.

### Implementation for User Story 4

- [X] T031 [US4] Extend `IFrontdeskReservationAppService` with `GetStayAlertsAsync()` in `src/BookingHotel.Application.Contracts/Frontdesk/IFrontdeskReservationAppService.cs`
- [X] T032 [US4] Implement `GetStayAlertsAsync` (strictly scoped to current Receptionist's assigned `HotelId`, using `HotelTimeZoneHelper`, classifying `OverdueCheckOut` with `HasSameDayNextBooking` check → `Critical`/`High`, `UpcomingCheckOut` within `Hotel.CheckOutAlertLeadMinutes` → `Warning`, and `NoShowRisk` per Q5 `HotelToday > CheckInDate || HotelNowTime >= StandardCheckInTime + 4h` → `Info`, sorted by severity desc then urgency) in `src/BookingHotel.Application/Frontdesk/FrontdeskReservationAppService.cs`
- [X] T033 [US4] Expose `GET /api/app/frontdesk/reservations/stay-alerts` in `src/BookingHotel.HttpApi/Controllers/Frontdesk/FrontdeskReservationController.cs`
- [X] T034 [P] [US4] Add `getStayAlerts()` method in `angular/src/app/admin/services/frontdesk/frontdesk.service.ts` and create shared refresh bus `FrontdeskAlertsRefreshService` in `angular/src/app/admin/frontdesk/services/frontdesk-alerts-refresh.service.ts`
- [X] T035 [US4] Create `FrontdeskStayAlertsBellComponent` (badge count, 60-second RxJS polling + manual refresh + instant refresh subscription, zero dismiss/snooze button per Q4, color-coded priority list, empty state, and quick-action navigation links to Check-out, Late Check-out, Extend Stay `RM-017`, and Reservation Detail) in `angular/src/app/admin/frontdesk/components/frontdesk-stay-alerts-bell/`
- [X] T036 [US4] Integrate `FrontdeskStayAlertsBellComponent` into Receptionist Topbar in `angular/src/app/admin/frontdesk/receptionist-layout/receptionist-layout.component.ts` and `.html`, handle alert query-param deep-links in `angular/src/app/admin/frontdesk/reservations/` & `check-in-out/`, and emit refresh signal after Check-out, Late Check-out, Extend Stay, and No-Show actions

**Checkpoint**: Chuông thông báo chủ động hoạt động live trên toàn bộ các trang của Cổng Lễ tân.

---

## Phase 7: User Story 5 — Cấu hình Chính sách Trả phòng Sớm / Muộn bởi Quản lý & Miễn Phụ thu Ngoại lệ (Priority: P2)

**Goal**: Cho phép Hotel Manager / Tenant Admin cấu hình chính sách Early & Late Check-out (ân hạn, ngưỡng cảnh báo, bật/tắt Late Check-out, giờ tối đa, bậc phí nhiều tầng, quy tắc phạt Early Check-out) trên `/manager/hotel-profile` (chặn `403` với Receptionist), đồng thời hoàn thiện luồng Hybrid Waiver qua `OperationalApprovalTicket (EarlyCheckOut = 6, LateCheckOut = 4)`.

**Independent Test**: Manager cấu hình chính sách mới trên `/manager/hotel-profile` → Receptionist Preview áp dụng ngay biểu phí mới; Receptionist thử gọi API sửa chính sách → `403 Forbidden`; Receptionist gửi phiếu xin miễn phí Early/Late Check-out → Manager duyệt trên `/manager/approvals` → Receptionist hoàn tất miễn phí `0 ₫` kèm lưu vết phiếu.

### Implementation for User Story 5

- [X] T037 [US5] Extend `IManagerHotelProfileAppService` with `GetCheckOutPolicyAsync(Guid hotelId)` and `UpdateCheckOutPolicyAsync(Guid hotelId, UpdateHotelCheckOutPolicyDto input)` in `src/BookingHotel.Application.Contracts/Manager/Hotels/IManagerHotelProfileAppService.cs`
- [X] T038 [US5] Implement `GetCheckOutPolicyAsync` and `UpdateCheckOutPolicyAsync` (enforce Manager/TenantAdmin authorization + `UserHotelAssignment` scoping, validate via `CheckOutPolicyDomainService.ValidatePolicy`, persist to `Hotel`) in `src/BookingHotel.Application/Manager/Hotels/ManagerHotelProfileAppService.cs`
- [X] T039 [US5] Expose `GET` and `PUT /api/app/manager/hotel-profile/checkout-policy` (`[FromQuery] Guid hotelId`) in `src/BookingHotel.HttpApi/Controllers/Manager/ManagerHotelProfileController.cs`
- [X] T040 [US5] Update `OperationalApprovalAppService` to support creating and approving `ApprovalTicketType.EarlyCheckOut (6)` and `ApprovalTicketType.LateCheckOut (4)` linked to `BookingId` & `Amount` in `src/BookingHotel.Application/Approvals/OperationalApprovalAppService.cs`
- [X] T041 [P] [US5] Add `getCheckOutPolicy` and `updateCheckOutPolicy` methods in `angular/src/app/admin/services/manager/manager-hotel-profile.service.ts`
- [X] T042 [US5] Add **Chính sách Trả phòng Sớm & Muộn** configuration card (grace minutes, alert lead minutes, Early Check-out penalty selector using `<bh-searchable-select>`, Late Check-out toggle, max time, dynamic multi-tier editor with validation, Manager concept `#FFFFFF/#00FFFF/#000000` & red non-bold `*`) in `angular/src/app/admin/manager/hotel-profile/`
- [X] T043 [US5] Add `EarlyCheckOut` and `LateCheckOut` ticket type badges/filters on Manager Approvals page (`angular/src/app/admin/manager/approvals/`) and support submitting approval tickets directly from `FrontdeskCheckoutModalComponent` & `FrontdeskLateCheckoutModalComponent`

**Checkpoint**: Chính sách cấp khách sạn và cơ chế miễn ngoại lệ Hybrid Waiver hoàn thiện 100% giữa Lễ tân và Quản lý.

---

## Phase 8: User Story 6 — Minh bạch Hiển thị Xuyên suốt 3 Cổng & Lịch Phân bổ Phòng (Priority: P2)

**Goal**: Đồng bộ hiển thị thông tin Early Check-out, Late Check-out, phụ thu/phạt, trạng thái hoàn tiền (`Chờ hoàn tiền` / `Đã hoàn tiền`), Nhật ký kiểm toán lưu trú trên Frontdesk, Manager, Room Assignment Timeline (`RM-018`) và trang `/my-bookings` của Khách hàng (ẩn tuyệt đối thông tin nội bộ nhân viên).

**Independent Test**: Mở cùng 1 đơn Early Check-out (có hoàn tiền) và 1 đơn Late Check-out (có phụ thu) trên Frontdesk Reservations, Room Timeline, Manager Bookings và Customer `/my-bookings` → số liệu khớp 100%, thanh Timeline phản ánh đúng giờ, và `/my-bookings` không lộ lý do miễn nội bộ hay tên nhân viên.

### Implementation for User Story 6

- [X] T044 [P] [US6] Map Early Check-out, Late Check-out, Refund Status, and new `StayOperationAuditActionType` entries in `src/BookingHotel.Application/Manager/Bookings/ManagerBookingAppService.cs` and `src/BookingHotel.Application/Bookings/CustomerBookingAppService.cs` (strictly omitting internal waiver reasons, staff names, and approval ticket IDs in Customer DTOs)
- [X] T045 [P] [US6] Display Early/Late Check-out badges, original checkout date, approved late time, fee/penalty breakdown, refund status (`PendingRefund`/`Refunded`) + **Xác nhận đã hoàn tiền** action, and Audit Log items in `angular/src/app/admin/manager/bookings/` and `angular/src/app/admin/frontdesk/reservations/`
- [X] T046 [P] [US6] Render approved Late Check-out right-edge extension & Early Check-out shortened bar badges accurately on `angular/src/app/admin/frontdesk/room-timeline/`
- [X] T047 [P] [US6] Display transparent Early Check-out summary (released nights, penalty if any, refund due & refund status) and Late Check-out summary (approved time, surcharge line item, updated outstanding balance + Pay Remaining CTA) without any internal staff notes in `angular/src/app/public/my-bookings/`

**Checkpoint**: Toàn bộ 3 cổng (Frontdesk, Manager, Customer) và Timeline hiển thị đồng bộ 100%.

---

## Phase 9: Polish & Cross-Cutting Verification

**Purpose**: Rà soát chất lượng toàn cục, chạy đầy đủ Quality Gates theo Hiến pháp & `quickstart.md`, và cập nhật `docs/roadmap.md`

- [X] T048 Run full Domain unit test suite (`dotnet test test/BookingHotel.Domain.Tests/BookingHotel.Domain.Tests.csproj`) and verify 100% PASS (0 failed, 0 skipped)
- [X] T049 Run full Backend solution build (`dotnet build BookingHotel.slnx`) and verify 0 Errors and 0 Warnings in RM-020 files
- [X] T050 Run Angular strict type-check (`npx ngc -p tsconfig.app.json --noEmit` in `angular/`), audit 0 native `<select>` tags, 0 hardcoded text, and 100% VI/EN localization key parity across `vi.json`, `en.json`, and `fallback-localizations.ts`
- [X] T051 Verify runtime health (`/health-status` 200 OK) and Swagger registration of all 8 RM-020 endpoints per `specs/020-early-late-checkout-management/quickstart.md`, and update `RM-020` status to `xong` with verification notes in `../docs/roadmap.md`

---

## Dependencies & Execution Order

### Phase Dependencies

- **Phase 1 (Setup)**: Bắt đầu ngay — các task `T001`–`T005` có thể chạy song song hoàn toàn.
- **Phase 2 (Foundational)**: Phụ thuộc Phase 1 (`T001`, `T002`) — **CHẶN** toàn bộ Phase 3–8 cho đến khi `T011` (`DbMigrator`) và `T009` (`Domain.Tests`) hoàn tất.
- **Phase 3 (US1 — Early Check-out & Manual Refund, P1 — MVP)**: Phụ thuộc Phase 2.
- **Phase 4 (US2 — Late Check-out & Conflict Resolution, P1)**: Phụ thuộc Phase 2 (độc lập với US1, dùng chung file `FrontdeskReservationAppService.cs` nên nên làm nối tiếp sau T016–T017).
- **Phase 5 (US3 — Unplanned Overdue Check-out, P1)**: Phụ thuộc `T016` (Unified Preview/CheckOut) & `T020` (`FrontdeskCheckoutModalComponent`).
- **Phase 6 (US4 — Proactive Stay Alert Bell, P1)**: Phụ thuộc Phase 2 (lưu ý `T032` chỉnh sửa cùng tệp `FrontdeskReservationAppService.cs` như `T016`/`T023`/`T029` nên thực hiện tuần tự với các task backend đó để tránh xung đột file; phần Angular `T034`–`T036` độc lập).
- **Phase 7 (US5 — Manager Policy Config & Hybrid Waiver, P2)**: Phụ thuộc Phase 2 (độc lập ở `ManagerHotelProfileAppService` & `HotelProfileComponent`, kết nối nút gửi phiếu vào modal ở `T043`).
- **Phase 8 (US6 — 3-Portal & Timeline Transparency, P2)**: Phụ thuộc hoàn tất dữ liệu từ US1–US5 (`T044`–`T047` có thể chạy song song).
- **Phase 9 (Polish & Verification)**: Phụ thuộc hoàn tất Phase 1–8.

### Parallel Opportunities

- **Phase 1**: `T001`, `T002`, `T003`, `T004`, `T005` song song 100%.
- **Phase 2**: `T006` + `T007` song song; sau `T008`, `T009` + `T012` + `T013` + `T014` song song.
- **Phase 8**: `T044`, `T045`, `T046`, `T047` song song hoàn toàn (khác module/file).

---

## Implementation Strategy

### MVP First (Phase 1 + Phase 2 + Phase 3 / US1)
1. Hoàn tất Phase 1 (Enums + i18n) và Phase 2 (Entities + `CheckOutPolicyDomainService` + Unit Tests + Migration + `DbMigrator` + DTOs).
2. Hoàn tất Phase 3 (US1 — Early Check-out + Giải phóng tồn kho + Xác nhận hoàn tiền thủ công).
3. Kiểm chứng độc lập MVP trước khi mở rộng sang US2–US6.

### Incremental Delivery
- **Increment 1 (MVP)**: Phase 1–3 → Trả phòng sớm & theo dõi hoàn tiền thủ công.
- **Increment 2**: Phase 4–5 → Trả phòng muộn (đăng ký trước + điều phối đổi phòng đơn kế tiếp tại chỗ + tự động tính quá giờ thực tế).
- **Increment 3**: Phase 6 → Chuông thông báo chủ động trên Topbar Lễ tân.
- **Increment 4**: Phase 7–9 → Cấu hình chính sách cấp khách sạn, Hybrid Waiver, hiển thị xuyên suốt 3 cổng & Quality Gates.

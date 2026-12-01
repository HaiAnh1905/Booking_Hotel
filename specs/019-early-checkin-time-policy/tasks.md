---
description: "Dependency-ordered implementation tasks for RM-019: Standard Check-in Time & Same-Day Early Check-in Policy"
---

# Tasks: Kiểm Soát Giờ Nhận Phòng Tiêu Chuẩn & Early Check-in (RM-019)

**Input**: Design documents from `BookingHotel/specs/019-early-checkin-time-policy/`  
**Prerequisites**: [plan.md](./plan.md) (required), [spec.md](./spec.md) (required), [research.md](./research.md), [data-model.md](./data-model.md), [contracts/early-checkin-api.yaml](./contracts/early-checkin-api.yaml), [quickstart.md](./quickstart.md)

**Tests**: Unit tests tầng Domain được yêu cầu bắt buộc theo Hiến pháp V và `SC-007` (`test/BookingHotel.Domain.Tests/Bookings/EarlyCheckInDomainServiceTests.cs`).

**Organization**: Công việc được tổ chức theo từng User Story (`US1` → `US5`) để mỗi phần có thể triển khai và kiểm chứng độc lập, với nền tảng Domain + Migration nằm ở Phase 2.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Có thể thực thi song song (khác tệp, không phụ thuộc task chưa hoàn thành)
- **[Story]**: Gắn nhãn User Story (`[US1]`..`[US5]`), chỉ dùng trong Phase 3–7 (không dùng ở Setup, Foundational, Polish)
- Mọi task đều chỉ rõ đường dẫn tệp chính xác tính từ gốc dự án `BookingHotel/`

---

## Phase 1: Setup (Shared Enums & Bilingual Localization)

**Purpose**: Định nghĩa các enum dùng chung và bộ khóa song ngữ VI/EN + fallback làm nền tảng cho toàn bộ Backend & Angular (Hiến pháp V — Zero Fixed Text).

- [X] T001 Add enums `EarlyCheckInFeeType` (`Free = 0`, `PercentageOfFirstNight = 1`, `FixedPerRoom = 2`), `FrontdeskCheckInMode` (`Standard = 0`, `EarlyCheckIn = 1`), `EarlyCheckInBlockReason` (`None = 0`, `BeforeArrivalDate = 1`, `AfterCheckOutDate = 2`, `InvalidBookingStatus = 3`, `PolicyDisabled = 4`, `BeforeEarliestAllowedTime = 5`, `NoMatchingFeeTier = 6`, `InsufficientCleanRooms = 7`), `CheckInRoomUnavailabilityReason` (`None = 0`, `RoomInactiveOrClosed = 1`, `RoomOccupied = 2`, `RoomNotClean = 3`, `RoomClosureOverlap = 4`, `SameDayBookingConflict = 5`, `RoomTypeMismatch = 6`), and extend `StayOperationAuditActionType` with `EarlyCheckIn = 7` and `EarlyCheckInFeeWaived = 8` in `src/BookingHotel.Domain.Shared/Bookings/BookingEnums.cs`
- [X] T002 [P] Add all RM-019 Vietnamese UI labels, status/tier/audit-action texts, and BusinessException error codes (`BookingHotel:EarlyCheckInPolicyDisabled`, `BookingHotel:EarlyCheckInBeforeEarliestTime`, `BookingHotel:EarlyCheckInFeeChanged`, `BookingHotel:EarlyCheckInGuestAgreementRequired`, `BookingHotel:EarlyCheckInWaiveReasonRequired`, `BookingHotel:EarlyCheckInEarliestTimeInvalid`, `BookingHotel:EarlyCheckInTiersRequired`, `BookingHotel:EarlyCheckInTiersContiguityInvalid`, `BookingHotel:EarlyCheckInTierFeeInvalid`, `BookingHotel:EarlyCheckInApprovalTicketAlreadyExists`, `BookingHotel:ApprovalTicketReasonRequired`) in `src/BookingHotel.Domain.Shared/Localization/BookingHotel/vi.json`
- [X] T003 [P] Add matching English translations for all RM-019 keys and error codes in `src/BookingHotel.Domain.Shared/Localization/BookingHotel/en.json` and mirror every VI/EN key in `angular/src/app/shared/localization/fallback-localizations.ts`

---

## Phase 2: Foundational (Entities, Domain Service, EF Core Migration & Domain Unit Tests)

**Purpose**: Xây dựng mô hình dữ liệu, nghiệp vụ thuần tầng Domain (`EarlyCheckInDomainService`), EF Core Migration kèm SQL backfill 2 bậc mặc định và bộ unit test tầng Domain.

**⚠️ CRITICAL**: Toàn bộ User Story (Phase 3–7) phụ thuộc vào Phase 2 hoàn tất.

- [X] T004 [P] Extend `Hotel` entity with `AllowEarlyCheckIn` (`bool`, required, default `true`), `EarliestAllowedCheckInTime` (`TimeSpan`, required, default `06:00:00`), and `EarlyCheckInTiersJson` (`string?`, max length `4000`, initialized in constructor via default 2-tier schedule for `StandardCheckInTime`) in `src/BookingHotel.Domain/Hotels/Hotel.cs`
- [X] T005 [P] Extend `Booking` entity with `IsEarlyCheckIn` (`bool`, required, default `false`), `EarlyCheckInMinutes` (`int`, required, default `0`), `EarlyCheckInFee` (`decimal(18,2)`, required, default `0`), `EarlyCheckInOriginalFee` (`decimal(18,2)`, required, default `0`), `EarlyCheckInWaived` (`bool`, required, default `false`), `EarlyCheckInWaivedReason` (`string?`, max length `1000`), `EarlyCheckInWaivedByUserId` (`Guid?`), `EarlyCheckInWaivedByUserName` (`string?`, max length `256`), and `EarlyCheckInApprovalTicketId` (`Guid?`) in `src/BookingHotel.Domain/Bookings/Booking.cs`
- [X] T006 Implement `EarlyCheckInDomainService` and domain records (`EarlyCheckInFeeTier`, `HotelEarlyCheckInPolicy`, `CheckInTimingEvaluation`, `EarlyCheckInFeeCalculation`, `CheckInRoomCandidateEvaluation`) in `src/BookingHotel.Domain/Bookings/EarlyCheckInDomainService.cs` covering: default 2-tier builder (`06:00–10:00` 50%, `10:00–StandardCheckInTime` 25%, plus safe fallbacks for `<= 10:00` and `<= 06:00`), policy validator (`FR-004`: `EarliestAllowedCheckInTime < StandardCheckInTime`, contiguous non-overlapping `[FromTime, ToTime)` tiers covering `[EarliestAllowedCheckInTime, StandardCheckInTime)`, `Free => 0`, `% => 0..100`, `FixedPerRoom => 0..100_000_000`), `HotelTimeZoneHelper` timing classification (`BR-001`, `BR-002`, `EC-01`, `EC-05`), first-night price resolver (`EC-06`: `PricingSnapshotJson.DailyPrices[0]` -> `TotalAmount / (Nights * RoomsCount)` -> `RoomType.BasePrice`), per-room 1,000 VND `MidpointRounding.AwayFromZero` fee calculation × `RoomsCount` (`BR-005`), hard-block before `EarliestAllowedCheckInTime` / disabled policy (`BR-003`, `EC-02`, `EC-03`), and room candidate readiness allowing immediate Early Check-in once previous booking is `Completed` (`IsActive = false`) and room is `Clean`/`Inspected` (`BR-004`, `EC-04`)
- [X] T007 Configure EF Core Fluent API mappings for the 3 new `Hotel` columns (`AllowEarlyCheckIn` default `true`, `EarliestAllowedCheckInTime` default `06:00:00`, `EarlyCheckInTiersJson` `HasMaxLength(4000)`) and 9 new `Booking` columns (`EarlyCheckInFee` & `EarlyCheckInOriginalFee` `HasPrecision(18, 2)`, `EarlyCheckInWaivedReason` `HasMaxLength(1000)`, `EarlyCheckInWaivedByUserName` `HasMaxLength(256)`, filtered index `IX_AppBookings_EarlyCheckInApprovalTicketId` with `[EarlyCheckInApprovalTicketId] IS NOT NULL`) in `src/BookingHotel.EntityFrameworkCore/EntityFrameworkCore/BookingHotelDbContext.cs`
- [X] T008 Create EF Core migration `Add_Early_CheckIn_Policy_And_Booking_Fields` in `src/BookingHotel.EntityFrameworkCore/Migrations/` with dynamic SQL backfill in `Up()` populating `EarlyCheckInTiersJson` (and `AllowEarlyCheckIn`) per existing hotel's `StandardCheckInTime`, build solution, and apply via `src/BookingHotel.DbMigrator/BookingHotel.DbMigrator.csproj`
- [X] T009 [P] Write comprehensive Domain unit test suite in `test/BookingHotel.Domain.Tests/Bookings/EarlyCheckInDomainServiceTests.cs` covering all `GetDefaultPolicy` branches, `ValidateAndSerializePolicy` (`FR-004` valid/gap/overlap/out-of-range), `EvaluateCheckInTiming` (`BR-002`, `EC-01`, `EC-05`), `ResolveFirstNightUnitPrice` (`EC-06`), `CalculateEarlyCheckInFee` (`BR-003`, `BR-005`, `EC-02`, `EC-03`, multi-room & 1,000 VND rounding), and `EvaluateRoomCandidateForCheckIn` (`BR-004`, `EC-04`)
- [X] T010 Run `dotnet test test/BookingHotel.Domain.Tests/BookingHotel.Domain.Tests.csproj` to confirm 100% PASS on all existing and new RM-019 Domain unit tests

**Checkpoint**: Foundation ready — CSDL đã nâng cấp với chính sách mặc định 2 bậc và 100% logic cốt lõi đã được chứng minh bằng unit test.

---

## Phase 3: User Story 1 — Nhận diện Giờ Tiêu chuẩn & Xem trước Early Check-in (Priority: P1) 🎯 MVP

**Goal**: Khi Lễ tân mở modal Check-in cho Booking `Confirmed`, hệ thống tự động gọi API Preview để đối chiếu giờ khách sạn với `StandardCheckInTime`, phân tách Standard vs Early Check-in, kiểm tra trạng thái phòng sạch/xung đột cùng ngày, tính phụ thu & công nợ dự kiến 100% từ Backend và hiển thị trực quan.

**Independent Test**: Mở modal Check-in cho cùng 1 Booking ở 2 mốc thời gian (trước và từ `StandardCheckInTime` trở đi) + Booking ngày thứ 2 + Booking tương lai → xác nhận Preview tự phân nhánh chính xác, hiển thị phút sớm/bậc phí/phụ thu/phòng sạch khả dụng mà không thay đổi CSDL.

### Implementation for User Story 1

- [X] T011 [P] [US1] Add `EarlyCheckInFeeTierDto`, `PreviewFrontdeskCheckInInputDto` (`[Required] HotelId`, optional `RoomIds`), `CheckInRoomCandidateDto`, `EarlyCheckInApprovalTicketSummaryDto`, and `PreviewFrontdeskCheckInResultDto` matching `contracts/early-checkin-api.yaml` in `src/BookingHotel.Application.Contracts/Frontdesk/FrontdeskReservationDtos.cs`
- [X] T012 [P] [US1] Add `Task<PreviewFrontdeskCheckInResultDto> PreviewCheckInAsync(Guid id, PreviewFrontdeskCheckInInputDto input)` to `src/BookingHotel.Application.Contracts/Frontdesk/IFrontdeskReservationAppService.cs`
- [X] T013 [US1] Implement read-only `PreviewCheckInAsync` (`[Authorize(BookingHotelPermissions.Bookings.CheckIn)]`) in `src/BookingHotel.Application/Frontdesk/FrontdeskReservationAppService.cs`: verify hotel access, inject `EarlyCheckInDomainService` & `IRepository<OperationalApprovalTicket, Guid>`, evaluate hotel clock timing, effective multi-tier fee, latest non-cancelled `OperationalApprovalTicket (EarlyCheckIn, BookingId)`, `CanWaiveEarlyCheckInFee` via `BookingHotelPermissions.Bookings.ApproveException`, projected total/outstanding/PaymentStatus via `BookingPaymentDomainService`, and per-room readiness/conflict reasons across same-type active rooms & currently assigned rooms (depends on T006, T011, T012)
- [X] T014 [US1] Expose `[HttpPost("{id}/check-in/preview")]` delegating to `_service.PreviewCheckInAsync(id, input)` in `src/BookingHotel.HttpApi/Controllers/Frontdesk/FrontdeskReservationController.cs` (depends on T013)
- [X] T015 [P] [US1] Add TypeScript enums (`EarlyCheckInFeeType`, `FrontdeskCheckInMode`, `EarlyCheckInBlockReason`, `CheckInRoomUnavailabilityReason`), DTO interfaces (`EarlyCheckInFeeTierDto`, `PreviewFrontdeskCheckInInputDto`, `CheckInRoomCandidateDto`, `EarlyCheckInApprovalTicketSummaryDto`, `PreviewFrontdeskCheckInResultDto`), and `previewCheckIn(id, input)` method in `angular/src/app/admin/services/frontdesk/frontdesk.service.ts`
- [X] T016 [US1] Integrate automatic `previewCheckIn` loading and read-only Preview Early Check-in UI panel (Standard vs Early badge, hotel clock vs `StandardCheckInTime`, minutes early, matched tier, fee per room & total, projected total/outstanding, hard-block alert when `!canProceed`, room readiness badges with conflict reason & clean replacement selection via `<bh-searchable-select>`, Frontdesk concept `#99FF99/#808080`) in `angular/src/app/admin/frontdesk/check-in-out/frontdesk-check-in-out.component.ts`, `angular/src/app/admin/frontdesk/check-in-out/frontdesk-check-in-out.component.html`, and `angular/src/app/admin/frontdesk/check-in-out/frontdesk-check-in-out.component.scss` (depends on T014, T015)

**Checkpoint**: User Story 1 (MVP) hoạt động độc lập và kiểm thử được đầy đủ trên `/frontdesk/check-in-out`.

---

## Phase 4: User Story 2 — Thực hiện Early Check-in Có Phụ Thu & Đồng Bộ Công Nợ / Timeline (Priority: P1)

**Goal**: Cho phép hoàn tất Early Check-in nguyên tử cho Booking `1..RoomsCount` phòng sạch, yêu cầu xác nhận khách đồng ý phụ thu, chống lệch giá giữa Preview và Confirm (`BR-009`), cộng phụ thu vào `TotalAmount`/`OutstandingAmount`/`PaymentStatus` (tạo `0` `PaymentTransaction`), đồng bộ `RoomAssignment.PlannedCheckInDateTime = hotelNow` lên Timeline (`RM-018`) và ghi `StayOperationAuditLog`.

**Independent Test**: Hoàn tất Early Check-in lúc `10:00` cho 1 đơn 1 phòng đã `Paid` và 1 đơn 2 phòng `Unpaid`, đồng thời kiểm thử kịch bản giá thay đổi giữa Preview và Confirm → xác nhận công nợ, trạng thái phòng, Timeline và Audit Log khớp 100%, `0` `PaymentTransaction` tự tạo.

### Implementation for User Story 2

- [X] T017 [P] [US2] Extend `FrontdeskCheckInDto` with `ExpectedEarlyCheckInFee` (`decimal?`), `GuestAgreedToEarlyCheckInFee` (`bool`), `WaiveEarlyCheckInFee` (`bool`), `EarlyCheckInWaiveReason` (`string?`, `[StringLength(1000)]`), and `ApprovalTicketId` (`Guid?`) in `src/BookingHotel.Application.Contracts/Frontdesk/FrontdeskReservationDtos.cs`
- [X] T018 [US2] Update `AssignRoomsInternalAsync` and `ValidateRoomScheduleFreeAsync` in `src/BookingHotel.Application/Frontdesk/FrontdeskReservationAppService.cs` to accept optional `DateTime? overridePlannedCheckInDateTime`: evaluate active room conflicts from `overridePlannedCheckInDateTime ?? plannedIn` (permitting immediate check-in after previous booking `Completed` + room `Clean`/`Inspected` per `BR-004`) and update `PlannedCheckInDateTime` on ALL active `RoomAssignment` records of the booking (both preserved existing assignments and newly inserted assignments)
- [X] T019 [US2] Upgrade `CheckInAsync` in `src/BookingHotel.Application/Frontdesk/FrontdeskReservationAppService.cs` to execute inside `UnitOfWorkManager.Begin(requiresNew: true, isTransactional: true)` under `AcquireRoomTypeAndBookingLockAsync`: re-evaluate timing/policy/fee via `EarlyCheckInDomainService`, hard-block disabled policy (`BookingHotel:EarlyCheckInPolicyDisabled`) or arrival before `EarliestAllowedCheckInTime` (`BookingHotel:EarlyCheckInBeforeEarliestTime`), guard stale fee (`Math.Abs(calculatedFee - input.ExpectedEarlyCheckInFee) >= 1m` -> `BookingHotel:EarlyCheckInFeeChanged`), enforce `GuestAgreedToEarlyCheckInFee == true` when `effectiveFee > 0` (`BookingHotel:EarlyCheckInGuestAgreementRequired`), persist `IsEarlyCheckIn`, `EarlyCheckInMinutes`, `EarlyCheckInFee`, `EarlyCheckInOriginalFee`, add `effectiveFee` to `Booking.TotalAmount` & `ExpectedPaymentAmount`, recompute `Booking.PaymentStatus` via `BookingPaymentDomainService` (0 `PaymentTransaction` inserted), pass `overridePlannedCheckInDateTime: hotelNow` when `isEarlyCheckIn`, mark all rooms `Occupied`, and insert `StayOperationAuditLog` (`StayOperationAuditActionType.EarlyCheckIn`) (depends on T017, T018)
- [X] T020 [P] [US2] Extend TypeScript `FrontdeskCheckInDto` interface with `expectedEarlyCheckInFee`, `guestAgreedToEarlyCheckInFee`, `waiveEarlyCheckInFee`, `earlyCheckInWaiveReason`, and `approvalTicketId` in `angular/src/app/admin/services/frontdesk/frontdesk.service.ts`
- [X] T021 [US2] Wire Early Check-in confirmation controls in `angular/src/app/admin/frontdesk/check-in-out/frontdesk-check-in-out.component.ts` and `angular/src/app/admin/frontdesk/check-in-out/frontdesk-check-in-out.component.html`: add mandatory guest fee-agreement checkbox (`<span class="text-danger">*</span>` non-bold) when `effectiveEarlyCheckInFee > 0`, disable confirm when `!canProceed` or selected rooms not eligible, send `expectedEarlyCheckInFee` + `guestAgreedToEarlyCheckInFee`, and catch `BookingHotel:EarlyCheckInFeeChanged` to show toastr warning and automatically reload Preview (depends on T016, T019, T020)

**Checkpoint**: User Stories 1 & 2 hoàn chỉnh — luồng Check-in tiêu chuẩn & Early Check-in có phí hoạt động nguyên tử và đồng bộ tức thời sang Timeline & công nợ.

---

## Phase 5: User Story 3 — Cấu Hình Chính Sách & Biểu Phí Early Check-in bởi Hotel Manager (Priority: P1)

**Goal**: Cho phép Hotel Manager / Tenant Admin bật/tắt Early Check-in, đặt `EarliestAllowedCheckInTime` và quản lý danh sách bậc biểu phí nối tiếp (Miễn phí / `%` giá đêm đầu / Cố định mỗi phòng) ngay trên `/manager/hotel-profile`, kèm kiểm tra toàn vẹn tại Backend và chặn `403 Forbidden` với Receptionist.

**Independent Test**: Hotel Manager cấu hình biểu phí 2 bậc trên `/manager/hotel-profile`, xác nhận validation từ chối cấu hình sai, lưu thành công → mở Preview bên Lễ tân thấy áp dụng ngay mức phí mới; thử gọi `PUT /api/app/manager/hotel-profile` bằng token Receptionist → nhận `403 Forbidden`.

### Implementation for User Story 3

- [X] T022 [P] [US3] Extend `ManagerHotelProfileDto` with `AllowEarlyCheckIn` (`bool`), `EarliestAllowedCheckInTime` (`TimeSpan`), and `EarlyCheckInTiers` (`List<EarlyCheckInFeeTierDto>`), and extend `UpdateManagerHotelProfileDto` with nullable `AllowEarlyCheckIn`, `EarliestAllowedCheckInTime`, and `EarlyCheckInTiers` in `src/BookingHotel.Application.Contracts/Manager/Hotels/ManagerHotelProfileDtos.cs`
- [X] T023 [US3] Inject `EarlyCheckInDomainService` into `src/BookingHotel.Application/Manager/Hotels/ManagerHotelProfileAppService.cs`: map normalized effective policy in `GetAsync`/`MapProfileDto`, validate & persist `AllowEarlyCheckIn`, `EarliestAllowedCheckInTime`, and normalized `EarlyCheckInTiersJson` against `input.StandardCheckInTime` in `UpdateAsync` (keeping `[Authorize(BookingHotelPermissions.Hotels.Default)]` + `CheckHotelManagerAccessAsync` so Receptionist receives `403 Forbidden`, and adjusting final tier `ToTime` gracefully if a caller omits Early Check-in fields when changing `StandardCheckInTime`) (depends on T006, T022)
- [X] T024 [P] [US3] Extend `ManagerHotelProfileDto` and `UpdateManagerHotelProfileDto` TypeScript interfaces with `allowEarlyCheckIn`, `earliestAllowedCheckInTime`, and `earlyCheckInTiers` in `angular/src/app/admin/services/manager/manager-hotel-profile.service.ts`
- [X] T025 [US3] Add reactive Early Check-in multi-tier editor logic (toggle `allowEarlyCheckIn`, `earliestAllowedCheckInTime` control, add/remove tier rows with automatic contiguous boundary sync from `earliestAllowedCheckInTime` through `standardCheckInTime`, client-side mirror validation, and save payload mapping) in `angular/src/app/admin/manager/hotel-profile/hotel-profile.component.ts` (depends on T023, T024)
- [X] T026 [US3] Build Early Check-in Policy configuration UI card (Manager Concept `#FFFFFF/#00FFFF/#000000`, `<bh-searchable-select>` for tier `feeType` with zero native `<select>`, required `<span class="text-danger">*</span>` non-bold, contiguous timeline visual summary) in `angular/src/app/admin/manager/hotel-profile/hotel-profile.component.html` and `angular/src/app/admin/manager/hotel-profile/hotel-profile.component.scss` (depends on T025)

**Checkpoint**: User Story 3 hoàn chỉnh — toàn bộ vòng lặp cấu hình quản lý ↔ tính phí tại quầy chạy 100% dữ liệu thật từ CSDL.

---

## Phase 6: User Story 4 — Miễn Phụ Thu Early Check-in Ngoại Lệ (Hybrid Waiver) & Phân Quyền (Priority: P2)

**Goal**: Triển khai đầy đủ cơ chế miễn phụ thu ngoại lệ kết hợp: Quản lý (`ApproveException`) miễn trực tiếp kèm lý do (`>= 5` ký tự), và Lễ tân gửi phiếu `OperationalApprovalTicket (EarlyCheckIn)` gắn `BookingId` để Quản lý duyệt trên `/manager/approvals` rồi tự động áp dụng miễn phí `0 ₫` khi hoàn tất Check-in; chặn tuyệt đối `403 Forbidden` mọi nỗ lực vượt quyền.

**Independent Test**: (1) Hotel Manager miễn trực tiếp kèm lý do; (2) Receptionist gửi phiếu `EarlyCheckIn` → Manager duyệt trên `/manager/approvals` → Receptionist tải lại Preview và hoàn tất miễn phí có lưu `EarlyCheckInApprovalTicketId`; (3) Receptionist gửi `waiveEarlyCheckInFee: true` không có phiếu `Approved` → Backend trả `403 Forbidden`.

### Implementation for User Story 4

- [X] T027 [P] [US4] Harden `OperationalApprovalAppService.CreateAsync` in `src/BookingHotel.Application/Approvals/OperationalApprovalAppService.cs` to call `EnsureUserHasAccessToHotelAsync(input.HotelId)`, enforce `input.Reason.Trim().Length >= 5` (`BookingHotel:ApprovalTicketReasonRequired`), and reject creating a new `ApprovalTicketType.EarlyCheckIn` ticket when the same `BookingId` already has a `Pending` or `Approved` `EarlyCheckIn` ticket (`BookingHotel:EarlyCheckInApprovalTicketAlreadyExists`)
- [X] T028 [US4] Implement Hybrid Waiver logic in `CheckInAsync` in `src/BookingHotel.Application/Frontdesk/FrontdeskReservationAppService.cs`: query valid `Approved` `OperationalApprovalTicket` (`TicketType == EarlyCheckIn`, `HotelId == booking.HotelId`, `BookingId == booking.Id`, matching `input.ApprovalTicketId` if provided) to auto-waive (`EarlyCheckInFee = 0`, `EarlyCheckInOriginalFee = calculatedFee`, `EarlyCheckInWaived = true`, `EarlyCheckInApprovalTicketId = ticket.Id`, `EarlyCheckInWaivedByUserId = ticket.ReviewedByManagerId`, `EarlyCheckInWaivedByUserName = ticket.ReviewedByManagerName`, `EarlyCheckInWaivedReason = ticket.Reason`); if `input.WaiveEarlyCheckInFee` is requested without an `Approved` ticket, verify `BookingHotelPermissions.Bookings.ApproveException` (throw `AbpAuthorizationException` -> `403 Forbidden` if denied) and enforce `EarlyCheckInWaiveReason.Trim().Length >= 5` (`BookingHotel:EarlyCheckInWaiveReasonRequired`); write `StayOperationAuditActionType.EarlyCheckInFeeWaived` to `StayOperationAuditLog` (depends on T019, T027)
- [X] T029 [P] [US4] Extend `FrontdeskApprovalModalComponent` in `angular/src/app/admin/frontdesk/components/frontdesk-approval-modal.component.ts` and `angular/src/app/admin/frontdesk/components/frontdesk-approval-modal.component.html` to accept optional `@Input() bookingId?: string`, `@Input() presetTicketType?: ApprovalTicketType`, `@Input() presetAmount?: number | null`, and `@Input() lockTicketType = false`, passing `bookingId` in `approvalService.create(...)`
- [X] T030 [US4] Add Hybrid Waiver UX to the Check-in modal in `angular/src/app/admin/frontdesk/check-in-out/frontdesk-check-in-out.component.ts`, `angular/src/app/admin/frontdesk/check-in-out/frontdesk-check-in-out.component.html`, and `angular/src/app/admin/frontdesk/check-in-out/frontdesk-check-in-out.component.scss`: direct waiver toggle + required reason textarea (`*` red non-bold, min 5 chars) when `canWaiveEarlyCheckInFee`; green auto-waived banner when `hasApprovedWaiverTicket`; ticket status badge (`Pending`/`Rejected`) + **"Gửi phiếu xin miễn phí"** button (opening `FrontdeskApprovalModalComponent` pre-filled with `bookingId`, `EarlyCheckIn`, `calculatedEarlyCheckInFee`) + **"Làm mới Preview"** button for Receptionist (depends on T021, T028, T029)
- [X] T031 [US4] Verify and enhance `/manager/approvals` card display for `EarlyCheckIn` tickets (showing booking reference/amount cleanly with VI/EN labels) in `angular/src/app/admin/manager/manager-approvals/manager-approvals.component.ts` and `angular/src/app/admin/manager/manager-approvals/manager-approvals.component.html`

**Checkpoint**: User Story 4 hoàn chỉnh — cơ chế miễn phụ thu Hybrid hoạt động liền mạch giữa Lễ tân và Quản lý với kiểm soát RBAC `403` chặt chẽ.

---

## Phase 7: User Story 5 — Minh Bạch Hiển Thị & Nhật Ký Kiểm Toán Xuyên Suốt 3 Cổng (Priority: P2)

**Goal**: Hiển thị đồng bộ thông tin Early Check-in, phụ thu/miễn phí và Nhật ký kiểm toán (`StayOperationAuditLog`) trên Frontdesk Reservations, Room Timeline, Manager Bookings, và hiển thị minh bạch (không lộ thông tin nội bộ) trên `/my-bookings` của Khách hàng.

**Independent Test**: Mở chi tiết 1 đơn Early Check-in có phí và 1 đơn Early Check-in miễn phí lần lượt trên `/frontdesk/reservations`, `/frontdesk/room-timeline`, `/manager/bookings`, và `/my-bookings` → số liệu khớp 100%, Timeline bắt đầu đúng giờ nhận sớm, và `/my-bookings` không lộ `EarlyCheckInWaivedReason` hay tên nhân viên duyệt.

### Implementation for User Story 5

- [X] T032 [P] [US5] Extend `FrontdeskReservationListItemDto` (with `IsEarlyCheckIn`, `EarlyCheckInMinutes`, `EarlyCheckInFee`, `EarlyCheckInWaived`) and `FrontdeskReservationDetailDto` (with `EarlyCheckInOriginalFee`, `EarlyCheckInWaivedReason`, `EarlyCheckInWaivedByUserName`, `EarlyCheckInApprovalTicketId`, and `List<StayOperationAuditLogDto> StayAuditLogs`) in `src/BookingHotel.Application.Contracts/Frontdesk/FrontdeskReservationDtos.cs` and populate them in `GetListAsync` and `BuildDetailDtoAsync` in `src/BookingHotel.Application/Frontdesk/FrontdeskReservationAppService.cs`
- [X] T033 [P] [US5] Extend `ManagerBookingDto` with `IsEarlyCheckIn`, `EarlyCheckInMinutes`, `EarlyCheckInFee`, `EarlyCheckInOriginalFee`, `EarlyCheckInWaived`, `EarlyCheckInWaivedReason`, `EarlyCheckInWaivedByUserName`, and `EarlyCheckInApprovalTicketId` in `src/BookingHotel.Application.Contracts/Manager/Bookings/ManagerBookingDtos.cs` and map them in `GetListAsync` and `GetAsync` in `src/BookingHotel.Application/Manager/Bookings/ManagerBookingAppService.cs`
- [X] T034 [P] [US5] Extend `CustomerBookingDetailDto` with ONLY the 4 customer-safe fields (`IsEarlyCheckIn`, `ActualCheckInTime`, `EarlyCheckInFee`, `EarlyCheckInWaived` — omitting `EarlyCheckInWaivedReason`, `EarlyCheckInWaivedByUserName`, `EarlyCheckInApprovalTicketId`) in `src/BookingHotel.Application.Contracts/PublicBookings/Dtos/CustomerBookingDtos.cs` and map them in `BuildBookingDetailFromSnapshot` in `src/BookingHotel.Application/PublicBookings/CustomerBookingAppService.cs`
- [X] T035 [P] [US5] Add `IsEarlyCheckIn` flag to `RoomTimelineAssignmentBarDto` in `src/BookingHotel.Application.Contracts/Frontdesk/FrontdeskRoomTimelineDtos.cs` and map `b.IsEarlyCheckIn` in `src/BookingHotel.Application/Frontdesk/FrontdeskRoomTimelineAppService.cs`
- [X] T036 [P] [US5] Sync TypeScript DTO interfaces for Early Check-in metadata & `stayAuditLogs` across `angular/src/app/admin/services/frontdesk/frontdesk.service.ts`, `angular/src/app/admin/services/frontdesk/frontdesk-timeline.service.ts`, `angular/src/app/admin/services/manager/manager-booking.service.ts`, and `angular/src/app/public/services/customer-booking.service.ts`
- [X] T037 [P] [US5] Render Early Check-in badge, fee/waiver breakdown, and `StayAuditLogs` (including `EarlyCheckIn` & `EarlyCheckInFeeWaived` labels) in `angular/src/app/admin/frontdesk/reservations/frontdesk-reservations.component.ts`, `angular/src/app/admin/frontdesk/reservations/frontdesk-reservations.component.html`, and `angular/src/app/admin/frontdesk/reservations/frontdesk-reservations.component.scss`, plus subtle Early Check-in indicator on Timeline bars in `angular/src/app/admin/frontdesk/room-timeline/room-timeline.component.html` and `angular/src/app/admin/frontdesk/room-timeline/room-timeline.component.scss` (depends on T032, T035, T036)
- [X] T038 [P] [US5] Render Early Check-in detail block (badge, minutes early, applied/original fee, waiver actor/reason) and localize `EarlyCheckIn (7)` / `EarlyCheckInFeeWaived (8)` in Stay Audit Logs in `angular/src/app/admin/manager/bookings/booking-detail-modal/booking-detail-modal.component.ts`, `angular/src/app/admin/manager/bookings/booking-detail-modal/booking-detail-modal.component.html`, and `angular/src/app/admin/manager/bookings/booking-detail-modal/booking-detail-modal.component.scss` (depends on T033, T036)
- [X] T039 [P] [US5] Render Customer-safe Early Check-in badge and `Phụ thu nhận phòng sớm` (or `Miễn phí nhận phòng sớm`) line item in booking detail modal (preserving existing `PayOutstanding` flow and hiding all internal staff waiver metadata) in `angular/src/app/public/booking/my-bookings/my-bookings.component.html`, `angular/src/app/public/booking/my-bookings/my-bookings.component.ts`, and `angular/src/app/public/booking/my-bookings/my-bookings.component.scss` (depends on T034, T036)

**Checkpoint**: User Story 5 hoàn chỉnh — dữ liệu Early Check-in đồng nhất tuyệt đối trên cả 3 cổng và Lịch phân bổ phòng Timeline.

---

## Phase 8: Polish & Cross-Cutting Verification

**Purpose**: Kiểm tra chất lượng toàn diện, tuân thủ Hiến pháp dự án và hoàn thiện nghiệm thu theo `quickstart.md`.

- [X] T040 Audit all modified Angular components, templates, and localization files (`vi.json`, `en.json`, `fallback-localizations.ts`) to confirm 0 fixed text, 0 native `<select>` elements, required `*` red non-bold compliance, and Role-Based Color Concept compliance across `angular/src/app/`
- [X] T041 Execute full Backend build (`dotnet build BookingHotel.slnx --no-restore -m:1 -nr:false` -> 0 warnings, 0 errors), verify `BookingHotel.DbMigrator`, and run full unit tests (`dotnet test test/BookingHotel.Domain.Tests/BookingHotel.Domain.Tests.csproj --no-build` -> 100% PASS)
- [X] T042 Execute Angular strict compilation check (`npx ngc -p tsconfig.app.json --noEmit` in `angular/` -> 0 errors), restart `BookingHotel.HttpApi.Host` verifying `https://localhost:44386/health-status` (`200 OK`), and validate end-to-end scenarios from `specs/019-early-checkin-time-policy/quickstart.md`
- [X] T043 Update `RM-019` status in `../docs/roadmap.md` to `xong` and verify all task checkboxes in `specs/019-early-checkin-time-policy/tasks.md` are marked `[X]`

---

## Dependencies & Execution Order

### Phase Dependencies

- **Phase 1 (Setup — `T001`–`T003`)**: Không phụ thuộc — bắt đầu ngay.
- **Phase 2 (Foundational — `T004`–`T010`)**: Phụ thuộc Phase 1 — **CHẶN** toàn bộ Phase 3–7 cho tới khi Entity + Domain Service + Migration + Domain Unit Tests hoàn tất.
- **Phase 3 (`US1`, P1 — MVP)**: Phụ thuộc Phase 2.
- **Phase 4 (`US2`, P1)**: Phụ thuộc Phase 2 và tận dụng DTO/UI khung của Phase 3 (`T016`).
- **Phase 5 (`US3`, P1)**: Phụ thuộc Phase 2 — hoàn toàn độc lập với Phase 3 & Phase 4 (có thể chạy song song).
- **Phase 6 (`US4`, P2)**: Phụ thuộc Phase 4 (`T019`, `T021`) để gắn luồng Hybrid Waiver vào Confirm & Check-in modal.
- **Phase 7 (`US5`, P2)**: Phụ thuộc Phase 2 (Backend DTO mapping độc lập hoàn toàn, có thể bắt đầu ngay sau Phase 2; kiểm thử hiển thị cuối cùng sau Phase 4 & 6).
- **Phase 8 (Polish)**: Phụ thuộc Phase 3–7 hoàn tất.

### Parallel Opportunities

- **Phase 1**: `T002` (`vi.json`) và `T003` (`en.json` + `fallback-localizations.ts`) chạy song song sau/cùng `T001`.
- **Phase 2**: `T004` (`Hotel.cs`) và `T005` (`Booking.cs`) chạy song song; sau đó `T006` (`EarlyCheckInDomainService.cs`) + `T007` (`BookingHotelDbContext.cs`), rồi `T008` (Migration) & `T009` (`EarlyCheckInDomainServiceTests.cs`) song song.
- **Phase 3 (`US1`)**: `T011`, `T012`, `T015` chạy song song.
- **Phase 5 (`US3`)**: Có thể chạy hoàn toàn song song với Phase 3–4; bên trong Phase 5, `T022` và `T024` chạy song song.
- **Phase 7 (`US5`)**: `T032`, `T033`, `T034`, `T035`, `T036` (5 nhóm tệp hoàn toàn tách biệt) chạy song song, sau đó `T037`, `T038`, `T039` (3 cổng UI tách biệt) chạy song song!

### Parallel Example: User Story 5 (3-Portal Visibility)

```text
# Batch 1 (Backend DTOs & AppServices + Angular Service Models — 5 parallel streams):
T032 [P] [US5] FrontdeskReservationDtos + FrontdeskReservationAppService
T033 [P] [US5] ManagerBookingDtos + ManagerBookingAppService
T034 [P] [US5] CustomerBookingDtos + CustomerBookingAppService
T035 [P] [US5] FrontdeskRoomTimelineDtos + FrontdeskRoomTimelineAppService
T036 [P] [US5] Angular Service DTOs (frontdesk, timeline, manager-booking, customer-booking)

# Batch 2 (3 Independent Portal UIs — 3 parallel streams):
T037 [P] [US5] Frontdesk Reservations + Room Timeline UI
T038 [P] [US5] Manager Booking Detail Modal UI
T039 [P] [US5] Customer /my-bookings UI
```

---

## Implementation Strategy

### MVP First (Phase 1 + Phase 2 + Phase 3 + Phase 4)
1. Hoàn tất Phase 1 (Enums + i18n) và Phase 2 (Entities + `EarlyCheckInDomainService` + EF Core Migration backfill mặc định 2 bậc + 100% Domain Unit Tests PASS).
2. Triển khai Phase 3 (`US1` — Preview Early Check-in) → **Checkpoint MVP Preview**.
3. Triển khai Phase 4 (`US2` — Confirm Early Check-in nguyên tử + Công nợ + Timeline).

### Incremental Delivery (Full RM-019)
4. Triển khai Phase 5 (`US3` — Manager Hotel Profile cấu hình biểu phí nhiều bậc).
5. Triển khai Phase 6 (`US4` — Hybrid Waiver: trực tiếp cho Manager + phiếu `OperationalApprovalTicket (EarlyCheckIn)` cho Lễ tân).
6. Triển khai Phase 7 (`US5` — Hiển thị xuyên suốt 3 cổng & Audit Log).
7. Chạy Phase 8 (Audit i18n/UI, Build 0 errors/warnings, Unit Tests 100% PASS, `ngc --noEmit` 0 errors, xác minh `quickstart.md`, cập nhật `docs/roadmap.md`).

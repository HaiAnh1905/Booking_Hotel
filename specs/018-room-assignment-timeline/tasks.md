---
description: "Task list for RM-018 — Room Assignment Timeline & Multi-Room Assignment"
---

# Tasks: Lịch Phân Bổ Phòng Dòng Thời Gian & Gán Đa Phòng (RM-018)

**Input**: Design documents from `/specs/018-room-assignment-timeline/`  
**Prerequisites**: `plan.md`, `spec.md` (Clarified), `research.md`, `data-model.md`, `contracts/room-assignment-timeline-api.md`, `quickstart.md`

**Tests**: Bắt buộc theo Hiến pháp V (`BookingHotel.Domain.Tests` cho toàn bộ quy tắc ngày-giờ, khoảng đệm chuyển giao, chống trùng lịch và bất biến đa phòng) và cổng kiểm tra build Backend + Angular `ngc --noEmit`.

**Organization**: Các đầu việc được nhóm theo đúng thứ tự DDD (Setup → Foundational → User Stories P1/P2 → Polish) để mỗi User Story đều triển khai và kiểm thử độc lập được.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Có thể chạy song song (khác file, không phụ thuộc tác vụ chưa hoàn thành)
- **[Story]**: Mã User Story tương ứng (`[US1]`–`[US5]`)
- Đường dẫn tính từ thư mục gốc repository `BookingHotel/` (riêng roadmap ở `../docs/roadmap.md`)

---

## Phase 1: Setup & Shared Contracts (Enums + Đa ngôn ngữ)

**Purpose**: Chuẩn bị các Enum mới và toàn bộ khóa bản địa hóa song ngữ Việt – Anh (Zero Fixed Text theo Hiến pháp V) cho toàn bộ tính năng.

- [X] T001 Mở rộng các enum trong `src/BookingHotel.Domain.Shared/Bookings/BookingEnums.cs`: bổ sung `RoomAssignmentStatus.PartiallyAssigned = 3`, `StayOperationAuditActionType.AssignRooms = 5`, `StayOperationAuditActionType.ReassignRoom = 6`, và enum mới `TimelineTurnoverStatus` (`Valid = 1`, `InsufficientBuffer = 2`, `DirectOverlap = 3`).
- [X] T002 [P] Khai báo đầy đủ toàn bộ khóa giao diện, nhãn bộ lọc, trạng thái, cảnh báo chuyển giao, nút thao tác và 8 mã lỗi nghiệp vụ (`BookingHotel:DuplicateRoomAssignmentRequested`, `BookingHotel:AssignedRoomsExceedBookingCount`, `BookingHotel:CheckedInBookingMustUseReassign`, `BookingHotel:CheckInRequiresAllRoomsAssigned`, `BookingHotel:ReassignSourceRoomNotAssigned`, `BookingHotel:RoomTurnoverBufferConflict`, `BookingHotel:TurnoverBufferOutOfRange`, `BookingHotel:TurnoverBufferExceedsStandardGapConfirmationRequired`) vào `src/BookingHotel.Domain.Shared/Localization/BookingHotel/vi.json` và `src/BookingHotel.Domain.Shared/Localization/BookingHotel/en.json`.
- [X] T003 [P] Đồng bộ toàn bộ cặp khóa dịch mới (VI + EN) từ T002 vào `angular/src/app/shared/localization/fallback-localizations.ts` (đảm bảo Zero Fixed Text).

---

## Phase 2: Foundational (Entities, Core Domain Engine, Migration & Backfill)

**Purpose**: Xây dựng lõi thực thể, thuật toán kiểm tra trùng lặp ngày-giờ kèm khoảng đệm chuyển giao và áp dụng EF Core Migration + SQL backfill.

**⚠️ CRITICAL**: Toàn bộ User Stories (Phase 3–7) chỉ bắt đầu sau khi hoàn tất Phase 2.

- [X] T004 [P] Bổ sung thuộc tính `TurnoverBufferMinutes` (`int`, mặc định `60`, phạm vi `0..240`) vào thực thể `Hotel` và tham số khởi tạo tùy chọn trong `src/BookingHotel.Domain/Hotels/Hotel.cs`.
- [X] T005 [P] Bổ sung thuộc tính `PlannedCheckInDateTime` (`DateTime`) và `PlannedCheckOutDateTime` (`DateTime`) vào thực thể `RoomAssignment` (hỗ trợ constructor tự fallback từ `FromDate.Date + 14:00` và `ToDate.Date + 12:00` khi không truyền rõ) trong `src/BookingHotel.Domain/Bookings/RoomAssignment.cs`.
- [X] T006 Triển khai các hàm nghiệp vụ thuần túy trên `FrontdeskStayDomainService` trong `src/BookingHotel.Domain/Bookings/FrontdeskStayDomainService.cs`: `ResolvePlannedWindow(DateTime fromDate, DateTime toDate, Hotel? hotel)`, `ComputeTurnoverGap(DateTime prevOut, DateTime nextIn, int bufferMinutes)` trả về `(GapMinutes, ShortfallMinutes, TimelineTurnoverStatus)`, `HasDateTimeOverlapWithBuffer(DateTime start, DateTime end, IEnumerable<RoomAssignment> activeAssignments, Guid excludeBookingId, int turnoverBufferMinutes)`, `ResolveRoomAssignmentStatus(int roomsCount, int activeAssignedCount)`, và `ValidateTurnoverBuffer(int bufferMinutes, TimeSpan standardCheckIn, TimeSpan standardCheckOut, bool confirmExceedStandardGap)`.
- [X] T007 Cấu hình Fluent API cho `Hotel.TurnoverBufferMinutes` (`HasDefaultValue(60)`), `RoomAssignment.PlannedCheckInDateTime`, `RoomAssignment.PlannedCheckOutDateTime` và index `IX_AppRoomAssignments_Tenant_Room_Active_PlannedWindow` trên `(TenantId, RoomId, IsActive, PlannedCheckInDateTime, PlannedCheckOutDateTime)` trong `src/BookingHotel.EntityFrameworkCore/EntityFrameworkCore/BookingHotelDbContext.cs`.
- [X] T008 Tạo EF Core Migration `Add_Room_Assignment_Timeline_And_Turnover_Buffer` trong `src/BookingHotel.EntityFrameworkCore/Migrations/`, chèn 2 câu lệnh SQL backfill idempotent (chuẩn hóa `PlannedCheckInDateTime`/`PlannedCheckOutDateTime` theo `AppHotels` cho dữ liệu cũ và chuẩn hóa `RoomAssignmentStatus = 3` cho đơn nhiều phòng gán thiếu), sau đó áp dụng migration lên SQL Server bằng `dotnet ef database update` và chạy `src/BookingHotel.DbMigrator`.
- [X] T009 [P] Bổ sung bộ Domain Unit Tests cho lõi tính toán ngày-giờ/khoảng đệm/trạng thái phân bổ đa phòng (biên `gap == buffer`, `gap < buffer`, trùng trực tiếp, nối tiếp chuẩn `12:00 -> 14:00`, `ResolveRoomAssignmentStatus`, `ValidateTurnoverBuffer` biên `0..240` và vượt khoảng trống chuẩn) trong `test/BookingHotel.Domain.Tests/Bookings/FrontdeskStayDomainServiceTests.cs`.

**Checkpoint**: Nền tảng Domain + DB Migration + Unit Test lõi đạt 100% — sẵn sàng triển khai độc lập các User Stories.

---

## Phase 3: User Story 1 — Lịch Phân Bổ Phòng Dòng Thời Gian (Priority: P1) 🎯 MVP

**Goal**: Cho phép Lễ tân (`/frontdesk/room-timeline`) và Quản lý (`/manager/room-timeline`) quan sát sơ đồ Gantt dòng thời gian nhiều ngày (`7/14/30` ngày) theo từng phòng vật lý, hiển thị Booking nối tiếp cùng phòng, huy hiệu khoảng đệm chuyển giao, lịch đóng phòng `RoomClosure` và danh sách đơn chờ gán phòng (`Confirmed` mặc định + lọc bổ sung `PendingConfirmation`/`PendingPayment`).

**Independent Test**: Mở `/frontdesk/room-timeline` và `/manager/room-timeline`, kiểm tra trục ngày `7/14/30`, bộ lọc Hạng phòng/Tầng/Từ khóa (`<bh-searchable-select>`), toggle `Completed`, khối `RoomClosure`, huy hiệu chuyển giao giữa 2 Booking nối tiếp, và bảng đơn chờ gán phòng.

### Backend cho User Story 1

- [X] T010 [P] [US1] Tạo bộ DTO và Interface cho Timeline (`GetRoomTimelineInputDto` với `[Required]` `HotelId`/`FromDate`/`ToDate` tối đa 31 ngày, `RoomTimelineDto`, `RoomTimelineSummaryDto`, `RoomTimelineRowDto`, `RoomTimelineAssignmentBarDto`, `RoomTimelineClosureBlockDto`, `RoomTimelineTurnoverGapDto`, `RoomTimelineUnassignedBookingDto`, cùng DTO cho US4/US5) trong `src/BookingHotel.Application.Contracts/Frontdesk/FrontdeskRoomTimelineDtos.cs` và `src/BookingHotel.Application.Contracts/Frontdesk/IFrontdeskRoomTimelineAppService.cs`.
- [X] T011 [US1] Triển khai `FrontdeskRoomTimelineAppService.GetTimelineAsync` trong `src/BookingHotel.Application/Frontdesk/FrontdeskRoomTimelineAppService.cs`: kiểm tra `CheckFrontdeskHotelAccessAsync`, nạp phòng/hạng phòng/phân bổ đang hoạt động (+ lịch sử `Completed` qua `ResolveDisplayAssignments` khi `IncludeCompleted` bật)/`RoomClosure`/thanh toán/khách lưu trú, tính `TurnoverGaps` giữa các thanh nối tiếp trên từng phòng, cờ `HasClosureConflict`, danh sách `UnassignedBookings` (`Confirmed` mặc định + tùy chọn `IncludePendingUnassigned`, luôn loại trừ `Cancelled`/`Rejected`/`NoShow`) và cờ `CanEditTurnoverBuffer` dựa trên quyền `BookingHotelPermissions.Hotels.Default`.
- [X] T012 [US1] Tạo REST Controller `FrontdeskRoomTimelineController` (`[Route("api/app/frontdesk/room-timeline")]`, `GET ""` cho `GetTimelineAsync`, cùng khai báo route cho `check-time-conflict` và `turnover-buffer`) trong `src/BookingHotel.HttpApi/Controllers/Frontdesk/FrontdeskRoomTimelineController.cs`.

### Frontend cho User Story 1

- [X] T013 [P] [US1] Tạo strong-typed Angular service `FrontdeskTimelineService` (đầy đủ interfaces khớp DTO Backend cho `getTimeline`, `checkTimeConflict`, `updateTurnoverBuffer` và enum `TimelineTurnoverStatus`) trong `angular/src/app/admin/services/frontdesk/frontdesk-timeline.service.ts`.
- [X] T014 [US1] Xây dựng Standalone Component dùng chung `RoomTimelineComponent` (`OnPush` + Angular Signals + CSS Grid Gantt thuần) trong `angular/src/app/admin/frontdesk/room-timeline/room-timeline.component.ts`, `room-timeline.component.html`, `room-timeline.component.scss`: hỗ trợ `portalMode: 'frontdesk' | 'manager'` (Concept Lễ tân `#99FF99/#808080` vs Concept Quản lý `#FFFFFF/#00FFFF/#000000`), thanh điều hướng ngày (`7/14/30`, Hôm nay, Trước/Sau), bộ lọc `<bh-searchable-select>` (Hạng phòng, Tầng), tìm kiếm từ khóa, toggle `Completed`, thanh Booking định vị chính xác theo giờ kèm cắt gọn rìa trái/phải (`EC-08`), khối `RoomClosure`, huy hiệu khoảng đệm chuyển giao (xanh/đỏ), panel Đơn chờ gán phòng kèm lọc `PendingConfirmation`/`PendingPayment`, và Drawer xem chi tiết thanh Booking.
- [X] T015 [P] [US1] Đăng ký route `/frontdesk/room-timeline` (`data: { portalMode: 'frontdesk' }`) trong `angular/src/app/admin/frontdesk/frontdesk.routes.ts` và thêm mục điều hướng `Menu:FrontdeskRoomTimeline` trong `angular/src/app/admin/frontdesk/receptionist-layout/receptionist-layout.component.ts`.
- [X] T016 [P] [US1] Đăng ký route `/manager/room-timeline` (`data: { portalMode: 'manager' }`) trong `angular/src/app/admin/manager/manager.routes.ts` và thêm mục điều hướng `Menu:ManagerRoomTimeline` trong `angular/src/app/admin/manager/hotel-manager-layout/hotel-manager-layout.component.ts`.
- [X] T017 [P] [US1] Bổ sung cụm nút chuyển chế độ xem nhanh (`Lưới phòng` ↔ `Dòng thời gian`) trên thanh tiêu đề của `angular/src/app/admin/frontdesk/room-rack/room-rack.component.html` và `angular/src/app/admin/frontdesk/room-rack/room-rack.component.ts`.

**Checkpoint**: MVP User Story 1 chạy hoàn chỉnh trên cả Frontdesk và Manager Portal với 100% dữ liệu thực.

---

## Phase 4: User Story 2 — Gán Đa Phòng, Đổi Phòng 1-Đổi-1 & Check-in Đa Phòng (Priority: P1)

**Goal**: Hỗ trợ đầy đủ Booking nhiều phòng (`RoomsCount > 1`): gán từng phần/gỡ bớt (`0..N`) cho đơn chưa Check-in (`Unassigned` / `PartiallyAssigned` / `Assigned`), đổi phòng 1-đổi-1 nguyên tử bảo toàn đủ phòng cho đơn `CheckedIn`, Check-in nguyên tử toàn bộ `N` phòng sạch, và tự động gán đa phòng cho Direct Booking.

**Independent Test**: Tạo đơn `RoomsCount = 2`, gán 1 phòng (`PartiallyAssigned`, chặn Check-in), gán đủ 2 phòng (`Assigned`), Check-in (cả 2 phòng chuyển `Occupied`), rồi đổi riêng phòng thứ 2 sang phòng sạch thứ 3 (phòng thứ 1 vẫn giữ nguyên, ghi Audit Log `ReassignRoom`).

### Backend cho User Story 2

- [X] T018 [P] [US2] Mở rộng DTO trong `src/BookingHotel.Application.Contracts/Frontdesk/FrontdeskReservationDtos.cs` và `IFrontdeskReservationAppService.cs`: thêm `AssignFrontdeskRoomsDto` (`HotelId`, `RoomIds`), `ReassignFrontdeskRoomDto` (`HotelId`, `FromRoomId`, `ToRoomId`, `Reason?` tối đa 500 ký tự), `FrontdeskAssignedRoomItemDto`, bổ sung `AssignedRoomIds`, `AssignedRooms`, `PlannedCheckInDateTime`, `PlannedCheckOutDateTime` vào `FrontdeskReservationListItemDto`/`DetailDto`, bổ sung `OccupancyStatus`, `HousekeepingStatus`, `IsReadyForImmediateCheckIn`, `IsCurrentlyAssignedToThisBooking` vào `FrontdeskAvailableRoomDto`, và bổ sung `List<Guid>? RoomIds` (kèm giữ `Guid? RoomId` tương thích ngược) vào `FrontdeskCheckInDto`.
- [X] T019 [US2] Nâng cấp `FrontdeskReservationAppService` trong `src/BookingHotel.Application/Frontdesk/FrontdeskReservationAppService.cs`:
  - Cập nhật `GetAvailableRoomsAsync(id, hotelId, forCheckIn, excludeRoomId)` phân biệt gán trước tương lai vs Check-in ngay (`FR-015`, `EC-05`) có lọc theo ngày-giờ + `TurnoverBufferMinutes` + `RoomClosure`.
  - Triển khai `AssignRoomsAsync` (đơn chưa Check-in: nhận `0..RoomsCount` phòng không trùng lặp, giữ nguyên các phòng không đổi, cập nhật `Unassigned`/`PartiallyAssigned`/`Assigned`, tính lại `OccupancyStatus` phòng cũ/mới dưới khóa `AcquireRoomTypeAndBookingLockAsync`, ghi `StayOperationAuditLog` loại `AssignRooms = 5`; chặn đơn `CheckedIn` với `BookingHotel:CheckedInBookingMustUseReassign`).
  - Triển khai `ReassignRoomAsync` (đổi 1-đổi-1 `FromRoomId -> ToRoomId` cho đơn chưa Check-in & `CheckedIn`, giữ nguyên mọi phòng khác của Booking, bắt buộc phòng đích sạch nếu `CheckedIn`, tính lại `OccupancyStatus` phòng cũ/mới dưới khóa `AcquireRoomTypeAndBookingLockAsync`, ghi `StayOperationAuditLog` loại `ReassignRoom = 6`).
  - Nâng cấp `CheckInAsync` kiểm tra đủ `RoomsCount` phòng sạch/sẵn sàng và không xung đột ngày-giờ/buffer/`RoomClosure`, chuyển toàn bộ `N` phòng sang `RoomOccupancyStatus.Occupied` trong cùng 1 transaction nguyên tử; giữ tương thích ngược `AssignRoomAsync`.
- [X] T020 [US2] Khai báo endpoint `POST /{id}/assign-rooms`, `POST /{id}/reassign-room` và tham số `forCheckIn`/`excludeRoomId` trên `GET /{id}/available-rooms` trong `src/BookingHotel.HttpApi/Controllers/Frontdesk/FrontdeskReservationController.cs`.
- [X] T021 [P] [US2] Nâng cấp `ManagerBookingAppService.CreateDirectBookingAsync` trong `src/BookingHotel.Application/Manager/Bookings/ManagerBookingAppService.cs` để tự động gán tối đa `NumberOfRooms` phòng khả dụng không xung đột khung ngày-giờ + `TurnoverBufferMinutes` + `RoomClosure` dưới khóa `AcquireRoomTypeAndBookingLockAsync`, lưu đầy đủ `PlannedCheckInDateTime`/`PlannedCheckOutDateTime` và đặt đúng trạng thái `Assigned` / `PartiallyAssigned` / `Unassigned`.

### Frontend cho User Story 2

- [X] T022 [P] [US2] Mở rộng `angular/src/app/admin/services/frontdesk/frontdesk.service.ts` và `angular/src/app/admin/services/manager/manager-booking.service.ts`: thêm `RoomAssignmentStatus.PartiallyAssigned = 3`, các kiểu `FrontdeskAssignedRoomItemDto`, phương thức `assignRooms`, `reassignRoom`, tham số `forCheckIn`/`excludeRoomId` trên `getAvailableRooms`, và `roomIds` trên `checkIn`.
- [X] T023 [US2] Xây dựng component dùng chung `FrontdeskMultiRoomAssignModalComponent` trong `angular/src/app/admin/frontdesk/components/frontdesk-multi-room-assign-modal/` (`.ts`, `.html`, `.scss`) hỗ trợ 2 chế độ: (a) **Gán đa phòng (`assign-rooms`)** hiển thị tiến độ `x / RoomsCount` và cho chọn/bỏ chọn nhiều phòng khả dụng (hiện badge sạch/đang dọn) cho đơn chưa Check-in; (b) **Đổi phòng 1-đổi-1 (`reassign-room`)** chọn phòng đích `<bh-searchable-select>` + nhập lý do tùy chọn cho cả đơn chưa Check-in và `CheckedIn`.
- [X] T024 [US2] Tích hợp `FrontdeskMultiRoomAssignModalComponent` vào `RoomTimelineComponent` (gán từ panel Đơn chờ gán phòng, đổi phòng từ Drawer thanh Booking) trong `angular/src/app/admin/frontdesk/room-timeline/room-timeline.component.ts` & `.html`.
- [X] T025 [US2] Tích hợp `FrontdeskMultiRoomAssignModalComponent` và hiển thị badge tiến độ `x/N` + trạng thái `PartiallyAssigned` + danh sách phòng với nút đổi riêng từng phòng vào `angular/src/app/admin/frontdesk/reservations/frontdesk-reservations.component.ts` & `.html` và bảng danh sách Booking quản lý `angular/src/app/admin/manager/bookings/booking-list/booking-list.component.html` & `.ts`.
- [X] T026 [US2] Nâng cấp luồng Check-in đa phòng (`RoomsCount > 1`) trong `angular/src/app/admin/frontdesk/check-in-out/frontdesk-check-in-out.component.ts` & `.html`: cho chọn đủ `RoomsCount` phòng sạch khả dụng (tự điền sẵn các phòng đã gán sạch), hiển thị cảnh báo phòng chưa sạch (`EC-06`) và gửi `roomIds` khi xác nhận Check-in.

**Checkpoint**: Toàn bộ luồng Booking nhiều phòng (Gán từng phần, Gán đủ, Đổi 1-đổi-1 khi đang ở, Check-in đa phòng, Direct Booking đa phòng) hoạt động khép kín.

---

## Phase 5: User Story 3 — Đồng Bộ Khung Ngày-Giờ, Nối Tiếp & Kiểm Thử Chống Trùng Lịch (Priority: P1)

**Goal**: Bảo đảm mọi luồng thay đổi thời gian lưu trú hoặc hủy đơn (`ExtendStay` RM-017, `Cancel`, `Reject`, `MarkNoShow`, `CheckOut`) đều đồng bộ khung ngày-giờ + khoảng đệm chuyển giao và được phủ kiểm thử đơn vị toàn diện.

**Independent Test**: Gia hạn Booking `CheckedIn` qua RM-017 bị chặn nếu xâm phạm `TurnoverBufferMinutes` của Booking kế tiếp và cập nhật `PlannedCheckOutDateTime` khi thành công; Hủy/No-Show giải phóng ngay thanh trên Timeline; toàn bộ unit test chống trùng lịch/buffer đạt 100% PASS.

- [X] T027 [US3] Cập nhật `BookingStayExtensionDomainService.cs` (`src/BookingHotel.Domain/Bookings/BookingStayExtensionDomainService.cs`) và `FrontdeskReservationAppService.ExtendStayAsync` / `PreviewExtendStayAsync` (`src/BookingHotel.Application/Frontdesk/FrontdeskReservationAppService.cs`) để kiểm tra xung đột với Booking kế tiếp có tính `TurnoverBufferMinutes` theo `PlannedCheckInDateTime`/`PlannedCheckOutDateTime`, đồng thời cập nhật đồng bộ `assign.PlannedCheckOutDateTime = newCheckOutDate.Date.Add(hotel.StandardCheckOutTime)` trên mọi `RoomAssignment` khi gia hạn thành công.
- [X] T028 [US3] Rà soát và đồng bộ cập nhật giải phóng `RoomAssignment` & `RecalculateRoomOccupancyStatusAsync` trong `CancelAsync`, `CheckOutAsync` (`src/BookingHotel.Application/Frontdesk/FrontdeskReservationAppService.cs`) và `RejectAsync`, `MarkNoShowAsync` (`src/BookingHotel.Application/Manager/Bookings/ManagerBookingAppService.cs`) để bảo đảm mọi thao tác hủy/No-Show/Check-out giải phóng đồng loạt nhiều phòng và cập nhật Timeline tức thời.
- [X] T029 [P] [US3] Mở rộng bộ Unit Tests trong `test/BookingHotel.Domain.Tests/Bookings/FrontdeskStayDomainServiceTests.cs` và `test/BookingHotel.Domain.Tests/Bookings/BookingStayExtensionDomainServiceTests.cs` kiểm chứng các kịch bản: nối tiếp cùng ngày hợp lệ, nối tiếp thiếu buffer, trùng lặp trực tiếp, chồng lấn `RoomClosure`, gia hạn xâm phạm buffer Booking kế tiếp, và giải phóng đa phòng khi hoàn tất.

**Checkpoint**: Mọi luồng thay đổi Booking giữ tính nhất quán tuyệt đối ở mức ngày + giờ + khoảng đệm.

---

## Phase 6: User Story 4 — Mô Phỏng Xung Đột Khung Giờ & Điều Phối Booking Kế Tiếp (Priority: P2)

**Goal**: Cung cấp công cụ mô phỏng kiểm tra xung đột khung giờ (tiền đề xử lý Late Check-out khi phòng đã có Booking kế tiếp) trả về chi tiết Booking xung đột, số phút thiếu hụt khoảng đệm, lịch bảo trì trùng và danh sách phòng trống cùng hạng kèm nút chuyển phòng nhanh cho Booking kế tiếp.

**Independent Test**: Trên phòng có Booking A (`12:00`) và Booking B nối tiếp (`14:00`), mở mô phỏng trả muộn `13:30` cho A → hiển thị xung đột Booking B + gợi ý phòng `202` → bấm chuyển Booking B sang `202` → kiểm tra lại báo không còn xung đột và Booking A không bị sửa dữ liệu gốc.

- [X] T030 [US4] Triển khai `FrontdeskRoomTimelineAppService.CheckTimeConflictAsync` (`POST /api/app/frontdesk/room-timeline/check-time-conflict`) trong `src/BookingHotel.Application/Frontdesk/FrontdeskRoomTimelineAppService.cs`: chỉ đọc/mô phỏng (không ghi DB), kiểm tra mọi phòng đang gán (hoặc 1 `RoomId` chỉ định) của Booking với `ProposedCheckInDateTime`/`ProposedCheckOutDateTime`, phát hiện Booking trước/sau/chồng lấn kèm `GapMinutes`/`ShortfallMinutes`/`TurnoverStatus`, kiểm tra `RoomClosure`, và truy vấn danh sách `SuggestedAlternativeRooms` (phòng trống cùng hạng cho toàn bộ kỳ lưu trú của Booking xung đột).
- [X] T031 [US4] Kết nối route `POST check-time-conflict` trong `src/BookingHotel.HttpApi/Controllers/Frontdesk/FrontdeskRoomTimelineController.cs` (đảm bảo validation đầu vào `[Required]` và `ProposedCheckOutDateTime > ProposedCheckInDateTime`).
- [X] T032 [US4] Xây dựng modal `FrontdeskTimeConflictModalComponent` trong `angular/src/app/admin/frontdesk/components/frontdesk-time-conflict-modal/` (`.ts`, `.html`, `.scss`): chọn ngày/giờ trả hoặc nhận thử nghiệm (các mốc nhanh +1h, +2h, +3h, +6h và bộ chọn giờ tùy chỉnh), hiển thị kết quả mô phỏng rõ ràng (`CanAccommodate`, danh sách Booking xung đột kèm số phút thiếu hụt, lịch đóng phòng trùng, các phòng trống gợi ý cùng hạng và nút "Chuyển phòng đơn này" gọi sự kiện điều phối cho Booking xung đột).
- [X] T033 [US4] Tích hợp `FrontdeskTimeConflictModalComponent` vào Drawer chi tiết thanh Booking trong `angular/src/app/admin/frontdesk/room-timeline/room-timeline.component.ts` & `.html`: khi Lễ tân nhấn chuyển phòng cho Booking kế tiếp bị xung đột, mở ngay `FrontdeskMultiRoomAssignModalComponent` ở chế độ `reassign-room` cho Booking kế tiếp và tự động làm mới Timeline + kết quả mô phỏng sau khi đổi xong.

**Checkpoint**: Kịch bản phát hiện & điều phối xung đột Booking kế tiếp hoàn chỉnh end-to-end mà không tự động sửa ngầm phòng của khách khác.

---

## Phase 7: User Story 5 — Cấu Hình Thời Gian Đệm Chuyển Giao (`TurnoverBufferMinutes`) (Priority: P2)

**Goal**: Cho phép Hotel Manager (và Tenant Admin) cấu hình `TurnoverBufferMinutes` (`0–240` phút) trực tiếp từ thanh công cụ `/manager/room-timeline` và đồng bộ 2 chiều với `/manager/hotel-profile`, kèm cảnh báo & xác nhận khi vượt quá khoảng trống tiêu chuẩn (`EC-02`); Receptionist chỉ xem và bị chặn 403 nếu gọi API trực tiếp.

**Independent Test**: Hotel Manager nhập `150 phút` (> 120 phút tiêu chuẩn) → hiện cảnh báo yêu cầu xác nhận → lưu thành công → kiểm tra `/manager/hotel-profile` đồng bộ `150` và thanh nối tiếp trên Timeline hiện cảnh báo thiếu buffer; Receptionist không thấy nút sửa và gọi trực tiếp API nhận 403.

- [X] T034 [US5] Triển khai `FrontdeskRoomTimelineAppService.UpdateTurnoverBufferAsync` (`PUT /api/app/frontdesk/room-timeline/turnover-buffer`, gắn `[Authorize(BookingHotelPermissions.Hotels.Default)]`) trong `src/BookingHotel.Application/Frontdesk/FrontdeskRoomTimelineAppService.cs` và kết nối trong `FrontdeskRoomTimelineController.cs`: kiểm tra `0..240`, yêu cầu `ConfirmExceedStandardGap == true` nếu lớn hơn `StandardCheckInTime - StandardCheckOutTime`, lưu vào `Hotel.TurnoverBufferMinutes`.
- [X] T035 [P] [US5] Đồng bộ trường `TurnoverBufferMinutes` (`int`, `[Range(0, 240)]`) trong `src/BookingHotel.Application.Contracts/Manager/Hotels/ManagerHotelProfileDtos.cs` và `src/BookingHotel.Application/Manager/Hotels/ManagerHotelProfileAppService.cs` (cả `GetAsync` và `UpdateAsync`).
- [X] T036 [US5] Bổ sung hộp thoại/popover cấu hình `TurnoverBufferMinutes` trên thanh công cụ `RoomTimelineComponent` (`angular/src/app/admin/frontdesk/room-timeline/room-timeline.component.ts` & `.html`, chỉ hiển thị khi `canEditTurnoverBuffer` và `portalMode === 'manager'`), hiển thị cảnh báo trực quan + hộp xác nhận khi giá trị vượt khoảng trống tiêu chuẩn (`EC-02`) và tự tải lại Timeline sau khi lưu.
- [X] T037 [P] [US5] Bổ sung ô nhập `TurnoverBufferMinutes` (`0–240` phút, kèm cảnh báo khi vượt khoảng trống `checkInTime - checkOutTime`) đồng bộ với dịch vụ hồ sơ khách sạn trong `angular/src/app/admin/services/manager/manager-hotel-profile.service.ts`, `angular/src/app/admin/manager/hotel-profile/hotel-profile.component.ts` và `hotel-profile.component.html`.

**Checkpoint**: Cấu hình `TurnoverBufferMinutes` hoạt động đồng bộ hai chiều, đúng phân quyền và cập nhật tức thời lên mọi chỉ báo Timeline.

---

## Phase 8: Polish, Kiểm Chứng Toàn Diện & Cập Nhật Roadmap

**Purpose**: Kiểm tra chất lượng cuối cùng theo Hiến pháp dự án và cập nhật trạng thái hoàn thành.

- [X] T038 Chạy toàn bộ bộ kiểm thử `BookingHotel.Domain.Tests` (`dotnet test test/BookingHotel.Domain.Tests/BookingHotel.Domain.Tests.csproj --no-build`) và xác nhận **100% PASS** (0 fail, 0 skip).
- [X] T039 [P] Build Backend `BookingHotel.HttpApi.Host` (`dotnet build src/BookingHotel.HttpApi.Host/BookingHotel.HttpApi.Host.csproj --no-restore -m:1 -nr:false`) xác nhận **0 Errors**, và chạy `.\node_modules\.bin\ngc -p tsconfig.app.json --noEmit` tại `angular/` xác nhận **0 Errors**.
- [X] T040 Rà soát Zero Fixed Text & `<bh-searchable-select>` trên toàn bộ file mới/chỉnh sửa của `RM-018` (đảm bảo không sót chuỗi tiếng Việt/Anh cứng và không dùng `<select>` gốc), đồng thời khởi động lại `BookingHotel.HttpApi.Host` xác nhận `/health-status` trả `200 OK`.
- [X] T041 Cập nhật trạng thái `RM-018` thành `xong` kèm tổng kết kết quả kiểm chứng trong `../docs/roadmap.md`.

---

## Dependencies & Execution Order

### Phase Dependencies
- **Phase 1 (Setup)**: Không phụ thuộc — bắt đầu ngay.
- **Phase 2 (Foundational)**: Phụ thuộc Phase 1 (`T001`) — **CHẶN** toàn bộ Phase 3–7 cho tới khi Migration & Domain Engine hoàn tất.
- **Phase 3 (US1 — Timeline)**, **Phase 4 (US2 — Multi-Room)**, **Phase 5 (US3 — Sync & Tests)**: Đều là P1, phụ thuộc Phase 2; sau Phase 2 có thể triển khai tuần tự **US1 → US2 → US3** (hoặc song song Backend US1 & US2).
- **Phase 6 (US4 — Conflict Check)**: Phụ thuộc US1 (`FrontdeskRoomTimelineAppService` + `RoomTimelineComponent`) và US2 (`FrontdeskMultiRoomAssignModalComponent` ở chế độ `reassign-room`).
- **Phase 7 (US5 — Turnover Buffer Config)**: Phụ thuộc Phase 2 và US1 (`RoomTimelineComponent` toolbar).
- **Phase 8 (Polish)**: Phụ thuộc hoàn tất toàn bộ Phase 3–7.

### Parallel Opportunities
- **Phase 1**: `T002` (VI/EN JSON) và `T003` (`fallback-localizations.ts`) chạy song song sau `T001`.
- **Phase 2**: `T004` (`Hotel.cs`) và `T005` (`RoomAssignment.cs`) chạy song song; `T009` (Unit Tests) viết song song với `T007`/`T008`.
- **Phase 3 (US1)**: `T010` (Contracts) và `T013` (Angular service) song song; `T015`, `T016`, `T017` (routes, menus, Room Rack toggle) chạy song song sau `T014`.
- **Phase 4 (US2)**: `T018` (Frontdesk DTOs), `T021` (Manager DirectBooking), `T022` (Angular service) song song.
- **Phase 7 (US5)**: `T035` (ManagerHotelProfile BE) và `T037` (HotelProfile FE) chạy song song với `T034`/`T036`.

---

## Implementation Strategy

### MVP First (Phase 1 → Phase 3)
1. Hoàn tất Phase 1 (Enums + i18n) và Phase 2 (Entities + Domain Engine + EF Core Migration + Unit Tests).
2. Hoàn tất Phase 3 (User Story 1 — Room Assignment Timeline cho cả Frontdesk và Manager).
3. Kiểm chứng hiển thị Gantt Timeline 7/14/30 ngày, Booking nối tiếp, `RoomClosure`, huy hiệu khoảng đệm và đơn chờ gán phòng.

### Incremental Delivery (Phase 4 → Phase 8)
4. Bổ sung Phase 4 (US2 — Gán đa phòng, Đổi 1-đổi-1, Check-in đa phòng, Direct Booking đa phòng).
5. Bổ sung Phase 5 (US3 — Đồng bộ Extend Stay RM-017 / Hủy / No-Show + mở rộng Unit Tests).
6. Bổ sung Phase 6 (US4 — Mô phỏng xung đột khung giờ & điều phối chuyển phòng Booking kế tiếp).
7. Bổ sung Phase 7 (US5 — Cấu hình `TurnoverBufferMinutes` trên Timeline & đồng bộ Hồ sơ khách sạn).
8. Chạy Phase 8 (Toàn bộ Unit Tests, Backend build, Angular `ngc --noEmit`, khởi động lại BE & chốt Roadmap).

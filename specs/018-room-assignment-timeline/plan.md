# Implementation Plan: Lịch Phân Bổ Phòng Dòng Thời Gian & Gán Đa Phòng (RM-018)

**Branch**: `018-room-assignment-timeline` | **Date**: 2026-11-30 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `/specs/018-room-assignment-timeline/spec.md` (đã hoàn tất `/speckit.clarify` ngày 2026-11-30 với 5 quyết định chốt).

---

## Summary

`RM-018` xây dựng **Lịch phân bổ phòng dòng thời gian (Room Assignment Timeline)** dùng chung cho cả **Receptionist** (`/frontdesk/room-timeline`) và **Hotel Manager** (`/manager/room-timeline`), đồng thời nâng cấp lõi phân bổ phòng sang kiểm soát theo **khung ngày + giờ kèm khoảng đệm chuyển giao (`TurnoverBufferMinutes`)** và hoàn thiện toàn diện nghiệp vụ **Booking nhiều phòng (`RoomsCount > 1`)**:

1. **Domain & Data Layer**: Bổ sung `Hotel.TurnoverBufferMinutes` (mặc định 60 phút, 0–240), `RoomAssignment.PlannedCheckInDateTime` / `PlannedCheckOutDateTime` (có SQL backfill cho dữ liệu cũ), trạng thái `RoomAssignmentStatus.PartiallyAssigned = 3`, loại Audit Log `AssignRooms = 5` & `ReassignRoom = 6`, và các hàm nghiệp vụ thuần túy trên `FrontdeskStayDomainService` kiểm tra trùng lịch theo ngày-giờ + khoảng đệm chuyển giao.
2. **Application & HttpApi Layer**:
   - Thêm `FrontdeskRoomTimelineAppService` / `FrontdeskRoomTimelineController` phục vụ tải dữ liệu Gantt Timeline, mô phỏng kiểm tra xung đột khung giờ với Booking kế tiếp (kèm gợi ý phòng trống thay thế), và cập nhật `TurnoverBufferMinutes` (giới hạn quyền `Hotels.Default` cho Hotel Manager / Tenant Admin).
   - Nâng cấp `FrontdeskReservationAppService` (`AssignRoomsAsync` linh hoạt `0..N` trước Check-in, `ReassignRoomAsync` 1-đổi-1 bảo toàn đủ phòng cho `CheckedIn`, `CheckInAsync` nguyên tử cho nhiều phòng, `GetAvailableRoomsAsync` phân biệt gán trước vs Check-in, cập nhật `PlannedCheckOutDateTime` trong `ExtendStayAsync`) dưới khóa đồng thời `IStayInventoryLockProvider`, cùng tự động gán đa phòng trong `ManagerBookingAppService.CreateDirectBookingAsync` và đồng bộ `TurnoverBufferMinutes` trong `ManagerHotelProfileAppService`.
3. **Angular Frontend**: Xây dựng `RoomTimelineComponent` (CSS Grid Gantt thuần + Angular Signals + `OnPush`, không thư viện ngoài) cùng 2 modal dùng chung (`FrontdeskMultiRoomAssignModalComponent`, `FrontdeskTimeConflictModalComponent`), tích hợp đầy đủ vào Frontdesk (`/frontdesk/room-timeline` + chuyển tab nhanh từ Room Rack) và Manager (`/manager/room-timeline` + đồng bộ `/manager/hotel-profile`), đồng bộ hiển thị đa phòng & trạng thái `PartiallyAssigned` trên các màn hình Reservation/Check-in-out/Manager Bookings, toàn bộ dùng `<bh-searchable-select>` và song ngữ Việt – Anh.

---

## Technical Context

**Language/Version**: C# / .NET 10 (Backend), TypeScript 5 / Angular 21 (Frontend)  
**Primary Dependencies**: ABP Framework 10.7+, EF Core 10 (SQL Server), Angular Standalone Components + Signals + `@abp/ng.core`  
**Storage**: SQL Server (`BookingHotel` DB via EF Core Code-First Migrations)  
**Testing**: xUnit + Shouldly (`BookingHotel.Domain.Tests`), Angular strict compiler (`ngc -p tsconfig.app.json --noEmit`)  
**Target Platform**: Web Application (Desktop & Tablet Frontdesk/Manager Portals)  
**Project Type**: Full-stack multi-tenant SaaS Web Application (DDD layered ABP backend + Angular SPA)  
**Performance Goals**: Tải Timeline 14 ngày cho tối đa 100 phòng < 2 giây (`SC-001`); thao tác gán/đổi phòng < 500ms; render Timeline mượt 60fps bằng CSS Grid + `OnPush`  
**Constraints**: Zero double-booking under concurrency (`StayInventoryLockProvider` + DB transaction); Zero Fixed Text (100% i18n VI/EN); Zero Mock Data; Strict Role-based UI Concepts (`#99FF99/#808080` Frontdesk vs `#000000/#00FFFF/#FFFFFF` Manager); `<bh-searchable-select>` thay cho `<select>` gốc  
**Scale/Scope**: 1 EF Core Migration, 3 Application Services mở rộng + 1 Application Service/Controller mới, 1 màn hình Timeline dùng chung 2 Portal + 2 Modal mới + cập nhật 5 màn hình liên quan

---

## Constitution Check

*GATE: Đánh giá tuân thủ 11 nguyên tắc Hiến pháp BookingHotel (v1.6.0) — Pre-Design & Post-Design.*

| Nguyên tắc | Pre-Design | Post-Design | Ghi chú kiểm chứng |
| --- | :---: | :---: | --- |
| I. Kiến trúc DDD & ABP phân lớp | ✅ PASS | ✅ PASS | Quy tắc trùng lịch/buffer/đa phòng đặt tại `BookingHotel.Domain` (`FrontdeskStayDomainService`), DTO/Interface tại `Application.Contracts`, điều phối tại `Application`, Migration tại `EntityFrameworkCore`, REST tại `HttpApi`. |
| II. Contract-First & Bảo mật mặc định | ✅ PASS | ✅ PASS | Toàn bộ DTO có DataAnnotations (`[Required]`, `[Range(0, 240)]`, `[StringLength]`); mọi endpoint gắn `[Authorize(...)]` + `CheckFrontdeskHotelAccessAsync(hotelId)` theo `UserHotelAssignment`. |
| III. EF Core Migrations (không sửa DB tay) | ✅ PASS | ✅ PASS | 1 migration duy nhất `Add_Room_Assignment_Timeline_And_Turnover_Buffer` với cấu hình Fluent API trong `BookingHotelDbContext` và SQL backfill idempotent; áp dụng qua `dotnet ef` / `DbMigrator`. |
| IV. Chuẩn hóa Angular & Thin Presentation | ✅ PASS | ✅ PASS | Standalone + Strict TS + Signals + `OnPush`; mọi tính toán xung đột, khoảng đệm và chuyển trạng thái `PartiallyAssigned`/`Assigned` thực hiện tại Backend. |
| V. Đa ngôn ngữ (Zero Fixed Text) & Unit Test | ✅ PASS | ✅ PASS | Toàn bộ key UI & mã lỗi khai báo đủ 3 nơi (`vi.json`, `en.json`, `fallback-localizations.ts`); bổ sung bộ Unit Test đầy đủ trong `FrontdeskStayDomainServiceTests`. |
| VI. Backend-Authoritative | ✅ PASS | ✅ PASS | Client chỉ gửi `HotelId`, `BookingId`, `RoomIds`/`FromRoomId`/`ToRoomId`, giờ thử nghiệm; Backend tự đối chiếu lịch, buffer, trạng thái phòng và thực thi trong Transaction + Lock. |
| VII. Role-Based UI/UX Concepts | ✅ PASS | ✅ PASS | `RoomTimelineComponent` tách rõ class theo `portalMode`: Frontdesk dùng `#99FF99` & `#808080`; Manager dùng nền `#FFFFFF`, Sidebar `#000000` & nhấn `#00FFFF`. |
| VIII. Brand Naming (`Booking Hotel`) | ✅ PASS | ✅ PASS | Không ảnh hưởng logo; giữ đúng quy ước `Booking Hotel` có dấu cách nếu xuất hiện trong thông báo. |
| IX. Auth & Session Security | ✅ PASS | ✅ PASS | Không thay đổi luồng đăng nhập; tôn trọng toàn bộ Guards (`receptionistGuard`, `hotelManagerGuard`, `firstLoginPasswordChangeGuard`). |
| X. Zero Mock Data | ✅ PASS | ✅ PASS | 100% dữ liệu Timeline, phòng trống, xung đột và đơn chờ gán phòng truy xuất từ SQL Server; dùng `bh-empty-state` khi danh sách rỗng. |
| XI. Required Field UI Standard (`*` đỏ, không in đậm) | ✅ PASS | ✅ PASS | Toàn bộ trường bắt buộc trong modal gán phòng, đổi phòng, cấu hình buffer và mô phỏng khung giờ dùng `<span class="text-danger">*</span>` không in đậm nhãn. |

**Kết quả Gate**: **11/11 PASS** — Không có vi phạm Hiến pháp.

---

## Project Structure

### Documentation (this feature)

```text
BookingHotel/specs/018-room-assignment-timeline/
├── spec.md                                     # Đặc tả đã clarify (RM-018)
├── plan.md                                     # Kế hoạch kiến trúc này
├── research.md                                 # Quyết định kiến trúc R1–R8
├── data-model.md                               # Lược đồ thực thể, enum, backfill & bất biến
├── quickstart.md                               # Hướng dẫn kiểm thử build & UAT End-to-End
├── contracts/
│   └── room-assignment-timeline-api.md         # Hợp đồng REST API, mã lỗi & UI routes
├── checklists/
│   └── requirements.md                         # Checklist chất lượng đặc tả (14/14 PASS)
└── tasks.md                                    # Sinh ở bước /speckit.tasks
```

### Source Code (repository root: `BookingHotel/`)

```text
src/
├── BookingHotel.Domain.Shared/
│   ├── Bookings/
│   │   └── BookingEnums.cs                     # + RoomAssignmentStatus.PartiallyAssigned, StayOperationAuditActionType.AssignRooms/ReassignRoom, TimelineTurnoverStatus
│   └── Localization/BookingHotel/
│       ├── vi.json                             # + Toàn bộ key RM-018 tiếng Việt
│       └── en.json                             # + Toàn bộ key RM-018 tiếng Anh
├── BookingHotel.Domain/
│   ├── Hotels/
│   │   └── Hotel.cs                            # + TurnoverBufferMinutes (default 60)
│   └── Bookings/
│       ├── RoomAssignment.cs                   # + PlannedCheckInDateTime, PlannedCheckOutDateTime
│       ├── FrontdeskStayDomainService.cs       # + ResolvePlannedWindow, ComputeTurnoverGap, HasDateTimeOverlapWithBuffer, ResolveAssignmentStatus, ValidateTurnoverBuffer
│       └── BookingStayExtensionDomainService.cs# Cập nhật đồng bộ kiểm tra xung đột kèm buffer
├── BookingHotel.Application.Contracts/
│   ├── Frontdesk/
│   │   ├── FrontdeskReservationDtos.cs         # + AssignFrontdeskRoomsDto, ReassignFrontdeskRoomDto, AssignedRoomIds/AssignedRooms, nâng cấp FrontdeskAvailableRoomDto & FrontdeskCheckInDto
│   │   ├── IFrontdeskReservationAppService.cs  # + AssignRoomsAsync, ReassignRoomAsync, nâng cấp GetAvailableRoomsAsync
│   │   ├── FrontdeskRoomTimelineDtos.cs        # [MỚI] DTO cho Timeline, CheckTimeConflict & TurnoverBuffer
│   │   └── IFrontdeskRoomTimelineAppService.cs # [MỚI] Interface dịch vụ Timeline
│   └── Manager/Hotels/
│       └── ManagerHotelProfileDtos.cs          # + TurnoverBufferMinutes đồng bộ cấu hình chi nhánh
├── BookingHotel.Application/
│   ├── Frontdesk/
│   │   ├── FrontdeskRoomTimelineAppService.cs  # [MỚI] Truy vấn Timeline, tính TurnoverGaps, mô phỏng CheckTimeConflict, cập nhật TurnoverBuffer
│   │   └── FrontdeskReservationAppService.cs   # Nâng cấp AssignRoomsAsync, ReassignRoomAsync, CheckInAsync đa phòng, GetAvailableRoomsAsync (pre-assign vs check-in), ExtendStayAsync cập nhật PlannedCheckOutDateTime, AuditLog
│   └── Manager/
│       ├── Bookings/ManagerBookingAppService.cs# Nâng cấp CreateDirectBookingAsync tự gán đủ NumberOfRooms + PlannedCheckIn/OutDateTime
│       └── Hotels/ManagerHotelProfileAppService.cs # Đồng bộ đọc/ghi TurnoverBufferMinutes
├── BookingHotel.EntityFrameworkCore/
│   ├── EntityFrameworkCore/BookingHotelDbContext.cs # Cấu hình cột mới & index IX_AppRoomAssignments_Tenant_Room_Active_PlannedWindow
│   └── Migrations/
│       └── *_Add_Room_Assignment_Timeline_And_Turnover_Buffer.cs # [MỚI] Migration + SQL backfill
└── BookingHotel.HttpApi/
    └── Controllers/Frontdesk/
        ├── FrontdeskRoomTimelineController.cs  # [MỚI] GET /room-timeline, POST /check-time-conflict, PUT /turnover-buffer
        └── FrontdeskReservationController.cs   # + POST /{id}/assign-rooms, POST /{id}/reassign-room, nâng cấp GET /{id}/available-rooms

test/
└── BookingHotel.Domain.Tests/
    └── Bookings/
        └── FrontdeskStayDomainServiceTests.cs  # + Unit tests ngày-giờ/buffer/nối tiếp/trùng lặp/đa phòng/PartiallyAssigned

angular/src/app/
├── shared/localization/
│   └── fallback-localizations.ts               # + Đồng bộ toàn bộ key RM-018 VI/EN
└── admin/
    ├── services/
    │   ├── frontdesk/
    │   │   ├── frontdesk-timeline.service.ts   # [MỚI] Typed HTTP client cho Room Timeline, CheckTimeConflict, TurnoverBuffer
    │   │   └── frontdesk.service.ts            # Mở rộng assignRooms, reassignRoom, getAvailableRooms(forCheckIn), checkIn(roomIds), enum RoomAssignmentStatus.PartiallyAssigned
    │   └── manager/
    │       └── manager-hotel-profile.service.ts# + turnoverBufferMinutes
    ├── frontdesk/
    │   ├── frontdesk.routes.ts                 # + route 'room-timeline' (portalMode: 'frontdesk')
    │   ├── receptionist-layout/receptionist-layout.component.ts # + Menu item Dòng thời gian phòng
    │   ├── room-timeline/                      # [MỚI] Màn hình Gantt Timeline dùng chung Frontdesk & Manager
    │   │   ├── room-timeline.component.ts
    │   │   ├── room-timeline.component.html
    │   │   └── room-timeline.component.scss
    │   ├── components/
    │   │   ├── frontdesk-multi-room-assign-modal/ # [MỚI] Modal gán đa phòng (0..N) & đổi phòng 1-đổi-1
    │   │   └── frontdesk-time-conflict-modal/     # [MỚI] Modal mô phỏng xung đột khung giờ + gợi ý chuyển phòng Booking kế tiếp
    │   ├── room-rack/                          # + Nút chuyển nhanh sang Timeline
    │   ├── reservations/                       # Tích hợp modal gán đa phòng/đổi phòng & hiển thị tiến độ `x/N` + PartiallyAssigned
    │   └── check-in-out/                       # Hỗ trợ chọn đủ `RoomsCount` phòng sạch khi Check-in đa phòng
    └── manager/
        ├── manager.routes.ts                   # + route 'room-timeline' (portalMode: 'manager')
        ├── hotel-manager-layout/hotel-manager-layout.component.ts # + Menu item Lịch phân bổ phòng
        ├── bookings/booking-list/              # Hiển thị badge `PartiallyAssigned` & số phòng đầy đủ
        └── hotel-profile/                      # Bổ sung trường TurnoverBufferMinutes đồng bộ
```

**Structure Decision**: Giữ nguyên cấu trúc DDD phân lớp của ABP Framework (`Domain.Shared` → `Domain` → `Application.Contracts` → `Application` → `EntityFrameworkCore` → `HttpApi`) và kiến trúc Standalone Feature Components trên Angular. Tái sử dụng duy nhất 1 `RoomTimelineComponent` cho cả `/frontdesk/room-timeline` và `/manager/room-timeline` thông qua `route.data['portalMode']` để không trùng lặp logic Gantt phức tạp mà vẫn tách biệt hoàn toàn giao diện theo Concept từng vai trò.

---

## Complexity Tracking

> Không có vi phạm Hiến pháp cần giải trình. Toàn bộ giải pháp tái sử dụng hạ tầng khóa đồng thời (`IStayInventoryLockProvider`), `StayOperationAuditLog`, `HotelTimeZoneHelper`, và `<bh-searchable-select>` sẵn có của dự án.

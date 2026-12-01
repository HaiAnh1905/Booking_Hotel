# Kế hoạch Triển khai (Implementation Plan): Đặt Thêm Phòng Trong Thời Gian Đang Lưu Trú (RM-021)

**Branch:** `021-add-room-in-house-stay` | **Date:** 2026-12-01 | **Spec:** [spec.md](spec.md)  
**Input:** Feature specification `specs/021-add-room-in-house-stay/spec.md` (Clarified — 4/4 Q&A resolved)

---

## Summary

Cho phép nhân viên Lễ tân đặt thêm `1..10` phòng cho khách hàng đang lưu trú (`CheckedIn`) trực tiếp từ Cổng Lễ tân (Danh sách đặt phòng, Sơ đồ buồng phòng, Lịch phân bổ phòng) với kiểm tra tồn kho + phòng vật lý sạch + báo giá động 100% tại máy chủ (`RM-011`, không áp dụng phụ thu Early Check-in `RM-019`). Hệ thống tự động chọn **Gộp vào đơn gốc (`SameBookingMerge`)** khi cùng hạng phòng, cùng ngày nhận (`== hôm nay`), cùng ngày trả và cùng gói giá; mọi trường hợp khác tự động tạo **Đơn liên kết (`LinkedBooking`)** gắn `ParentBookingId`, kế thừa `GuestId` để đồng bộ lên `/my-bookings`, lưu lịch sử `BookingRoomAddition`, ghi `StayOperationAuditLog`, và hiển thị banner nhắc nhở không chặn trên hộp thoại Check-out khi nhóm còn đơn liên kết đang ở hoặc còn công nợ.

---

## Technical Context

- **Language/Version:** Backend C# / .NET 10 (ABP Framework 10.x); Frontend TypeScript / Angular 19+ (Standalone Components, Signals)
- **Primary Dependencies:** ABP Framework, Entity Framework Core (SQL Server), Angular Bootstrap/SCSS, Custom `<bh-modal>` & `<bh-searchable-select>`
- **Storage:** SQL Server (Host + Multi-Tenant DBs via `BookingHotelDbContext` & `BookingHotel.DbMigrator`)
- **Testing:** xUnit + Shouldly (`BookingHotel.Domain.Tests`), Angular `ngc --noEmit`, live health/Swagger check
- **Target Platform:** Web Application (Customer Portal, Hotel Manager Portal, Frontdesk Portal)
- **Project Type:** Full-stack DDD Web Application (ABP Backend + Angular SPA)
- **Performance Goals:** Preview API < 500ms, Confirm atomic transaction < 1s, Frontdesk end-to-end flow < 45s (`SC-004`)
- **Constraints:**
  - Multi-tenancy (`IMultiTenant`) + Hotel-level isolation (`CheckFrontdeskHotelAccessAsync`)
  - Concurrency locking (`IStayInventoryLockProvider.AcquireRoomTypeAndBookingLockAsync`) + transactional UoW
  - Zero client-side financial calculation (Backend-Authoritative)
  - Zero native `<select>` tags (`<bh-searchable-select>` mandatory)
  - 100% VI/EN localization parity (`vi.json`, `en.json`, `fallback-localizations.ts`)
  - Zero internal notes/staff names leaked to Customer Portal (`/my-bookings`)

---

## Constitution Check (v1.6.0 — Pre-Design & Post-Design Gate)

| Nguyên tắc Constitution | Trạng thái | Đối chiếu thiết kế RM-021 |
|---|---|---|
| 1. Strict DDD Layering | **PASS** | Quy tắc chọn chế độ Gộp/Liên kết, kiểm tra tồn kho, tính giá & validation nằm trong `BookingRoomAdditionDomainService` (Domain); orchestration & lock nằm trong `FrontdeskReservationAppService` (Application); HTTP endpoints trong `FrontdeskReservationController` (HttpApi). |
| 2. Contract-First API | **PASS** | Đã định nghĩa đầy đủ OpenAPI contract tại [contracts/add-room-in-house-api.yaml](contracts/add-room-in-house-api.yaml) và DTOs trong `BookingHotel.Application.Contracts`. |
| 3. EF Core Migrations via DbMigrator | **PASS** | Thêm `Booking.ParentBookingId` và bảng `AppBookingRoomAdditions` qua migration `Add_Booking_Room_Additions_And_Parent_Link`, chạy qua `BookingHotel.DbMigrator.exe`. |
| 4. Thin Angular & Backend-Authoritative | **PASS** | Mọi tính toán tồn kho, chế độ `SameBookingMerge`/`LinkedBooking`, đơn giá từng đêm, tổng phát sinh và công nợ do Backend trả về; chống lệch giá bằng `ExpectedAdditionalAmount`. |
| 5. Zero Fixed Text (VI/EN Parity) | **PASS** | Toàn bộ nhãn, cảnh báo, lý do chặn, lỗi `BusinessException`, audit action và lịch sử thêm phòng đều có khóa dịch đầy đủ trong `vi.json`, `en.json`, `fallback-localizations.ts`. |
| 6. Custom Controls & Required `*` | **PASS** | Modal `FrontdeskAddRoomModalComponent` dùng `<bh-searchable-select>` cho chọn Hạng phòng & Gói giá; dấu `*` màu đỏ `#dc2626` không in đậm (`fw-normal`). |
| 7. Role-Based UI Concepts & Brand | **PASS** | Nút & hộp thoại Lễ tân theo Concept `#99FF99/#808080`; Quản lý theo `#FFFFFF/#000000/#00FFFF`; Khách hàng theo `#990000/#000000`; thương hiệu `Booking Hotel`. |
| 8. Zero Mock Data & Security | **PASS** | 100% dữ liệu thực từ DB; kiểm tra quyền `CheckFrontdeskHotelAccessAsync`; ẩn `Notes` và `ProcessedByUserName` khỏi `CustomerBookingDtos`. |

**Gate Result:** **ALL PASS (0 violations).**

---

## Project Structure

### Documentation (this feature)
```text
BookingHotel/specs/021-add-room-in-house-stay/
├── spec.md                              # Đặc tả đã Clarify (4/4 Q&A)
├── plan.md                              # Kế hoạch triển khai (file này)
├── research.md                          # Nghiên cứu kỹ thuật & quyết định kiến trúc
├── data-model.md                        # Mô hình thực thể Booking.ParentBookingId & BookingRoomAddition
├── quickstart.md                        # Hướng dẫn kiểm thử đầu-cuối
├── checklists/requirements.md           # Checklist chất lượng đặc tả (16/16 PASS)
└── contracts/add-room-in-house-api.yaml # Hợp đồng OpenAPI cho RM-021
```

### Source Code (repository paths)

```text
BookingHotel/src/
├── BookingHotel.Domain.Shared/
│   ├── Bookings/BookingEnums.cs                              # + BookingRoomAdditionMode, + StayOperationAuditActionType.AddRoomInHouse
│   └── Localization/BookingHotel/{vi.json,en.json}           # + Khóa dịch RM-021 VI/EN
├── BookingHotel.Domain/
│   └── Bookings/
│       ├── Booking.cs                                        # + ParentBookingId (Guid?)
│       ├── BookingRoomAddition.cs                            # [NEW] Entity lịch sử đặt thêm phòng
│       └── BookingRoomAdditionDomainService.cs               # [NEW] Quy tắc Gộp/Liên kết, validation, tính giá
├── BookingHotel.EntityFrameworkCore/
│   ├── EntityFrameworkCore/BookingHotelDbContext.cs          # + DbSet<BookingRoomAddition>, cấu hình ParentBookingId & indexes
│   └── Migrations/<timestamp>_Add_Booking_Room_Additions_And_Parent_Link.cs # [NEW] EF Core Migration
├── BookingHotel.Application.Contracts/
│   ├── Frontdesk/
│   │   ├── FrontdeskAddRoomDtos.cs                           # [NEW] Preview/Confirm/History/LinkedSummary DTOs
│   │   ├── FrontdeskReservationDtos.cs                       # + ParentBookingId, LinkedBookings, RoomAdditions
│   │   ├── Dtos/FrontdeskCheckOutDtos.cs                     # + LinkedGroupBookings (banner nhắc nhở Check-out)
│   │   └── IFrontdeskReservationAppService.cs                # + PreviewAddRoomAsync, ConfirmAddRoomAsync, GetRoomAdditionsAsync
│   ├── Manager/Bookings/ManagerBookingDtos.cs                # + ParentBookingId, LinkedBookings, RoomAdditions
│   └── PublicBookings/Dtos/CustomerBookingDtos.cs            # + ParentBookingId, ParentBookingCode, LinkedBookings, RoomAdditions (sanitized)
├── BookingHotel.Application/
│   ├── Frontdesk/FrontdeskReservationAppService.cs           # + PreviewAddRoomAsync, ConfirmAddRoomAsync, GetRoomAdditionsAsync, LinkedGroupBookings
│   ├── Manager/Bookings/ManagerBookingAppService.cs          # + Map LinkedBookings & RoomAdditions vào ManagerBookingDetailDto
│   └── PublicBookings/CustomerBookingAppService.cs           # + Map ParentBookingId/LinkedBookings/RoomAdditions (ẩn Notes/Staff)
└── BookingHotel.HttpApi/
    └── Controllers/Frontdesk/FrontdeskReservationController.cs # + POST add-room/preview, POST add-room, GET room-additions

BookingHotel/test/
└── BookingHotel.Domain.Tests/
    └── Bookings/BookingRoomAdditionDomainServiceTests.cs     # [NEW] Unit tests đầy đủ cho Domain Service

BookingHotel/angular/src/app/
├── shared/localization/fallback-localizations.ts             # + Khóa dịch RM-021 VI/EN
├── admin/services/frontdesk/frontdesk.service.ts             # + DTO interfaces & 3 API methods (previewAddRoom, confirmAddRoom, getRoomAdditions)
├── admin/frontdesk/
│   ├── components/frontdesk-add-room-modal/                  # [NEW] FrontdeskAddRoomModalComponent (.ts/.html/.scss)
│   ├── components/frontdesk-checkout-modal/                  # + Banner nhắc nhở không chặn LinkedGroupBookings
│   ├── reservations/frontdesk-reservations.component.*       # + Nút Đặt thêm phòng, mục Lịch sử thêm phòng, Đơn liên kết & alertsRefresh
│   ├── room-rack/room-rack.component.*                       # + Nút Đặt thêm phòng trên drawer phòng Occupied & alertsRefresh
│   └── room-timeline/room-timeline.component.*               # + Nút Đặt thêm phòng trên drawer đơn CheckedIn & alertsRefresh
├── admin/manager/bookings/booking-detail-modal/booking-detail-modal.component.ts # + Hiển thị Lịch sử thêm phòng & Đơn liên kết
└── public/
    ├── models/customer-booking.models.ts                     # + ParentBookingId, LinkedBookings, CustomerBookingRoomAdditionDto (sanitized)
    └── booking/my-bookings/my-bookings.component.*           # + Nhãn đơn liên kết & Lịch sử thêm phòng (ẩn ghi chú & nhân viên nội bộ)
```

---

## Implementation Phases Overview

1. **Phase 1 — Domain, Enums & EF Core Migration:** Thêm `BookingRoomAdditionMode`, `AddRoomInHouse`, `Booking.ParentBookingId`, `BookingRoomAddition`, `BookingRoomAdditionDomainService` + unit tests (`BookingRoomAdditionDomainServiceTests`), cập nhật `BookingHotelDbContext` và chạy migration qua `DbMigrator`.
2. **Phase 2 — Application Contracts, Services & HttpApi:** Triển khai `FrontdeskAddRoomDtos.cs`, 3 endpoints trong `FrontdeskReservationAppService`/`Controller`, banner `LinkedGroupBookings` trong `PreviewCheckOutAsync`, và mở rộng DTO/mapping cho `ManagerBookingAppService` & `CustomerBookingAppService`.
3. **Phase 3 — Frontend (Frontdesk, Manager, Customer) & i18n:** Tạo `FrontdeskAddRoomModalComponent`, tích hợp nút **Đặt thêm phòng** vào `FrontdeskReservations`, `RoomRack`, `RoomTimeline`; bổ sung banner nhắc nhở vào `FrontdeskCheckoutModalComponent`; hiển thị lịch sử & đơn liên kết trên 3 cổng; bổ sung đầy đủ khóa dịch VI/EN.
4. **Phase 4 — Verification:** Chạy `BookingHotel.Domain.Tests`, build Backend `0 errors`, chạy `ngc --noEmit` `0 errors`, khởi động lại `HttpApi.Host` và kiểm thử live endpoints theo `quickstart.md`.

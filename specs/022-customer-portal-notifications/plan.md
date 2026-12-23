# Implementation Plan: Hệ Thống Thông Báo Cho Trang Khách Hàng (RM-022)

**Branch**: `022-customer-portal-notifications` | **Date**: 2026-12-08 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `/specs/022-customer-portal-notifications/spec.md`

---

## Summary

Xây dựng hệ thống **Thông báo In-App cho Trang Khách hàng (`RM-022`)** gồm:
1. **Backend (.NET 10 / ABP Framework 10.7 / EF Core)**: Thực thể cấp Host `CustomerNotification` (tổng hợp liên chuỗi, cô lập tuyệt đối theo `CustomerUserId`), dịch vụ phát sinh thông báo không chặn `ICustomerNotificationPublisher` cho đủ **21 sự kiện vòng đời** (Đặt phòng, Thanh toán/Hoàn tiền, Biến động lưu trú), dịch vụ đánh giá nhắc lịch idempotent theo `Hotel.TimeZoneId` cho **3 mốc nhắc lịch chủ động** (sắp hết hạn thanh toán `≤ 30p`, sắp nhận phòng `≤ 24h`, sắp trả phòng `≤ 2h`), bản địa hóa động Việt – Anh bằng `TitleKey`/`MessageKey` + `ParametersJson`, và `CustomerNotificationAppService` + `CustomerNotificationController` (4 endpoint: danh sách phân trang/lọc, đếm chưa đọc, đánh dấu đã đọc 1 mục, đánh dấu tất cả đã đọc — không cho xóa).
2. **Frontend (Angular Standalone + Signals)**:
   - `CustomerNotificationsBellComponent` (Concept Đỏ sẫm `#990000` & Đen `#000000`, polling 60s khi tab hiển thị + refresh bus tức thời, dropdown xem nhanh 10 mục mới nhất).
   - Điều phối hiển thị chuông theo vai trò trên `CustomerLayoutComponent`: tài khoản `Customer` thấy Chuông Thông báo Khách hàng; tài khoản `Receptionist` ẩn chuông khách hàng và hiển thị `FrontdeskStayAlertsBellComponent` sẵn có từ `RM-020`; các vai trò quản trị khác ẩn chuông khách hàng.
   - `CustomerNotificationsPageComponent` (`/notifications`, bảo vệ bằng `customerAuthGuard`) với lọc trạng thái (`Tất cả`/`Chưa đọc`), lọc nhóm (`Đặt phòng`/`Thanh toán`/`Lưu trú & Nhắc lịch`), phân trang và nút đánh dấu tất cả đã đọc.
   - Mở rộng `MyBookingsComponent` đọc query param `?bookingId=...` để tự động mở chi tiết đúng đơn đặt phòng khi khách bấm từ thông báo.

---

## Technical Context

**Language/Version**: C# / .NET 10 (ABP Framework 10.7), TypeScript / Angular 19+ (Standalone Components, Signals, `OnPush`)  
**Primary Dependencies**: Volo.Abp (DDD, EF Core, Localization, Authorization, UoW), EF Core SQL Server, Angular Router, RxJS, `@abp/ng.core`  
**Storage**: SQL Server via EF Core Code-First Migrations (`AppCustomerNotifications` table ở cấp Host với composite & unique filtered indexes)  
**Testing**: xUnit + Shouldly (`BookingHotel.Domain.Tests`), `dotnet build`, Angular `ngc -p tsconfig.app.json --noEmit`  
**Target Platform**: Web Application (ASP.NET Core API Host + Angular SPA trên trình duyệt Desktop & Mobile)  
**Project Type**: Full-stack Web Application (ABP Multi-layer Backend + Angular Frontend)  
**Performance Goals**: Phản hồi `GET /unread-count` & `GET /customer-notifications` nhanh (< 200ms p95 nhờ index `(CustomerUserId, IsRead, CreationTime DESC)`), phát sinh thông báo sự kiện < 5s và polling 60s không gây tải thừa khi tab ẩn  
**Constraints**: Zero Hardcoded Text (100% VI/EN động), Zero Mock Data, Backend-Authoritative, cách ly nghiêm ngặt theo `CurrentUser.Id` (chống IDOR), tuyệt đối không lộ dữ liệu nội bộ khách sạn, không chặn giao dịch lõi (BR-006), không cho xóa thông báo  
**Scale/Scope**: 1 thực thể mới (`CustomerNotification`), 3 enum, 24 loại sự kiện (`101..403`), 4 REST endpoints, 6 điểm tích hợp phát sinh sự kiện Backend, 2 Angular components mới + cập nhật `CustomerLayoutComponent`, `MyBookingsComponent` và 3 màn hình kích hoạt refresh bus.

---

## Constitution Check

*GATE: Evaluated both Pre-Design (before Phase 0) and Post-Design (after Phase 1).*

| Nguyên tắc Hiến pháp | Pre-Design | Post-Design | Ghi chú tuân thủ |
| --- | --- | --- | --- |
| I. Kiến trúc phân lớp DDD & ABP Framework | PASS | PASS | Tách rõ `Domain.Shared` (enums, localization), `Domain` (Entity, DomainService, `ICustomerNotificationPublisher`), `Application.Contracts` (DTOs, `ICustomerNotificationAppService`), `Application` (AppService, Publisher impl), `EntityFrameworkCore` (DbSet, Fluent API, Migration), `HttpApi` (Controller). |
| II. Contract-First & Bảo mật Mặc định | PASS | PASS | Toàn bộ API dùng DTO có `[Range]`/`[Required]`, `[Authorize]`, kiểm tra `CustomerUserId == CurrentUser.GetId()` trả `403` khi truy cập chéo. |
| III. EF Core Migrations qua `DbMigrator` | PASS | PASS | Tạo migration `Add_Customer_Notifications` qua `dotnet ef` và áp dụng bằng `BookingHotel.DbMigrator`; Fluent API đặt tại `BookingHotelDbContextModelCreatingExtensions`. |
| IV. Chuẩn hóa Angular & Thin Presentation | PASS | PASS | Standalone Components, `OnPush`, Signals, typed service khớp DTO Backend; Frontend không tự quyết định trạng thái hay tính mốc nhắc lịch. |
| V. Đa ngôn ngữ (i18n), Zero Fixed Text & Unit Tests | PASS | PASS | Lưu `TitleKey`/`MessageKey` + `ParametersJson`, dịch động cả VI & EN trong `vi.json`, `en.json` và `fallback-localizations.ts`; viết unit test Domain cho quy tắc chống trùng lặp, đánh dấu đọc, lọc dữ liệu công khai và tính mốc nhắc lịch theo múi giờ khách sạn. |
| VI. Backend-Authoritative | PASS | PASS | Mọi thao tác tạo thông báo, đánh giá nhắc lịch, đếm chưa đọc và cập nhật `IsRead` thực thi 100% tại Backend. |
| VII. Concept Thiết kế & Hệ Màu Khách hàng | PASS | PASS | Chuông & Trung tâm Thông báo dùng hệ màu Khách hàng Đỏ sẫm (`#990000`) & Đen (`#000000`); Lễ tân thấy chuông RM-020 giữ nguyên Concept Lễ tân. |
| VIII. Quy chuẩn Tên Thương hiệu `Booking Hotel` | PASS | PASS | Mọi chuỗi bản địa hóa dùng tên thương hiệu tách rời `Booking Hotel`. |
| IX. Bảo mật Đăng nhập & Phiên | PASS | PASS | Không chạm luồng đăng nhập; `/notifications` dùng `customerAuthGuard` chuẩn hiện có. |
| X. Zero Mock / Fake Data & Empty State chuẩn | PASS | PASS | 100% dữ liệu từ SQL Server; danh sách trống hiển thị `BhEmptyStateComponent`. |
| XI. Đánh dấu Trường Bắt buộc (`*` đỏ không in đậm) | PASS | PASS | Không có form nhập liệu bắt buộc phức tạp; mọi bộ lọc dùng `BhSearchableSelectComponent` (0 thẻ `<select>` thuần). |

**Gate Result**: **PASS (11/11 nguyên tắc, 0 vi phạm)**.

---

## Project Structure

### Documentation (this feature)

```text
BookingHotel/specs/022-customer-portal-notifications/
├── spec.md                                   # Feature specification (Clarified, 24 events)
├── plan.md                                   # This file (/speckit.plan output)
├── research.md                               # Phase 0 architectural decisions
├── data-model.md                             # Phase 1 entity, enums, indexes, dedup rules
├── quickstart.md                             # Phase 1 validation & test scenarios
├── contracts/
│   └── customer-notifications-api.md         # Phase 1 REST API & UI contracts
├── checklists/
│   └── requirements.md                       # 16/16 quality checklist PASS
└── tasks.md                                  # Phase 2 output (/speckit.tasks - not created here)
```

### Source Code (repository root: `BookingHotel/`)

```text
src/
├── BookingHotel.Domain.Shared/
│   ├── Notifications/
│   │   ├── CustomerNotificationCategory.cs
│   │   ├── CustomerNotificationEventType.cs
│   │   └── CustomerNotificationSeverity.cs
│   └── Localization/BookingHotel/
│       ├── vi.json                                     # + keys CustomerNotification:* (24 sự kiện + UI)
│       └── en.json                                     # + keys CustomerNotification:* (24 sự kiện + UI)
├── BookingHotel.Domain/
│   └── Notifications/
│       ├── CustomerNotification.cs                     # Aggregate Root (Host-level, no IMultiTenant)
│       ├── CustomerNotificationPublishRequest.cs       # Value/Request model (chỉ chứa tham số công khai)
│       ├── ICustomerNotificationPublisher.cs           # Non-blocking safe publisher contract
│       └── CustomerNotificationDomainService.cs        # Factory, Privacy Guard, DedupKey & Reminder evaluator
├── BookingHotel.Application.Contracts/
│   └── Notifications/
│       ├── ICustomerNotificationAppService.cs
│       └── Dtos/
│           └── CustomerNotificationDtos.cs
├── BookingHotel.Application/
│   ├── Notifications/
│   │   ├── CustomerNotificationPublisher.cs            # RequiresNew UoW + try/catch non-blocking
│   │   └── CustomerNotificationAppService.cs           # GetList, GetUnreadCount, MarkAsRead, MarkAllAsRead
│   ├── PublicBookings/
│   │   └── CustomerBookingAppService.cs                # Hook: #101, #102, #105, #204
│   ├── Payments/
│   │   ├── BookingPaymentAppService.cs                 # Hook: #201, #202
│   │   └── PendingPaymentExpirationWorker.cs           # Hook: #104
│   ├── Frontdesk/
│   │   └── FrontdeskReservationAppService.cs           # Hook: #103, #106, #107, #203, #204, #205, #301-#309
│   └── Manager/
│       ├── Bookings/ManagerBookingAppService.cs        # Hook: #103, #106, #107
│       └── Rooms/RoomAppService.cs                     # Hook: #106 (Emergency Closure hủy booking)
├── BookingHotel.EntityFrameworkCore/
│   ├── EntityFrameworkCore/
│   │   ├── BookingHotelDbContext.cs                    # + DbSet<CustomerNotification>
│   │   └── BookingHotelDbContextModelCreatingExtensions.cs # Table + 3 indexes
│   └── Migrations/
│       └── *_Add_Customer_Notifications.cs
└── BookingHotel.HttpApi/
    └── Controllers/Notifications/
        └── CustomerNotificationController.cs           # /api/app/customer-notifications

test/
└── BookingHotel.Domain.Tests/
    └── Notifications/
        └── CustomerNotificationDomainServiceTests.cs   # Unit tests: DedupKey, Privacy, Reminders, State

angular/src/app/
├── app.routes.ts                                       # + route /notifications (customerAuthGuard)
├── shared/localization/
│   └── fallback-localizations.ts                       # + fallback VI/EN cho CustomerNotification:*
├── layout/customer/
│   ├── customer-layout.component.ts                    # Role-based bell: Customer vs Receptionist vs Other staff
│   ├── customer-layout.component.html
│   └── customer-layout.component.scss
└── public/
    ├── models/
    │   └── customer-notification.models.ts
    ├── services/
    │   ├── customer-notification.service.ts
    │   └── customer-notifications-refresh.service.ts
    ├── components/
    │   └── customer-notifications-bell/
    │       ├── customer-notifications-bell.component.ts
    │       ├── customer-notifications-bell.component.html
    │       └── customer-notifications-bell.component.scss
    ├── notifications/
    │   └── customer-notifications-page/
    │       ├── customer-notifications-page.component.ts
    │       ├── customer-notifications-page.component.html
    │       └── customer-notifications-page.component.scss
    └── booking/
        ├── my-bookings/my-bookings.component.ts        # + đọc ?bookingId=... tự mở modal + triggerRefresh khi hủy
        ├── booking-checkout/booking-checkout.component.ts # + triggerRefresh khi tạo đơn
        └── booking-payment-return/booking-payment-return.component.ts # + triggerRefresh khi thanh toán xong
```

**Structure Decision**: Bám sát kiến trúc phân lớp ABP hiện hữu (`Domain.Shared` → `Domain` → `Application.Contracts` → `Application` → `EntityFrameworkCore` → `HttpApi`) và cấu trúc Angular `public/` + `layout/customer/` đã dùng ở `RM-013`–`RM-021`. Không tạo project/module mới không cần thiết.

---

## Complexity Tracking

> Không có vi phạm Hiến pháp cần biện minh. Mọi quyết định kiến trúc đều tối giản, tái sử dụng hạ tầng có sẵn (`FrontdeskStayAlertsBellComponent`, `BhEmptyStateComponent`, `BhSearchableSelectComponent`, ABP Localization & UoW).

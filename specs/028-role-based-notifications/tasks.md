# Danh Sách Công Việc Triển Khai: Trang Danh Sách Thông Báo & Chuông Thông Báo Theo Từng Vai Trò (RM-028)

**Feature**: `028-role-based-notifications` | **Ngày**: 2026-12-14  
**Đặc tả**: [spec.md](file:///d:/DFT/Booking_Hotel/BookingHotel/specs/028-role-based-notifications/spec.md) | **Kế hoạch**: [plan.md](file:///d:/DFT/Booking_Hotel/BookingHotel/specs/028-role-based-notifications/plan.md)

---

## Pha 1 — Domain, Enums & EF Core Migration

- [x] **T001** [P] Tạo enum `StaffNotificationTargetRole`, `StaffNotificationCategory`, `StaffNotificationEventType`, `StaffNotificationSeverity` tại `BookingHotel/src/BookingHotel.Domain.Shared/Notifications/StaffNotificationEnums.cs`.
- [x] **T002** [P] Tạo thực thể `StaffNotification` và `StaffNotificationReadState` tại `BookingHotel/src/BookingHotel.Domain/Notifications/StaffNotification.cs` và `BookingHotel/src/BookingHotel.Domain/Notifications/StaffNotificationReadState.cs`.
- [x] **T003** Tạo `StaffNotificationPublishRequest`, `IStaffNotificationPublisher` và `StaffNotificationDomainService` (chuẩn hóa `ParametersJson`, validate `TargetRole`/`TitleKey`/`MessageKey`, xử lý `DeduplicationKey`) tại `BookingHotel/src/BookingHotel.Domain/Notifications/`.
- [x] **T004** Cập nhật `BookingHotel/src/BookingHotel.EntityFrameworkCore/EntityFrameworkCore/BookingHotelDbContext.cs` thêm `DbSet<StaffNotification>`, `DbSet<StaffNotificationReadState>` cùng cấu hình độ dài cột và indexes (`IX_AppStaffNotifications_Scope_CreationTime`, `UX_AppStaffNotifications_DeduplicationKey`, `UX_AppStaffNotificationReadStates_Notification_User`).
- [x] **T005** Sinh EF Core Migration `Add_Staff_Notifications` trong `BookingHotel.EntityFrameworkCore`, build và chạy `BookingHotel.DbMigrator` để áp dụng schema lên CSDL thực.

---

## Pha 2 — Backend AppService, Controller, i18n & Event Hooks

- [x] **T006** [P] Tạo `IStaffNotificationAppService` và DTOs (`StaffNotificationDto`, `GetStaffNotificationsInputDto`, `StaffNotificationUnreadCountDto`, `MarkAllStaffNotificationsReadInputDto`) tại `BookingHotel/src/BookingHotel.Application.Contracts/Notifications/`.
- [x] **T007** [P] Bổ sung toàn bộ khóa bản địa hóa song ngữ `StaffNotif:*` (UI, Category, Severity, Title/Message động cho tất cả `EventType`) tại `BookingHotel/src/BookingHotel.Domain.Shared/Localization/BookingHotel/vi.json` và `en.json`.
- [x] **T008** Triển khai `StaffNotificationPublisher` (non-blocking `try/catch`, kiểm tra `DeduplicationKey`, tạo `StaffNotification` qua UoW độc lập) tại `BookingHotel/src/BookingHotel.Application/Notifications/StaffNotificationPublisher.cs`.
- [x] **T009** Triển khai `StaffNotificationAppService` tại `BookingHotel/src/BookingHotel.Application/Notifications/StaffNotificationAppService.cs` gồm kiểm soát quyền 3 chiều (`Role × Tenant × Hotel` + `UserHotelAssignment`), cửa sổ lịch sử 90 ngày, lọc `ActorUserId`, join `StaffNotificationReadState`, render động VI/EN, `GetListAsync`, `GetUnreadCountAsync`, `MarkAsReadAsync`, `MarkAllAsReadAsync`.
- [x] **T010** Tạo `StaffNotificationController` (`api/app/staff-notifications`) tại `BookingHotel/src/BookingHotel.HttpApi/Controllers/Notifications/StaffNotificationController.cs`.
- [x] **T011** Tích hợp phát thông báo nội bộ (`IStaffNotificationPublisher?` optional) cho luồng **Receptionist & Hotel Manager**:
  - `CustomerBookingAppService.cs` (đơn mới / khách tự hủy → Receptionist + HotelManager)
  - `BookingPaymentAppService.cs` (thanh toán online thành công → Receptionist)
  - `OperationalApprovalAppService.cs` (tạo phiếu duyệt mới → HotelManager `Urgent`; duyệt/từ chối phiếu → Receptionist)
  - `NoShowProcessingService.cs` (Auto No-Show → Receptionist + HotelManager)
  - `ComplaintSlaCheckWorker.cs` (cảnh báo SLA khiếu nại → HotelManager `Urgent`)
  - `ManagerRoomAppService.cs` (đóng phòng khẩn cấp ảnh hưởng booking → HotelManager `Warning`)
- [x] **T012** Tích hợp phát thông báo nội bộ (`IStaffNotificationPublisher?` optional) cho luồng **Tenant Admin & System Admin**:
  - `HotelAppService.cs` (tạm ngưng / kích hoạt chi nhánh → TenantAdmin)
  - `TenantRatePlanAppService.cs` (cập nhật/ngừng mở bán gói giá chuỗi → TenantAdmin)
  - `AuthAppService.cs` (tài khoản nhân sự bị khóa brute-force → TenantAdmin `Urgent`; `RefreshTokenReuseDetected` → SystemAdmin `Urgent`)
  - `CustomerEmailDeliveryWorker.cs` (email thất bại sau max retry → SystemAdmin `Urgent`)

---

## Pha 3 — Angular Shared UI & Tích Hợp 4 Portal

- [x] **T013** [P] Đồng bộ toàn bộ khóa `StaffNotif:*` (VI/EN) vào `BookingHotel/angular/src/app/shared/localization/fallback-localizations.ts`.
- [x] **T014** [P] Tạo `StaffNotificationService` (`getList`, `getUnreadCount`, `markAsRead`, `markAllAsRead`, `notifyChanged$`) tại `BookingHotel/angular/src/app/admin/services/notifications/staff-notification.service.ts`.
- [x] **T015** Tạo Shared Component `BhRoleNotificationBellComponent` tại `BookingHotel/angular/src/app/shared/components/role-notifications/bh-role-notification-bell.component.ts` (chuông Topbar, badge số chưa đọc, dropdown xem nhanh 8 mục gần nhất, đánh dấu đã đọc, deep-link, polling 60s, hỗ trợ `themeVariant: 'management' | 'frontdesk'`).
- [x] **T016** Tạo Shared Component `BhRoleNotificationListComponent` tại `BookingHotel/angular/src/app/shared/components/role-notifications/bh-role-notification-list.component.ts` (trang danh sách đầy đủ cho 4 role: tab Tất cả/Chưa đọc, bộ lọc `<bh-searchable-select>` theo Nhóm sự kiện & Mức ưu tiên, tìm kiếm từ khóa, phân trang, Đánh dấu tất cả đã đọc, `BhDatePipe`, 0 thẻ `<select>` thuần).
- [x] **T017** Tích hợp route `/admin/notifications` & `/tenant/notifications`, gắn Chuông Topbar và mục Sidebar cho **System Admin** (`system.routes.ts`, `system-admin-layout.component.*`) và **Tenant Admin** (`tenant.routes.ts`, `tenant-admin-layout.component.*`).
- [x] **T018** Tích hợp route `/manager/notifications` & `/frontdesk/notifications`, gắn Chuông Topbar (đặt cạnh nút Cảnh báo Trả phòng `RM-020` bên Lễ tân, đồng bộ `PropertyContextService.currentHotelId()`) và mục Sidebar cho **Hotel Manager** (`manager.routes.ts`, `hotel-manager-layout.component.*`) và **Receptionist** (`frontdesk.routes.ts`, `receptionist-layout.component.*`).

---

## Pha 4 — Kiểm Thử Tự Động & Nghiệm Thu

- [x] **T019** [P] Viết Domain Unit Tests `StaffNotificationDomainServiceTests.cs` trong `BookingHotel.Domain.Tests/Notifications/` (chuẩn hóa JSON, validation, deduplication).
- [x] **T020** [P] Viết EF Core Integration Tests `EfCoreStaffNotificationAppServiceTests.cs` trong `BookingHotel.EntityFrameworkCore.Tests/EntityFrameworkCore/Applications/Notifications/` (cô lập `Role × Tenant × Hotel`, từ chối 403 truy cập chéo, trạng thái đọc độc lập giữa 2 nhân sự, `MarkAllAsReadAsync`, cửa sổ 90 ngày, self-action suppression).
- [x] **T021** [P] Viết Angular Vitest Unit Tests `staff-notification.service.spec.ts` kiểm thử gọi API, tham số lọc và phát tín hiệu đồng bộ `refreshTrigger$`.
- [x] **T022** Chạy kiểm chứng toàn diện: `dotnet test` (Domain + EF Core Tests), `dotnet build` `BookingHotel.HttpApi.Host`, khởi động lại Backend, `npx ngc -p tsconfig.app.json --noEmit`, `npx ng test --watch=false`, kiểm tra 0 thẻ `<select>` thuần, và cập nhật trạng thái `xong` trong `docs/roadmap.md`.

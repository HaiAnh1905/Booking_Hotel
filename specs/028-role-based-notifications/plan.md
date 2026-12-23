# Kế Hoạch Kiến Trúc & Triển Khai: Trang Danh Sách Thông Báo & Chuông Thông Báo Theo Từng Vai Trò (RM-028)

**Feature**: `028-role-based-notifications` | **Ngày**: 2026-12-14  
**Đặc tả**: [spec.md](file:///d:/DFT/Booking_Hotel/BookingHotel/specs/028-role-based-notifications/spec.md)  
**Trạng thái Spec**: `Clarified`

---

## 1. Tóm Tắt Kiến Trúc

RM-028 mở rộng phân hệ `Notifications` (`RM-022`) theo đúng mô hình phân lớp DDD của ABP Framework 10.7, bổ sung hệ thống thông báo nội bộ cho 4 vai trò quản trị (`SystemAdmin`, `TenantAdmin`, `HotelManager`, `Receptionist`) với kiến trúc dùng chung ở cả Backend lẫn Frontend để tối ưu khả năng bảo trì:

```
┌────────────────────────────────────────────────────────────────────────────┐
│                  4 Angular Portals (Shared UI Components)                  │
│  /admin/notifications      (SystemAdmin   · Cyan/Black  · systemAdminGuard)│
│  /tenant/notifications     (TenantAdmin   · Cyan/Black  · tenantAdminGuard)│
│  /manager/notifications    (HotelManager  · Cyan/Black  · hotelManagerGuard)│
│  /frontdesk/notifications  (Receptionist  · Green/Gray  · receptionistGuard)│
│                                                                            │
│  Topbar: <bh-role-notification-bell>  +  Sidebar + Route: <bh-role-notif-list>
│          (polling 60s + reactive reload on hotel switch / mark-read)       │
└───────────────────────────────┬────────────────────────────────────────────┘
                                │ REST /api/app/staff-notifications/*
                                ▼
┌────────────────────────────────────────────────────────────────────────────┐
│            ASP.NET Core / ABP Host — StaffNotificationAppService           │
│  1. Role & Portal Access Guard (khớp RM-006 + UserHotelAssignment)         │
│  2. 3D Isolation: TargetRole × TenantId × HotelId + 90-day window          │
│  3. Per-User Read State Join: AppStaffNotificationReadStates (UserId)      │
│  4. Dynamic i18n Rendering: TitleKey / MessageKey + ParametersJson (VI/EN) │
├────────────────────────────────────────────────────────────────────────────┤
│           IStaffNotificationPublisher (Non-Blocking, Deduplicated)         │
│  Gắn vào: CustomerBooking, BookingPayment, OperationalApproval, NoShow,    │
│           ComplaintSlaWorker, RoomClosure, Hotel, RatePlan, Auth, EmailLog │
└────────────────────────────────────────────────────────────────────────────┘
```

### Các quyết định kỹ thuật trọng yếu

1. **Tách riêng bảng `AppStaffNotifications` (không trộn vào `AppCustomerNotifications`)**:
   - `CustomerNotification` (`RM-022`) luôn gắn 1–1 với `CustomerUserId` và lưu `IsRead` trực tiếp trên dòng.
   - Thông báo nội bộ thường gửi tới **nhóm vai trò tại 1 cơ sở** (ví dụ tất cả Lễ tân hoặc Quản lý cơ sở A), nên cần **2 bảng**:
     - `AppStaffNotifications` (không dùng `IMultiTenant` filter tự động mà lưu tường minh `TenantId?` + `HotelId?` + `TargetRole` + `TargetUserId?` để hỗ trợ cả cấp Host `SystemAdmin` lẫn cấp Tenant/Hotel một cách nhất quán, không soft-delete để bảo toàn lịch sử kiểm toán `BR-003`).
     - `AppStaffNotificationReadStates` (`NotificationId`, `UserId`, `ReadAt`, Unique Index `(NotificationId, UserId)`) giúp từng nhân sự quản lý trạng thái đã đọc độc lập (`BR-002`).
   - Unique Filtered Index trên `DeduplicationKey` (`WHERE DeduplicationKey IS NOT NULL`) đảm bảo chống trùng lặp tuyệt đối ở cả tầng ứng dụng lẫn CSDL (`BR-005`).
2. **Kiểm soát quyền 3 chiều khớp 100% với `RM-006` (Q2 Clarified)**:
   - `TargetRole = SystemAdmin`: yêu cầu `CurrentTenant.Id == null` và user có role `SystemAdmin` hoặc `admin` (Host).
   - `TargetRole = TenantAdmin`: yêu cầu `CurrentTenant.Id != null` và user có role `TenantAdmin` / `admin` (Tenant) hoặc `SystemAdmin` Host hỗ trợ.
   - `TargetRole = HotelManager`: yêu cầu `hotelId != null`, user có role `HotelManager`/`TenantAdmin`/`SystemAdmin`/`admin`, và nếu chỉ là `HotelManager` thì bắt buộc có bản ghi `UserHotelAssignment` đang hoạt động cho `hotelId` đó.
   - `TargetRole = Receptionist`: yêu cầu `hotelId != null`, user có role `Receptionist`/`HotelManager`/`TenantAdmin`/`SystemAdmin`/`admin`, và nếu không phải cấp chuỗi/Host thì bắt buộc có `UserHotelAssignment` đang hoạt động cho `hotelId`.
   - Mọi yêu cầu sai vai trò, sai Tenant hoặc truyền `hotelId` ngoài phạm vi đều trả về `AbpAuthorizationException` (`403 Forbidden`).
3. **Lọc Self-Action & Cửa sổ lịch sử 90 ngày (BR-007 & Q3 Clarified)**:
   - Khi truy vấn danh sách hoặc đếm chưa đọc, lọc `CreationTime >= Clock.Now.AddDays(-90)` và loại trừ các dòng có `ActorUserId == CurrentUser.Id` (trừ khi `TargetUserId == CurrentUser.Id` hoặc `ActorUserId == null`).
   - Hỗ trợ lọc đích danh: nếu `TargetUserId != null` thì chỉ user đó mới thấy; nếu `TargetUserId == null` thì toàn bộ nhân sự có quyền truy cập `(TargetRole, TenantId, HotelId)` đều thấy.
4. **Đa ngôn ngữ động (Dynamic i18n — BR-004)**:
   - Tương tự `CustomerNotification`, lưu `TitleKey`, `MessageKey` và `ParametersJson` (JSON array/object các tham số) để `StaffNotificationAppService` định dạng bằng `IStringLocalizer` theo ngôn ngữ hiện tại (`vi`/`en`) tại thời điểm đọc.
5. **Tích hợp Phát Thông báo Non-Blocking (`IStaffNotificationPublisher`)**:
   - Triển khai `StaffNotificationPublisher` bọc toàn bộ thao tác chèn bằng `try/catch` (ghi `ILogger.LogWarning` nếu lỗi) và dùng `IUnitOfWorkManager.Begin(requiresNew: true)` hoặc tách lỗi để tuyệt đối không làm rollback giao dịch chính.
   - Gắn publisher vào đúng các điểm nghiệp vụ của 4 vai trò:
     - **Receptionist**: `CustomerBookingAppService` (tạo đơn mới / khách tự hủy), `BookingPaymentAppService` (thanh toán online thành công), `NoShowProcessingService` (Auto No-Show), `OperationalApprovalAppService` (Manager duyệt/từ chối phiếu ngoại lệ).
     - **Hotel Manager**: `OperationalApprovalAppService` (Lễ tân tạo phiếu duyệt ngoại lệ mới — `Urgent`), `CustomerBookingAppService` / `NoShowProcessingService` (đơn mới / hủy / Auto No-Show), `ComplaintSlaCheckWorker` (cảnh báo khiếu nại sắp/quá SLA — `Urgent`), `ManagerRoomAppService` (đóng phòng khẩn cấp ảnh hưởng booking — `Warning`).
     - **Tenant Admin**: `HotelAppService` (tạm ngưng / kích hoạt lại cơ sở), `AuthAppService` / `BruteForceManager` (nhân sự bị khóa brute-force — `Urgent`), `TenantRatePlanAppService` (cập nhật/ngừng mở bán gói giá chuỗi).
     - **System Admin**: `CustomerEmailDeliveryWorker` (email thất bại sau max retry — `Urgent`), `AuthAppService` (`RefreshTokenReuseDetected` — `Urgent`).
6. **Angular Shared UI (1 Chuông + 1 Trang Danh sách cho cả 4 Portal)**:
   - `StaffNotificationService` (`angular/src/app/admin/services/notifications/staff-notification.service.ts`) quản lý API `/api/app/staff-notifications/*` + `Subject<void>` đồng bộ tức thì giữa Trang Danh sách và Chuông Topbar khi đánh dấu đã đọc.
   - `BhRoleNotificationBellComponent`: đặt cạnh bộ chọn ngôn ngữ / nút Cảnh báo trả phòng `RM-020` (giữ độc lập `RM-020` theo Q1 Clarified) trên Topbar của cả 4 layout; hỗ trợ `themeVariant: 'management' | 'frontdesk'`.
   - `BhRoleNotificationListComponent`: đọc `data.targetRole` & `data.themeVariant` từ route config (tự động đọc `PropertyContextService.currentHotelId()` đối với `HotelManager` và `Receptionist`), dùng `<bh-searchable-select>` cho bộ lọc Category/Severity (0 `<select>` thuần) và `BhDatePipe` cho ngày giờ.

---

## 2. Kiểm Tra Tuân Thủ Hiến Pháp (*Constitution Check*)

| Nguyên tắc | Đánh giá | Ghi chú |
| --- | --- | --- |
| **DDD Layering (ABP 10.7)** | PASS | Enums ở `Domain.Shared`; Entity & DomainService & Publisher interface ở `Domain`; DTO & AppService interface ở `Application.Contracts`; AppService & Publisher ở `Application`; Controller ở `HttpApi`. |
| **Backend-Authoritative Security** | PASS | Cô lập 3 chiều `Role × Tenant × Hotel`, kiểm tra `UserHotelAssignment`, lọc `ActorUserId` & kiểm tra `DeduplicationKey` thực thi 100% tại Backend. |
| **Concept Màu sắc theo 4 Vai trò** | PASS | `management` (`#00FFFF` / `#000000`) cho System/Tenant/Manager; `frontdesk` (`#99FF99` / `#808080`) cho Receptionist. |
| **Zero Hardcoded Text & Zero Native `<select>`** | PASS | 100% song ngữ VI/EN tại `vi.json`, `en.json`, `fallback-localizations.ts`; bộ lọc dùng `<bh-searchable-select>`. |
| **Zero Mock Data & Automated Testing** | PASS | Dữ liệu 100% từ DB; bổ sung Domain Tests, EF Core Integration Tests và Angular Vitest Unit Tests. |

---

## 3. Cấu Trúc Tệp Dự Kiến

### Backend (`BookingHotel/src/`)
- **Domain.Shared**:
  - `Notifications/StaffNotificationEnums.cs` *(Mới)* — `StaffNotificationTargetRole`, `StaffNotificationCategory`, `StaffNotificationEventType`, `StaffNotificationSeverity`.
  - `Localization/BookingHotel/vi.json` & `en.json` *(Sửa)* — Khóa `StaffNotif:*` (UI, Category, Severity, Title/Message động cho toàn bộ `EventType`).
- **Domain**:
  - `Notifications/StaffNotification.cs` *(Mới)* — AggregateRoot lưu thông báo nội bộ.
  - `Notifications/StaffNotificationReadState.cs` *(Mới)* — Entity lưu trạng thái đọc theo `(NotificationId, UserId)`.
  - `Notifications/StaffNotificationPublishRequest.cs` *(Mới)* — Request DTO phát thông báo.
  - `Notifications/IStaffNotificationPublisher.cs` *(Mới)* — Interface phát thông báo non-blocking.
  - `Notifications/StaffNotificationDomainService.cs` *(Mới)* — Chuẩn hóa `ParametersJson`, kiểm tra trùng `DeduplicationKey`, dựng entity hợp lệ.
- **EntityFrameworkCore**:
  - `EntityFrameworkCore/BookingHotelDbContext.cs` *(Sửa)* — Thêm `DbSet<StaffNotification>`, `DbSet<StaffNotificationReadState>` + cấu hình bảng, indexes (`IX_AppStaffNotifications_Scope_CreationTime`, `UX_AppStaffNotifications_DeduplicationKey`, `UX_AppStaffNotificationReadStates_Notification_User`).
  - `Migrations/*_Add_Staff_Notifications.cs` *(Mới)* — Sinh và chạy qua `BookingHotel.DbMigrator`.
- **Application.Contracts**:
  - `Notifications/IStaffNotificationAppService.cs` *(Mới)*
  - `Notifications/Dtos/StaffNotificationDtos.cs` *(Mới)* — `StaffNotificationDto`, `GetStaffNotificationsInputDto`, `StaffNotificationUnreadCountDto`, `MarkAllStaffNotificationsReadInputDto`.
- **Application**:
  - `Notifications/StaffNotificationPublisher.cs` *(Mới)* — Triển khai `IStaffNotificationPublisher` non-blocking + deduplication.
  - `Notifications/StaffNotificationAppService.cs` *(Mới)* — Kiểm soát quyền 3 chiều, lọc 90 ngày, join `StaffNotificationReadState`, render VI/EN động, `MarkAsReadAsync`, `MarkAllAsReadAsync`.
  - **Event Integration Hooks** *(Sửa nhẹ, inject optional `IStaffNotificationPublisher?` để tương thích tuyệt đối với mọi constructor/test hiện hữu)*:
    - `PublicBookings/CustomerBookingAppService.cs`
    - `Payments/BookingPaymentAppService.cs`
    - `Approvals/OperationalApprovalAppService.cs`
    - `Bookings/NoShowProcessingService.cs`
    - `Manager/Feedback/ComplaintSlaCheckWorker.cs`
    - `Manager/Rooms/ManagerRoomAppService.cs`
    - `Hotels/HotelAppService.cs`
    - `Tenant/RatePlans/TenantRatePlanAppService.cs`
    - `Auth/AuthAppService.cs`
    - `Notifications/CustomerEmailDeliveryWorker.cs`
- **HttpApi**:
  - `Controllers/Notifications/StaffNotificationController.cs` *(Mới)* — Route `api/app/staff-notifications`.

### Frontend (`BookingHotel/angular/src/app/`)
- `admin/services/notifications/staff-notification.service.ts` *(Mới)* — API proxy + reactive `refreshTrigger$` + enum/type definitions.
- `shared/components/role-notifications/bh-role-notification-bell.component.ts` *(Mới)* — Chuông Topbar + badge chưa đọc + dropdown xem nhanh 8 mục + nút *"Xem tất cả"*.
- `shared/components/role-notifications/bh-role-notification-list.component.ts` *(Mới)* — Trang Danh sách Thông báo dùng chung cho cả 4 Portal (lọc Trạng thái/Nhóm/Mức ưu tiên, tìm kiếm, phân trang, đánh dấu đã đọc 1/tất cả, deep-link).
- **Routes & Layouts** *(Sửa)*:
  - `admin/system/system.routes.ts` + `system-admin-layout.component.html` & `.ts` (route `/admin/notifications`, chuông Topbar, mục Sidebar).
  - `admin/tenant/tenant.routes.ts` + `tenant-admin-layout.component.html` & `.ts` (route `/tenant/notifications`, chuông Topbar, mục Sidebar).
  - `admin/manager/manager.routes.ts` + `hotel-manager-layout.component.html` & `.ts` (route `/manager/notifications`, chuông Topbar gắn `currentHotelId()`, mục Sidebar).
  - `admin/frontdesk/frontdesk.routes.ts` + `receptionist-layout.component.html` & `.ts` (route `/frontdesk/notifications`, chuông Topbar cạnh nút Cảnh báo trả phòng `RM-020`, mục Sidebar).
- `shared/localization/fallback-localizations.ts` *(Sửa)* — Đồng bộ toàn bộ khóa `StaffNotif:*` VI/EN.

### Automated Tests
- `BookingHotel.Domain.Tests/Notifications/StaffNotificationDomainServiceTests.cs` *(Mới)*
- `BookingHotel.EntityFrameworkCore.Tests/EntityFrameworkCore/Applications/Notifications/EfCoreStaffNotificationAppServiceTests.cs` *(Mới)*
- `angular/src/app/admin/services/notifications/staff-notification.service.spec.ts` *(Mới)*

---

## 4. Lộ Trình Thực Thi Theo Pha

1. **Pha 1 — Domain, Enums & EF Core Migration**: `StaffNotificationEnums`, `StaffNotification`, `StaffNotificationReadState`, `StaffNotificationDomainService`, `IStaffNotificationPublisher`, cập nhật `BookingHotelDbContext`, tạo & chạy migration `Add_Staff_Notifications` qua `DbMigrator`.
2. **Pha 2 — Backend AppService, Controller, i18n & Event Hooks**: `StaffNotificationPublisher`, `StaffNotificationAppService`, `StaffNotificationController`, cập nhật `vi.json`/`en.json`, tích hợp phát sự kiện non-blocking vào các service/worker của 4 vai trò.
3. **Pha 3 — Angular Shared Notification Bell, List Page & 4-Portal Integration**: `StaffNotificationService`, `BhRoleNotificationBellComponent`, `BhRoleNotificationListComponent`, gắn route + Topbar + Sidebar cho cả 4 Portal (`/admin`, `/tenant`, `/manager`, `/frontdesk`), đồng bộ `fallback-localizations.ts`.
4. **Pha 4 — Automated Tests & Verification**: Viết & chạy Domain Tests, EF Core Integration Tests, Angular Vitest Tests, `ngc --noEmit`, build & khởi động lại `BookingHotel.HttpApi.Host`.

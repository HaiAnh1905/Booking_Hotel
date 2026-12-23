# Danh Sách Tác Vụ Triển Khai: Cập Nhật Thời Gian Thực Toàn Hệ Thống qua SignalR (RM-029)

**Nhánh / Thư mục tính năng:** `029-realtime-operational-sync`  
**Đặc tả:** [spec.md](./spec.md) | **Kế hoạch:** [plan.md](./plan.md)  
**Tổng số tác vụ:** 24 tasks (`T001`–`T024`)

---

## Phase 1 — Hợp Đồng & Hạ Tầng SignalR Backend (Foundation)

- [x] **T001** [P] Tạo hợp đồng sự kiện thời gian thực trong `BookingHotel.Domain.Shared`:
  - `src/BookingHotel.Domain.Shared/Realtime/RealtimeEventType.cs` (enum 22 sự kiện + hằng số `RealtimeModules`)
  - `src/BookingHotel.Domain.Shared/Realtime/RealtimeEventMessage.cs` (DTO gọn nhẹ không PII)
  - `src/BookingHotel.Domain.Shared/Realtime/RealtimeGroupNames.cs` (`Host`, `Tenant`, `RoleInTenant`, `Hotel`, `RoleInHotel`, `User`)
- [x] **T002** [P] Tạo `src/BookingHotel.Application.Contracts/Realtime/IRealtimeEventPublisher.cs`, `IRealtimeScopeAuthorizer.cs`, `src/BookingHotel.Application/Realtime/RealtimeScopeAuthorizer.cs` (xác minh `UserHotelAssignment` + `Hotel`, hỗ trợ cả Host `SystemAdmin` khi `CurrentTenant.Id == null`) và bản fallback `src/BookingHotel.Application/Realtime/NullRealtimeEventPublisher.cs` gắn `[Dependency(TryRegister = true)]`.
- [x] **T003** Xây dựng SignalR Hub `src/BookingHotel.HttpApi/Realtime/BookingHotelRealtimeHub.cs` (`[Authorize]`):
  - `OnConnectedAsync`: tự đăng ký `user:{id}`, `tenant:{id}` / `host` và các nhóm `role:{role}:tenant:{id}` theo quyền thực tế của `CurrentUser`.
  - `JoinHotelScopeAsync(Guid hotelId)` & `LeaveHotelScopeAsync(Guid hotelId)`: gọi `IRealtimeScopeAuthorizer` xác minh quyền trước khi thêm vào `hotel:{hotelId}` và `role:{role}:hotel:{hotelId}` (từ chối nếu không có quyền).
- [x] **T004** Xây dựng `src/BookingHotel.HttpApi/Realtime/SignalRRealtimeEventPublisher.cs`:
  - Dùng `IHubContext<BookingHotelRealtimeHub>` phát bản tin `RealtimeEvent` tới các nhóm đích.
  - Bọc `IUnitOfWorkManager.Current?.OnCompleted(...)` để **chỉ gửi sau khi commit thành công** và `try/catch` log cảnh báo non-blocking.
- [x] **T005** Cấu hình SignalR & JWT WebSocket trong `src/BookingHotel.HttpApi.Host/BookingHotelHttpApiHostModule.cs`:
  - Thêm `context.Services.AddSignalR()` và `AddTransient<IRealtimeEventPublisher, SignalRRealtimeEventPublisher>()`.
  - Cập nhật `SmartBearer` (`ForwardDefaultSelector`) và `CustomJwtBearer` (`OnMessageReceived`) nhận `access_token` từ query string cho `/signalr-hubs/realtime`.
  - Ánh xạ `endpoints.MapHub<BookingHotelRealtimeHub>("/signalr-hubs/realtime")` trong `app.UseConfiguredEndpoints(...)`.

---

## Phase 2 — Tích Hợp Event Hooks cho 8 Phân Hệ Backend

- [x] **T006** [US1] Gắn `IRealtimeEventPublisher` vào **Phân hệ Đặt phòng**:
  - `CustomerBookingAppService.cs` (`BookingCreated`, `BookingCancelled`)
  - `ManagerBookingAppService.cs` (`BookingCreated`, `BookingStatusChanged`, `BookingCancelled`)
  - `BookingPaymentAppService.cs` (`BookingPaymentUpdated`, `BookingStatusChanged`)
  - `NoShowProcessingService.cs` (`BookingStatusChanged`, `RoomStatusChanged`)
  - `PendingPaymentExpirationWorker.cs` (`BookingCancelled`)
- [x] **T007** [US1] Gắn `IRealtimeEventPublisher` vào **Phân hệ Quản lý phòng & Nhận/Trả phòng**:
  - `ManagerRoomAppService.cs` (`RoomStatusChanged`, `RoomClosureChanged`)
  - `FrontdeskRoomRackAppService.cs` (`RoomStatusChanged`)
  - `FrontdeskReservationAppService.cs` (`BookingCheckedIn`, `BookingCheckedOut`, `BookingStayExtended`, `BookingRoomAdded`, `BookingRoomChanged`, `LateCheckoutUpdated`, `RoomStatusChanged`, `GuestProfileUpdated`)
  - `FrontdeskFolioAppService.cs` (`BookingPaymentUpdated`)
- [x] **T008** [US2] Gắn `IRealtimeEventPublisher` vào **Phân hệ Thông báo (`RM-022` & `RM-028`)**:
  - `StaffNotificationPublisher.cs` → phát `StaffNotificationCreated` tới đúng nhóm (`host`, `role:{role}:tenant:{tenantId}`, `role:{role}:hotel:{hotelId}`, hoặc `user:{targetUserId}`).
  - `CustomerNotificationPublisher.cs` → phát `CustomerNotificationCreated` tới `user:{customerUserId}`.
- [x] **T009** [US3] Gắn `IRealtimeEventPublisher` vào **Phân hệ Giá phòng, Khách hàng & Chi nhánh (Dashboard)**:
  - `ManagerRateAppService.cs` (`RoomPriceUpdated`, `HotelRatePlanUpdated`)
  - `TenantRatePlanAppService.cs` (`RatePlanUpdated`)
  - `FrontdeskGuestAppService.cs` & `ManagerGuestAppService.cs` (`GuestProfileUpdated`)
  - `HotelAppService.cs` (`DashboardMetricsChanged` khi tạo/tạm ngưng/kích hoạt cơ sở)
- [x] **T010** [US4] Gắn `IRealtimeEventPublisher` vào **Phân hệ Quản lý nhân viên & Khóa tài khoản**:
  - `IdentityUserManagementAppService.cs` (`StaffRolesOrHotelsChanged`, `StaffAccountLockChanged` với `Metadata["isLocked"]`)
  - `UserHotelAssignmentAppService.cs` (`StaffRolesOrHotelsChanged`)
  - `AuthAppService.cs` (`StaffAccountLockChanged` khi tài khoản bị khóa do brute-force)

---

## Phase 3 — Hạ Tầng SignalR Client & Session Security trên Angular

- [x] **T011** Cài đặt `@microsoft/signalr` vào `BookingHotel/angular/package.json`.
- [x] **T012** [P] Tạo `angular/src/app/shared/services/realtime/realtime.models.ts` khớp 1–1 với Backend (`RealtimeEventType`, `RealtimeModules`, `RealtimeEventMessage`, `RealtimeConnectionState`).
- [x] **T013** Xây dựng `angular/src/app/shared/services/realtime/realtime-connection.service.ts`:
  - Quản lý 1 `HubConnection` (`/signalr-hubs/realtime`), `accessTokenFactory` đọc token từ `CustomAuthService` (tự refresh nếu sắp hết hạn).
  - Exponential backoff reconnect (`0, 2000, 5000, 10000, 30000`), tự đồng bộ `JoinHotelScopeAsync`/`LeaveHotelScopeAsync` theo `PropertyContextService.currentHotelId()`.
  - Expose `connectionState` signal, `events$`, `reconnected$`, và helper `onModules$(modules, debounceMs = 300)`.
- [x] **T014** [US4] Xây dựng `angular/src/app/shared/services/realtime/realtime-session-handler.service.ts` và kích hoạt trong `angular/src/app/app.component.ts`:
  - Lắng nghe `StaffAccountLockChanged` (`isLocked === 'true'`) cho `CurrentUser` → hiện toast VI/EN + cưỡng chế đăng xuất về `/login`.
  - Lắng nghe `StaffRolesOrHotelsChanged` cho `CurrentUser` → tự làm mới token & tải lại `PropertyContextService`; nếu cơ sở đang xem bị thu hồi thì hiện toast và chuyển cơ sở hợp lệ khác (hoặc đăng xuất nếu hết quyền) (`Q2`).
  - Toast nhẹ khi mất kết nối / đã khôi phục kết nối (`Q1`).
- [x] **T015** [P] [US1] Tạo component chấm trạng thái kết nối `angular/src/app/shared/components/realtime-status-dot/bh-realtime-status-dot.component.ts` (`Live` / `Đang kết nối lại`) và gắn vào Topbar của 4 Portal quản trị (`system-admin-layout`, `tenant-admin-layout`, `hotel-manager-layout`, `receptionist-layout`).

---

## Phase 4 — Tích Hợp Thông Báo (Smart Polling `Q3`) & 4 Cấp Dashboard

- [x] **T016** [US2] Nâng cấp các thành phần Thông báo sang chế độ đẩy thời gian thực + Smart Polling (`Q3`):
  - `bh-role-notification-bell.component.ts` & `bh-role-notification-list.component.ts` (`RM-028`)
  - `customer-notifications-bell.component.ts` & `customer-notifications-page.component.ts` (`RM-022`)
  - Tắt polling 60s khi `connectionState() === 'connected'`, tự bật lại 60s dự phòng khi mất kết nối; đồng bộ lại ngay khi `reconnected$`.
  - `frontdesk-stay-alerts-bell.component.ts` (`RM-020`): giữ polling 60s theo đồng hồ + refresh tức thì khi nhận sự kiện `StayOperations` / `Bookings`.
- [x] **T017** [US3] Tích hợp cập nhật thời gian thực (silent refresh + debounce 300ms) cho 4 màn hình Dashboard:
  - `frontdesk-dashboard.component.ts`
  - `manager-dashboard.component.ts`
  - `tenant-dashboard.component.ts`
  - `system-dashboard.component.ts` (hoặc trang dashboard System Admin tương ứng)

---

## Phase 5 — Tích Hợp Các Màn Hình Tác Nghiệp (Đặt phòng, Phòng, Giá, Khách, Nhân sự)

- [x] **T018** [US1] Tích hợp cập nhật thời gian thực cho **Đặt phòng & Nhận/Trả phòng** (bảo vệ modal/form đang mở):
  - `frontdesk-reservations.component.ts`, `frontdesk-check-in-out.component.ts`, `frontdesk-folios.component.ts`, `room-timeline.component.ts`
  - `booking-list.component.ts` (Manager), `booking-surveillance.component.ts` (Tenant `/tenant/bookings`), `my-bookings.component.ts` (Customer)
- [x] **T019** [US1] Tích hợp cập nhật thời gian thực cho **Quản lý phòng**:
  - `room-rack.component.ts` (Frontdesk), `room-list.component.ts` (Manager)
- [x] **T020** [US3] Tích hợp cập nhật thời gian thực cho **Giá phòng, Rate Plan & Khách hàng**:
  - `rates-management.component.ts` (Manager), `tenant-rate-plans.component.ts` (Tenant)
  - `frontdesk-guests.component.ts` (Frontdesk), `guest-list.component.ts` (Manager)
- [x] **T021** [US4] Tích hợp cập nhật thời gian thực cho **Quản lý nhân viên**:
  - `staff-list.component.ts` (Tenant), `user-list.component.ts` (System Admin)

---

## Phase 6 — Đa Ngôn Ngữ (i18n VI/EN) & Kiểm Thử Tự Động

- [x] **T022** [P] Thêm đầy đủ khóa `Realtime:*` vào `BookingHotel.Domain.Shared/Localization/BookingHotel/vi.json` và `en.json`, sau đó chạy `npm run sync:i18n` để đồng bộ `fallback-localizations.ts`.
- [x] **T023** [P] Viết kiểm thử tự động:
  - Backend (`BookingHotel.Domain.Tests`): `RealtimeGroupNamesTests` (tên nhóm, payload contract) và test xác minh `SignalRRealtimeEventPublisher` (post-commit `OnCompleted` & non-blocking resilience).
  - Frontend (`angular`): `realtime-connection.service.spec.ts` (module filter, debounce, Leave/Join khi đổi `currentHotelId`) & `realtime-session-handler.service.spec.ts` (cưỡng chế logout khi bị khóa, xử lý đổi quyền/cơ sở).

---

## Phase 7 — Build, Verification & Cập Nhật Roadmap

- [x] **T024** Kiểm chứng toàn diện & cập nhật trạng thái:
  - Build `BookingHotel.HttpApi.Host` & `BookingHotel.Domain.Tests` (0 Errors, 0 Warnings).
  - Chạy `dotnet test` (100% PASS).
  - Chạy `npx ngc -p tsconfig.app.json --noEmit` (0 Errors) & Angular Vitest (100% PASS).
  - Khởi động lại `BookingHotel.HttpApi.Host` và kiểm tra live SignalR negotiate endpoint (`/signalr-hubs/realtime/negotiate`).
  - Cập nhật `docs/roadmap.md` đánh dấu `RM-029` → `xong` kèm biên bản kiểm chứng.

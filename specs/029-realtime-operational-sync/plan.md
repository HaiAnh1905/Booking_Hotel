# Kế Hoạch Triển Khai Kỹ Thuật: Cập Nhật Thời Gian Thực Toàn Hệ Thống qua SignalR (RM-029)

**Nhánh / Thư mục tính năng:** `029-realtime-operational-sync`  
**Ngày lập:** 2026-12-14  
**Đặc tả nguồn:** [spec.md](./spec.md)  
**Trạng thái Spec:** Clarified (`Q1`–`Q3`)  

---

## 1. Tóm Tắt Kiến Trúc (Technical Context & Architecture)

**RM-029** xây dựng lớp truyền thông thời gian thực hai chiều bằng **ASP.NET Core SignalR** (tích hợp sẵn trong .NET 10, không phát sinh thay đổi schema CSDL) kết nối với Angular 22 (`@microsoft/signalr`), đảm bảo:

1. **Xác thực JWT qua WebSocket (`RM-027`):**
   - Nâng cấp `SmartBearer` (`ForwardDefaultSelector`) và `CustomJwtBearer` (`OnMessageReceived`) trong `BookingHotelHttpApiHostModule.cs` để nhận `access_token` từ query string cho đường dẫn `/signalr-hubs/realtime`.
   - `RealtimeConnectionService` trên Angular dùng `accessTokenFactory` đọc token từ `CustomAuthService`, chủ động làm mới token nếu sắp hết hạn trước khi kết nối / reconnect.
2. **Cô lập Nhóm 100% tại Backend (`Zero Client Trust`):**
   - Quy ước đặt tên nhóm chuẩn hóa trong `RealtimeGroupNames` (`BookingHotel.Domain.Shared/Realtime/`):
     - `host` (chỉ Host `SystemAdmin`)
     - `tenant:{tenantId:D}` (mọi tài khoản thuộc Tenant)
     - `role:{role}:tenant:{tenantId:D}` (nhân sự vai trò cấp chuỗi)
     - `hotel:{hotelId:D}` (nhân sự được phép truy cập cơ sở khách sạn)
     - `role:{role}:hotel:{hotelId:D}` (nhân sự vai trò cụ thể tại cơ sở — dùng cho chuông thông báo `RM-028`)
     - `user:{userId:D}` (đích danh 1 tài khoản — dùng cho Khách hàng `RM-022`, thu hồi phiên khóa tài khoản & đổi quyền/cơ sở `BR-007`)
   - Khi client gọi `JoinHotelScopeAsync(Guid hotelId)` hoặc `LeaveHotelScopeAsync(Guid hotelId)` trên `BookingHotelRealtimeHub`, Backend tự xác minh `CurrentTenant.Id`, vai trò và `UserHotelAssignment` (giống chuẩn `StaffNotificationAppService` / `RM-006`) rồi mới cho phép vào nhóm.
3. **Phát Sự Kiện Hậu Commit & Non-Blocking (`BR-002`):**
   - Định nghĩa `IRealtimeEventPublisher` trong `BookingHotel.Application.Contracts/Realtime/` (hoặc `BookingHotel.Domain/Realtime/`).
   - Đặt `NullRealtimeEventPublisher` kèm `[Dependency(TryRegister = true)]` trong `BookingHotel.Application/Realtime/` để các project test không có Host chạy an toàn; đăng ký tường minh `AddTransient<IRealtimeEventPublisher, SignalRRealtimeEventPublisher>()` trong `BookingHotelHttpApiHostModule.cs` (tránh lỗi ABP DI last-wins).
   - `SignalRRealtimeEventPublisher` sử dụng `IUnitOfWorkManager.Current?.OnCompleted(...)` để **chỉ gửi sự kiện sau khi giao dịch CSDL commit thành công** (nếu không nằm trong UoW đang mở thì gửi ngay trong khối `try/catch` non-blocking).
4. **Cập nhật Âm Thầm, Debounce, Smart Polling & Chấm Trạng Thái `Live` (`Q1`–`Q3`):**
   - Angular tạo `RealtimeConnectionService` (1 kết nối WebSocket duy nhất mỗi tab, exponential backoff reconnect, tự động `LeaveHotelScope`/`JoinHotelScope` khi `PropertyContextService.currentHotelId()` đổi, và phát `reconnected$` để các màn hình catch-up).
   - Tạo `BhRealtimeStatusDotComponent` (chấm trạng thái `Live` / `Đang kết nối lại` nhỏ gọn, song ngữ VI/EN) gắn lên Topbar của 4 Portal quản trị (`system-admin-layout`, `tenant-admin-layout`, `hotel-manager-layout`, `receptionist-layout`).
   - Chuông thông báo `RM-022` & `RM-028`: **tắt polling 60s khi SignalR `Connected`**, tự bật lại 60s dự phòng khi mất kết nối (`Q3`). Cảnh báo theo đồng hồ `RM-020` (`FrontdeskStayAlertsBellComponent`) giữ polling 60s + cập nhật tức thì khi có sự kiện `StayOperations`/`Bookings`.
   - Listener toàn cục (trong `AppComponent` / `RealtimeSessionGuardService`):
     - Nhận `StaffAccountLockChanged` (`isLocked = true`) cho `CurrentUser` → hiện toast song ngữ + cưỡng chế đăng xuất về `/login`.
     - Nhận `StaffRolesOrHotelsChanged` cho `CurrentUser` → gọi làm mới token & tải lại `PropertyContextService`; nếu cơ sở đang mở bị thu hồi quyền thì thông báo và tự chuyển sang cơ sở hợp lệ khác (hoặc đăng xuất nếu hết quyền) (`Q2`).

---

## 2. Kiểm Tra Hiến Pháp Dự Án (Constitution Check)

- **Backend-Authoritative:** Mọi quyết định tham gia nhóm SignalR (`JoinHotelScopeAsync`), phân quyền cơ sở và phát sự kiện hậu commit đều nằm 100% ở Backend.
- **Zero Mock Data & Zero Hardcoded Text:** 100% dữ liệu màn hình sau khi nhận tín hiệu đều tải thật từ API hiện có; mọi nhãn trạng thái (`Live`, `Reconnecting`, toast mất/phục hồi kết nối, tài khoản bị khóa, thu hồi cơ sở) khai báo đầy đủ trong `vi.json`, `en.json` và đồng bộ `fallback-localizations.ts` qua `npm run sync:i18n`.
- **Zero Native `<select>` / `<input type="date">`:** Không thêm bất kỳ thẻ native nào.
- **Non-Disruptive UX (`BR-004`):** Mọi màn hình dùng `onModules$([...], 300)` kèm `takeUntilDestroyed` và kiểm tra tránh làm mất dữ liệu modal/form đang mở.
- **No Schema Migration Required:** Không cần tạo EF Core Migration mới.

---

## 3. Kế Hoạch Thay Đổi Chi Tiết Theo Tầng (File-Level Architecture Plan)

### 3.1. Backend — Tầng Hợp đồng & Hạ tầng SignalR

| File mới / chỉnh sửa | Trách nhiệm |
|---|---|
| `src/BookingHotel.Domain.Shared/Realtime/RealtimeEventType.cs` | Enum `RealtimeEventType` (22 sự kiện cho 8 phân hệ) & hằng số `RealtimeModules` (`Bookings`, `Rooms`, `StayOperations`, `Pricing`, `Guests`, `Notifications`, `Dashboard`, `Staff`). |
| `src/BookingHotel.Domain.Shared/Realtime/RealtimeEventMessage.cs` | DTO payload gọn nhẹ (không PII): `EventType`, `Module`, `TenantId?`, `HotelId?`, `EntityId?`, `TargetRole?`, `ActorUserId?`, `Action?`, `OccurredAtUtc`, `Metadata`. |
| `src/BookingHotel.Domain.Shared/Realtime/RealtimeGroupNames.cs` | Helper chuẩn hóa tên nhóm (`Host`, `Tenant(id)`, `RoleInTenant(role, id)`, `Hotel(id)`, `RoleInHotel(role, id)`, `User(id)`). |
| `src/BookingHotel.Application.Contracts/Realtime/IRealtimeEventPublisher.cs` | Interface `IRealtimeEventPublisher` (`PublishToHotelAsync`, `PublishToTenantAsync`, `PublishToHostAsync`, `PublishToUserAsync`, `PublishToRoleInHotelAsync`, `PublishToRoleInTenantAsync`, `PublishAsync(groups, message)`). |
| `src/BookingHotel.Application.Contracts/Realtime/IRealtimeScopeAuthorizer.cs` | Interface `IRealtimeScopeAuthorizer` (`AuthorizeHotelScopeAsync(Guid hotelId)` → trả về kết quả `IsAuthorized`, `HotelTenantId`, danh sách vai trò hợp lệ) giữ đúng ranh giới tầng giữa `HttpApi` và `Application`/`Domain`. |
| `src/BookingHotel.Application/Realtime/RealtimeScopeAuthorizer.cs` | Triển khai `IRealtimeScopeAuthorizer` kiểm tra `CurrentUser`, `CurrentTenant`, `UserHotelAssignment` & `Hotel` (hỗ trợ cả Host `SystemAdmin` khi `CurrentTenant.Id == null` bằng `DataFilter.Disable<IMultiTenant>()`). |
| `src/BookingHotel.Application/Realtime/NullRealtimeEventPublisher.cs` | Bản fallback no-op gắn `[Dependency(TryRegister = true)]` cho unit/integration tests. |
| `src/BookingHotel.HttpApi/Realtime/BookingHotelRealtimeHub.cs` | SignalR Hub (`[Authorize]`), `OnConnectedAsync` tự vào `user:{id}`, `tenant:{id}` / `host` + nhóm role cấp tenant; `JoinHotelScopeAsync(Guid hotelId)` gọi `IRealtimeScopeAuthorizer` xác minh quyền rồi mới thêm vào `hotel:{hotelId}` và `role:{role}:hotel:{hotelId}`; `LeaveHotelScopeAsync(Guid hotelId)`. |
| `src/BookingHotel.HttpApi/Realtime/SignalRRealtimeEventPublisher.cs` | Triển khai `IRealtimeEventPublisher` dùng `IHubContext<BookingHotelRealtimeHub>`, gắn `IUnitOfWorkManager.Current?.OnCompleted(...)` để phát hậu commit + `try/catch` log cảnh báo non-blocking. |
| `src/BookingHotel.HttpApi.Host/BookingHotelHttpApiHostModule.cs` | Thêm `AddSignalR()`, `AddTransient<IRealtimeEventPublisher, SignalRRealtimeEventPublisher>()`, hỗ trợ `access_token` query string trên `SmartBearer` & `CustomJwtBearer` cho `/signalr-hubs/realtime`, và `endpoints.MapHub<BookingHotelRealtimeHub>("/signalr-hubs/realtime")`. |

### 3.2. Backend — Gắn Event Hooks cho Đủ 8 Phân Hệ

| # | Phân hệ | File Backend cần tích hợp `IRealtimeEventPublisher` | Sự kiện phát ra & Nhóm đích |
|---|---|---|---|
| 1 | **Đặt phòng** | `CustomerBookingAppService.cs`, `ManagerBookingAppService.cs`, `BookingPaymentAppService.cs`, `NoShowProcessingService.cs`, `PendingPaymentExpirationWorker.cs` | `BookingCreated`, `BookingCancelled`, `BookingStatusChanged`, `BookingPaymentUpdated` → `hotel:{hotelId}`, `tenant:{tenantId}`, `user:{customerUserId}` |
| 2 | **Quản lý phòng** | `ManagerRoomAppService.cs`, `FrontdeskRoomRackAppService.cs` | `RoomStatusChanged` (`Occupied`/`Vacant`/`Dirty`/`Clean`), `RoomClosureChanged` → `hotel:{hotelId}` |
| 3 | **Nhận/Trả phòng** | `FrontdeskReservationAppService.cs`, `FrontdeskFolioAppService.cs` | `BookingCheckedIn`, `BookingCheckedOut`, `BookingStayExtended`, `BookingRoomAdded`, `BookingRoomChanged`, `LateCheckoutUpdated`, `RoomStatusChanged` → `hotel:{hotelId}`, `user:{customerUserId}` |
| 4 | **Giá phòng & Rate Plan** | `ManagerRateAppService.cs`, `TenantRatePlanAppService.cs` | `RoomPriceUpdated`, `HotelRatePlanUpdated` → `hotel:{hotelId}`; `RatePlanUpdated` → `tenant:{tenantId}` |
| 5 | **Khách hàng** | `FrontdeskGuestAppService.cs`, `ManagerGuestAppService.cs`, `FrontdeskReservationAppService.cs` | `GuestProfileUpdated` → `hotel:{hotelId}` |
| 6 | **Notification** | `StaffNotificationPublisher.cs`, `CustomerNotificationPublisher.cs` | `StaffNotificationCreated` → `role:{targetRole}:hotel:{hotelId}` / `role:{targetRole}:tenant:{tenantId}` / `host` / `user:{targetUserId}`; `CustomerNotificationCreated` → `user:{customerUserId}` |
| 7 | **Dashboard** | Tự phản ứng từ các sự kiện `Bookings`, `Rooms`, `StayOperations`, `Staff` + bổ sung phát `DashboardMetricsChanged` khi `HotelAppService` tạo/tạm ngưng/kích hoạt chi nhánh | `hotel:{hotelId}`, `tenant:{tenantId}`, `host` |
| 8 | **Quản lý nhân viên** | `IdentityUserManagementAppService.cs`, `UserHotelAssignmentAppService.cs`, `AuthAppService.cs` (khóa brute-force) | `StaffRolesOrHotelsChanged` → `tenant:{tenantId}`, `host`, `user:{targetUserId}`; `StaffAccountLockChanged` (`Metadata["isLocked"] = "true"/"false"`) → `tenant:{tenantId}`, `host`, `user:{targetUserId}` |

### 3.3. Frontend (Angular 22) — Dịch Vụ & Thành Phần Dùng Chung

| File mới / chỉnh sửa | Trách nhiệm |
|---|---|
| `angular/package.json` | Cài đặt `@microsoft/signalr` (chạy `npm install @microsoft/signalr`). |
| `angular/src/app/shared/services/realtime/realtime.models.ts` | TypeScript enum/type khớp 1–1 với `RealtimeEventType`, `RealtimeModules`, `RealtimeEventMessage`, `RealtimeConnectionState`. |
| `angular/src/app/shared/services/realtime/realtime-connection.service.ts` | Singleton quản lý 1 `HubConnection` (`/signalr-hubs/realtime`), `accessTokenFactory` tích hợp `CustomAuthService` (`RM-027`), auto-reconnect (`0, 2000, 5000, 10000, 30000`), tự đồng bộ `JoinHotelScopeAsync`/`LeaveHotelScopeAsync` theo `PropertyContextService.currentHotelId()`, expose `connectionState` signal, `events$`, `reconnected$`, helper `onModules$(modules, debounceMs)`. |
| `angular/src/app/shared/services/realtime/realtime-session-handler.service.ts` | Lắng nghe toàn cục cho `CurrentUser`: (1) `StaffAccountLockChanged` (`isLocked === 'true'`) → hiện toast VI/EN + cưỡng chế `customAuth.logout()` về `/login`; (2) `StaffRolesOrHotelsChanged` → tự làm mới token & tải lại `PropertyContextService`, nếu cơ sở hiện tại bị thu hồi quyền thì báo toast và chuyển cơ sở hợp lệ khác (hoặc đăng xuất nếu hết quyền); (3) toast nhẹ khi mất kết nối / đã kết nối lại. |
| `angular/src/app/shared/components/realtime-status-dot/bh-realtime-status-dot.component.ts` | Chấm trạng thái kết nối nhỏ (`Live` màu xanh / `Đang kết nối lại` màu cam nhấp nháy) gắn trên Topbar 4 Portal quản trị (`Q1`). |
| `angular/src/app/app.component.ts` | Khởi tạo `RealtimeConnectionService` + `RealtimeSessionHandlerService` theo vòng đời đăng nhập. |

### 3.4. Frontend — Tích Hợp 8 Phân Hệ & Smart Polling (`Q3`)

| # | Phân hệ | Component Angular cần tích hợp |
|---|---|---|
| 1 | **Topbar Layouts** | `system-admin-layout`, `tenant-admin-layout`, `hotel-manager-layout`, `receptionist-layout` (gắn `<bh-realtime-status-dot>`) |
| 2 | **Notification (`Q3`)** | `bh-role-notification-bell.component.ts`, `bh-role-notification-list.component.ts`, `customer-notifications-bell.component.ts`, `customer-notifications-page.component.ts` (tắt polling 60s khi `Connected`, bật lại khi mất kết nối, push tức thì + catch-up khi reconnect); `frontdesk-stay-alerts-bell.component.ts` (giữ polling 60s + refresh tức thì khi `StayOperations`/`Bookings`) |
| 3 | **Đặt phòng & Nhận/Trả phòng** | `frontdesk-reservations.component.ts`, `frontdesk-check-in-out.component.ts`, `frontdesk-folios.component.ts`, `room-timeline.component.ts`, `booking-list.component.ts`, `booking-surveillance.component.ts` (`/tenant/bookings`), `my-bookings.component.ts` (silent refresh có debounce 300ms, bảo vệ modal/form đang mở) |
| 4 | **Quản lý phòng** | `room-rack.component.ts`, `room-list.component.ts` |
| 5 | **Giá phòng & Rate Plan** | `rates-management.component.ts`, `tenant-rate-plans.component.ts` |
| 6 | **Khách hàng** | `frontdesk-guests.component.ts`, `guest-list.component.ts` |
| 7 | **Dashboard (4 cấp)** | `frontdesk-dashboard.component.ts`, `manager-dashboard.component.ts`, `tenant-dashboard.component.ts`, `system-dashboard.component.ts` (hoặc trang dashboard admin tương ứng) |
| 8 | **Quản lý nhân viên** | `staff-list.component.ts`, `user-list.component.ts` |

### 3.5. Đa Ngôn Ngữ (i18n VI/EN)

- Bổ sung nhóm khóa `Realtime.*` vào `vi.json` và `en.json`:
  - `Realtime:Status:Live` (`Trực tiếp` / `Live`)
  - `Realtime:Status:Reconnecting` (`Đang kết nối lại...` / `Reconnecting...`)
  - `Realtime:Status:Disconnected` (`Ngoại tuyến` / `Offline`)
  - `Realtime:Toast:ConnectionLost` (`Mất kết nối thời gian thực. Đang tự động kết nối lại...` / `Real-time connection lost. Reconnecting...`)
  - `Realtime:Toast:ConnectionRestored` (`Đã khôi phục kết nối thời gian thực.` / `Real-time connection restored.`)
  - `Realtime:Toast:AccountLocked` (`Tài khoản của bạn đã bị khóa bởi quản trị viên. Phiên làm việc sẽ kết thúc.` / `Your account has been locked by an administrator. Your session will end.`)
  - `Realtime:Toast:HotelAccessRevoked` (`Quyền truy cập cơ sở hiện tại đã thay đổi. Đã chuyển sang cơ sở hợp lệ khác.` / `Access to the current property was changed. Switched to another assigned property.`)
  - `Realtime:Toast:PermissionsUpdated` (`Phân quyền của bạn đã được cập nhật.` / `Your permissions have been updated.`)
- Chạy `npm run sync:i18n` để đồng bộ `fallback-localizations.ts`.

---

## 4. Chiến Lược Kiểm Thử & Xác Minh (Verification Plan)

1. **Backend Unit Tests (`BookingHotel.Domain.Tests`):**
   - `RealtimeGroupNamesTests`: kiểm tra định dạng tên nhóm nhất quán (`host`, `tenant:*`, `hotel:*`, `role:*:hotel:*`, `user:*`).
   - `BookingHotelRealtimeHubTests` / `SignalRRealtimeEventPublisherTests`: kiểm tra chặn `JoinHotelScopeAsync` khi không có quyền `UserHotelAssignment` / sai Tenant, kiểm tra `OnCompleted` post-commit và non-blocking khi Hub ném lỗi.
2. **Frontend Unit Tests (Angular Vitest):**
   - `realtime-connection.service.spec.ts`: kiểm tra lọc theo module, debounce gom bão sự kiện, đổi `currentHotelId` gọi `LeaveHotelScopeAsync` → `JoinHotelScopeAsync`, và chuyển trạng thái `Connected`/`Reconnecting`.
   - `realtime-session-handler.service.spec.ts`: kiểm tra `StaffAccountLockChanged(isLocked=true)` gọi logout + toast, và `StaffRolesOrHotelsChanged` làm mới cơ sở / chuyển cơ sở hợp lệ.
3. **Build & Live Smoke Test:**
   - `dotnet build` (`BookingHotel.HttpApi.Host`, `BookingHotel.Domain.Tests`) → **0 Errors, 0 Warnings**.
   - `dotnet test` → **100% PASS**.
   - `npx ngc -p tsconfig.app.json --noEmit` → **0 Errors**, Angular Vitest → **100% PASS**.
   - Khởi động lại `BookingHotel.HttpApi.Host` và xác minh endpoint negotiate `POST https://localhost:44386/signalr-hubs/realtime/negotiate` hoạt động chuẩn (401 khi không có token, 200 khi có JWT hợp lệ).

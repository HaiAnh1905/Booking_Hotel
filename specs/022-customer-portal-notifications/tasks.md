# Tasks: Hệ Thống Thông Báo Cho Trang Khách Hàng (RM-022)

**Input**: Design documents from `/specs/022-customer-portal-notifications/`  
**Prerequisites**: [plan.md](./plan.md), [spec.md](./spec.md), [research.md](./research.md), [data-model.md](./data-model.md), [contracts/customer-notifications-api.md](./contracts/customer-notifications-api.md), [quickstart.md](./quickstart.md)

**Tests**: Bao gồm Domain Unit Tests theo Hiến pháp Mục V (`BookingHotel.Domain.Tests`) cho các quy tắc nghiệp vụ cốt lõi (chống trùng lặp `DeduplicationKey`, Privacy Guard ẩn dữ liệu nội bộ, chuyển trạng thái `Unread → Read`, và đánh giá 3 mốc nhắc lịch theo múi giờ khách sạn).

**Organization**: Các task được nhóm theo User Story (`US1`–`US4`) theo đúng thứ tự ưu tiên từ `spec.md`, tuân thủ kiến trúc DDD của ABP Framework (`Domain.Shared` → `Domain` → `Application.Contracts` → `Application` → `EntityFrameworkCore` → `HttpApi` → `Angular`).

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Có thể thực hiện song song (khác file, không phụ thuộc task chưa xong)
- **[Story]**: Ánh xạ User Story (`[US1]`, `[US2]`, `[US3]`, `[US4]`)
- Mọi đường dẫn tính từ thư mục gốc repository `BookingHotel/`

---

## Phase 1: Setup (Shared Infrastructure & Localization)

**Purpose**: Khởi tạo các enum dùng chung và bộ khóa bản địa hóa song ngữ Việt – Anh cho toàn bộ 24 sự kiện thông báo & giao diện.

- [x] T001 [P] Create `CustomerNotificationCategory` enum (`Booking = 1`, `Payment = 2`, `Stay = 3`) in `src/BookingHotel.Domain.Shared/Notifications/CustomerNotificationCategory.cs`
- [x] T002 [P] Create `CustomerNotificationSeverity` enum (`Info = 1`, `Warning = 2`, `Critical = 3`) in `src/BookingHotel.Domain.Shared/Notifications/CustomerNotificationSeverity.cs`
- [x] T003 [P] Create `CustomerNotificationEventType` enum with all 24 canonical event codes (`101..107`, `201..205`, `301..309`, `401..403`) in `src/BookingHotel.Domain.Shared/Notifications/CustomerNotificationEventType.cs`
- [x] T004 [P] Add complete Vietnamese localization keys `CustomerNotification:*` (UI labels, categories, severities, empty states, 24 event titles & message templates using `Booking Hotel` spaced brand name) in `src/BookingHotel.Domain.Shared/Localization/BookingHotel/vi.json`
- [x] T005 [P] Add matching English localization keys `CustomerNotification:*` (100% parity with `vi.json`) in `src/BookingHotel.Domain.Shared/Localization/BookingHotel/en.json`
- [x] T006 [P] Sync VI/EN fallback localization entries for `CustomerNotification:*` in `angular/src/app/shared/localization/fallback-localizations.ts`

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Xây dựng nền tảng dữ liệu cấp Host, Domain Service, EF Core Migration, API Contracts và REST Controller.

**⚠️ CRITICAL**: Toàn bộ User Story (`US1`–`US4`) đều phụ thuộc hoàn tất Phase 2.

- [x] T007 Create `CustomerNotification` Aggregate Root (inherits `CreationAuditedAggregateRoot<Guid>`, NO `IMultiTenant`, NO soft delete; constraints: `CustomerUserId` required, `BookingCode` max 64 nullable, `TitleKey` max 128 required, `MessageKey` max 128 required, `ParametersJson` max 2000 required default `"{}"`, `DeduplicationKey` max 200 nullable, `IsRead` default `false`, `ReadAt` nullable, idempotent `MarkAsRead(DateTime utcNow)`) in `src/BookingHotel.Domain/Notifications/CustomerNotification.cs`
- [x] T008 [P] Create `CustomerNotificationPublishRequest` model (whitelisted public parameters only — zero staff/internal fields) and `ICustomerNotificationPublisher` interface (`PublishSafeAsync`) in `src/BookingHotel.Domain/Notifications/CustomerNotificationPublishRequest.cs` and `src/BookingHotel.Domain/Notifications/ICustomerNotificationPublisher.cs`
- [x] T009 Implement `CustomerNotificationDomainService` (event metadata mapping for all 24 `CustomerNotificationEventType` values, `TitleKey`/`MessageKey` resolution, Privacy Guard filtering `ParametersJson` to allowed public keys only, and canonical `DeduplicationKey` builders) in `src/BookingHotel.Domain/Notifications/CustomerNotificationDomainService.cs`
- [x] T010 Register `DbSet<CustomerNotification> CustomerNotifications` in `src/BookingHotel.EntityFrameworkCore/EntityFrameworkCore/BookingHotelDbContext.cs`
- [x] T011 Configure Fluent API table `AppCustomerNotifications` with column constraints (`BookingCode` 64, `TitleKey` 128, `MessageKey` 128, `ParametersJson` 2000, `DeduplicationKey` 200) and 3 indexes (`IX_AppCustomerNotifications_User_Read_Created`, `IX_AppCustomerNotifications_User_Cat_Created`, unique filtered index `UX_AppCustomerNotifications_User_DedupKey` on `(CustomerUserId, DeduplicationKey) WHERE [DeduplicationKey] IS NOT NULL`) in `src/BookingHotel.EntityFrameworkCore/EntityFrameworkCore/BookingHotelDbContextModelCreatingExtensions.cs`
- [x] T012 Generate EF Core migration `Add_Customer_Notifications` in `src/BookingHotel.EntityFrameworkCore/Migrations/` and apply it via `dotnet run --project src/BookingHotel.DbMigrator`
- [x] T013 [P] Create Contracts DTOs (`GetCustomerNotificationsInput` with `[Range(1, 50)]` `MaxResultCount`, `CustomerNotificationDto` excluding `CreatorId`, `CustomerNotificationListResultDto`, `CustomerNotificationUnreadCountDto`, `MarkNotificationReadResultDto`, `MarkAllCustomerNotificationsReadInput`, `MarkAllNotificationsReadResultDto`) in `src/BookingHotel.Application.Contracts/Notifications/Dtos/CustomerNotificationDtos.cs`
- [x] T014 [P] Create `ICustomerNotificationAppService` interface (`GetListAsync`, `GetUnreadCountAsync`, `MarkAsReadAsync`, `MarkAllAsReadAsync`) in `src/BookingHotel.Application.Contracts/Notifications/ICustomerNotificationAppService.cs`
- [x] T015 Implement `CustomerNotificationPublisher` (skips when `CustomerUserId == null || Guid.Empty`, checks existing `DeduplicationKey`, runs inside `IUnitOfWorkManager.Begin(requiresNew: true, isTransactional: true)`, catches and logs any exception as warning so core transactions never fail) in `src/BookingHotel.Application/Notifications/CustomerNotificationPublisher.cs`
- [x] T016 Implement `CustomerNotificationAppService` (`[Authorize]`, `[RemoteService(IsEnabled = false)]`, strict `CurrentUser.GetId()` ownership scoping returning `403` on cross-user `MarkAsReadAsync`, dynamic localization of `Title`/`Message` using `IStringLocalizer<BookingHotelResource>` + `ParametersJson`, ordered by `CreationTime DESC`) in `src/BookingHotel.Application/Notifications/CustomerNotificationAppService.cs`
- [x] T017 Create `CustomerNotificationController` exposing `GET /api/app/customer-notifications`, `GET /api/app/customer-notifications/unread-count`, `POST /api/app/customer-notifications/{id}/read`, `POST /api/app/customer-notifications/read-all` in `src/BookingHotel.HttpApi/Controllers/Notifications/CustomerNotificationController.cs`
- [x] T018 [P] Write foundational Domain Unit Tests verifying `CustomerNotification.MarkAsRead` idempotency, Privacy Guard stripping forbidden internal keys, and deterministic `DeduplicationKey` generation in `test/BookingHotel.Domain.Tests/Notifications/CustomerNotificationDomainServiceTests.cs`

**Checkpoint**: Backend notification storage, publisher, dynamic VI/EN localization, REST API và unit tests nền tảng sẵn sàng.

---

## Phase 3: User Story 1 — Xem nhanh Thông báo qua Chuông trên Thanh Điều hướng Khách hàng (Priority: P1) 🎯 MVP

**Goal**: Hiển thị Chuông Thông báo Khách hàng (kèm bộ đếm chưa đọc & hộp xem nhanh 10 mục mới nhất) cho tài khoản `Customer`, đồng thời ẩn chuông khách hàng với nhân viên và hiển thị chuông theo vai trò nhân viên (`Receptionist` → Chuông RM-020; vai trò khác → ẩn).

**Independent Test**: Đăng nhập với `Customer` có 3 thông báo chưa đọc → thấy huy hiệu `3` màu `#990000`, mở hộp xem nhanh thấy tối đa 10 mục phân biệt đã đọc/chưa đọc, đánh dấu đã đọc hoạt động; đăng nhập `Receptionist` ở `/` → ẩn chuông khách hàng và thấy Chuông Cảnh báo Lưu trú RM-020; đăng nhập `HotelManager`/`Admin` hoặc khách vãng lai → ẩn chuông.

### Implementation for User Story 1

- [x] T019 [P] [US1] Create TypeScript enums & DTO interfaces matching Backend contracts in `angular/src/app/public/models/customer-notification.models.ts`
- [x] T020 [P] [US1] Create `CustomerNotificationService` (typed HTTP calls to `GET /api/app/customer-notifications`, `GET /unread-count`, `POST /{id}/read`, `POST /read-all`) in `angular/src/app/public/services/customer-notification.service.ts`
- [x] T021 [P] [US1] Create `CustomerNotificationsRefreshService` (`providedIn: 'root'`, `refresh$` Subject) in `angular/src/app/public/services/customer-notifications-refresh.service.ts`
- [x] T022 [US1] Build `CustomerNotificationsBellComponent` logic (Standalone, `OnPush`, Signals, 60s visibility-aware polling via `merge(timer(0, 60000), refreshBus.refresh$)` with silent network error handling, `99+` badge formatting, open/close dropdown with `openChange` output, click-outside & Escape handling, mark single/all read, relative time formatting, deep-link click navigating to `/my-bookings?bookingId=...`) in `angular/src/app/public/components/customer-notifications-bell/customer-notifications-bell.component.ts`
- [x] T023 [P] [US1] Build `CustomerNotificationsBellComponent` template (bell icon, `#990000` unread badge, dropdown header with Mark All Read button, 10-item list distinguishing unread/read & severity, `BhEmptyStateComponent`, "View all" link to `/notifications`, zero hardcoded text) in `angular/src/app/public/components/customer-notifications-bell/customer-notifications-bell.component.html`
- [x] T024 [P] [US1] Style `CustomerNotificationsBellComponent` following Customer Portal Concept (`#990000` primary, `#000000` dark neutral, responsive dropdown width on mobile) in `angular/src/app/public/components/customer-notifications-bell/customer-notifications-bell.component.scss`
- [x] T025 [US1] Integrate role-based bell switching in `angular/src/app/layout/customer/customer-layout.component.ts` and `angular/src/app/layout/customer/customer-layout.component.html` (`Customer` → `<bh-customer-notifications-bell>`; `Receptionist` → `<bh-frontdesk-stay-alerts-bell [hotelId]="receptionistHotelId()">` resolved via `FrontdeskService.getAssignedHotels()`; `SystemAdmin`/`TenantAdmin`/`HotelManager` & guests → hidden; coordinate `isNotificationMenuOpen` with `has-open-menu`)

**Checkpoint**: User Story 1 (MVP) hoạt động độc lập đầy đủ trên toàn bộ Trang Khách hàng.

---

## Phase 4: User Story 2 — Tự động Phát sinh Thông báo 21 Sự kiện Vòng đời & Điều hướng sâu (Priority: P1)

**Goal**: Tự động phát sinh đầy đủ 21 sự kiện vòng đời Đặt phòng, Thanh toán/Hoàn tiền và Biến động lưu trú tới đúng chủ đơn (ẩn dữ liệu nội bộ, không chặn giao dịch lõi) và tự động mở chi tiết đúng đơn khi khách bấm vào thông báo.

**Independent Test**: Tạo đơn `PendingPayment`, thanh toán online thành công, Lễ tân Check-in / Gia hạn / Đặt thêm phòng / Duyệt Late Check-out / Hoàn tất Check-out → kiểm tra tài khoản `Customer` nhận đủ thông báo tương ứng, không lộ ghi chú nội bộ, bấm thông báo tự đánh dấu đã đọc và tự mở modal chi tiết đúng đơn trên `/my-bookings`.

### Implementation for User Story 2

- [x] T026 [US2] Emit customer notifications `#101` (`BookingConfirmedCreated`), `#102` (`BookingPendingPaymentCreated`), `#105` (`BookingCancelledByCustomer`), and `#204` (`RefundPendingRecorded` when cancelled with pending refund) via `ICustomerNotificationPublisher` in `src/BookingHotel.Application/PublicBookings/CustomerBookingAppService.cs`
- [x] T027 [US2] Emit customer notifications `#201` (`OnlinePaymentSucceeded`) and `#202` (`OnlinePaymentFailed`) in `CompleteSimulatedPaymentAsync`, `VerifyReturnAsync`, and `HandleVnPayIpnAsync` (deduplicated by `transactionId`) in `src/BookingHotel.Application/Payments/BookingPaymentAppService.cs`
- [x] T028 [US2] Emit customer notification `#104` (`BookingCancelledPaymentExpired`) for each expired booking with `GuestId != null` in `src/BookingHotel.Application/Payments/PendingPaymentExpirationWorker.cs`
- [x] T029 [US2] Emit Frontdesk booking & payment customer notifications `#103` (`BookingConfirmedByHotel`), `#106` (`BookingCancelledByHotel`), `#107` (`BookingMarkedNoShow`), `#203` (`FrontdeskPaymentSettled`), `#204` (`RefundPendingRecorded`), and `#205` (`RefundCompleted` for both cancellation & early check-out refunds) in `src/BookingHotel.Application/Frontdesk/FrontdeskReservationAppService.cs`
- [x] T030 [US2] Emit Frontdesk stay lifecycle customer notifications `#301` (`CheckedInStandard`), `#302` (`CheckedInEarly`), `#303` (`RoomReassigned` when `CheckedIn`), `#304` (`StayExtended`), `#305` (`RoomAddedSameBooking`), `#306` (`RoomAddedLinkedBooking`), `#307` (`LateCheckOutApproved`), `#308` (`LateCheckOutCancelled`), and `#309` (`CheckedOutCompleted`) — strictly excluding staff notes/names/waiver reasons — in `src/BookingHotel.Application/Frontdesk/FrontdeskReservationAppService.cs`
- [x] T031 [P] [US2] Emit Manager booking customer notifications `#103` (`BookingConfirmedByHotel`), `#106` (`BookingCancelledByHotel` on `RejectAsync`), and `#107` (`BookingMarkedNoShow`) in `src/BookingHotel.Application/Manager/Bookings/ManagerBookingAppService.cs`
- [x] T032 [P] [US2] Emit Emergency Closure cancellation notification `#106` (`BookingCancelledByHotel`) when emergency room closure cancels a guest booking in `src/BookingHotel.Application/Manager/Rooms/RoomAppService.cs`
- [x] T033 [US2] Support deep-link query param `?bookingId=...` in `MyBookingsComponent` (auto-open detail modal on init/param change, clean URL param after opening, and call `refreshBus.triggerRefresh()` after customer self-cancellation) in `angular/src/app/public/booking/my-bookings/my-bookings.component.ts`
- [x] T034 [P] [US2] Trigger `CustomerNotificationsRefreshService.triggerRefresh()` after successful booking creation in `angular/src/app/public/booking/booking-checkout/booking-checkout.component.ts`
- [x] T035 [P] [US2] Trigger `CustomerNotificationsRefreshService.triggerRefresh()` after online payment completion/return in `angular/src/app/public/booking/booking-payment-return/booking-payment-return.component.ts` and `angular/src/app/public/booking/simulated-payment-gateway/simulated-payment-gateway.component.ts`

**Checkpoint**: Toàn bộ 21 sự kiện vòng đời phát sinh thông báo tự động và điều hướng sâu `/my-bookings?bookingId=...` hoạt động thông suốt.

---

## Phase 5: User Story 3 — Nhắc lịch Chủ động theo Thời gian thực của Cơ sở Khách sạn (Priority: P2)

**Goal**: Tự động đánh giá và phát sinh idempotent 3 mốc nhắc lịch theo `Hotel.TimeZoneId` (`#401` đơn chờ thanh toán còn `≤ 30 phút`, `#402` đơn `Confirmed` sắp Check-in `≤ 24 giờ`, `#403` đơn `CheckedIn` sắp Check-out `≤ 2 giờ`) với 0% trùng lặp và tự cập nhật khi đơn gia hạn/duyệt trả muộn.

**Independent Test**: Chuẩn bị 3 đơn thỏa 3 mốc nhắc lịch → gọi `GET /api/app/customer-notifications/unread-count` nhiều lần → xác nhận mỗi mốc chỉ sinh đúng 01 thông báo; khi đơn gia hạn ngày trả phòng mới, mốc nhắc trả phòng mới được sinh đúng 1 lần theo `DeduplicationKey` mới.

### Implementation for User Story 3

- [x] T036 [US3] Implement pure reminder candidate evaluation (`EvaluateReminders`: `#401` remaining `≤ 30 min`, `#402` within `≤ 24 hours` of `StandardCheckInTime` in `Hotel.TimeZoneId`, `#403` within `≤ 2 hours` of effective check-out `ApprovedLateCheckOutTime ?? StandardCheckOutTime` in `Hotel.TimeZoneId`, generating exact `DeduplicationKey` per `data-model.md`) in `src/BookingHotel.Domain/Notifications/CustomerNotificationDomainService.cs`
- [x] T037 [US3] Wire on-demand idempotent reminder evaluation (querying active `PendingPayment`/`Confirmed`/`CheckedIn` bookings of `CurrentUser.GetId()` with `IDataFilter.Disable<IMultiTenant>()` and publishing missing reminders safely) into `GetListAsync` and `GetUnreadCountAsync` in `src/BookingHotel.Application/Notifications/CustomerNotificationAppService.cs`
- [x] T038 [P] [US3] Add Domain Unit Tests for all 3 reminder windows (`≤ 30m`, `≤ 24h`, `≤ 2h`), hotel timezone conversion, skipped cancelled/completed bookings, and new `DeduplicationKey` after extend-stay/late-checkout (EC-07) in `test/BookingHotel.Domain.Tests/Notifications/CustomerNotificationDomainServiceTests.cs`

**Checkpoint**: Cả 3 mốc nhắc lịch chủ động hoạt động chính xác theo múi giờ khách sạn và chống trùng lặp tuyệt đối.

---

## Phase 6: User Story 4 — Trang Trung tâm Thông báo (`/notifications`) với Bộ lọc, Phân trang & Đánh dấu Đã đọc (Priority: P2)

**Goal**: Cung cấp trang Trung tâm Thông báo đầy đủ tại `/notifications` cho phép lọc theo trạng thái (`Tất cả`/`Chưa đọc`), lọc theo nhóm (`Đặt phòng`/`Thanh toán`/`Lưu trú & Nhắc lịch`), phân trang, đánh dấu đã đọc từng mục hoặc tất cả (không có nút xóa).

**Independent Test**: Mở `/notifications` (đã đăng nhập) → thử lọc `Chưa đọc`, lọc nhóm `Thanh toán`, chuyển trang, bấm `Đánh dấu tất cả đã đọc` → bộ đếm trên Header về `0`, bộ lọc `Chưa đọc` hiện Empty State chuẩn, đổi ngôn ngữ VI ↔ EN toàn bộ nội dung cập nhật theo ngôn ngữ mới.

### Implementation for User Story 4

- [x] T039 [US4] Build `CustomerNotificationsPageComponent` logic (Standalone, `OnPush`, Signals, pagination `pageSize = 15`, status filter `All`/`Unread`, category filter `All`/`Booking`/`Payment`/`Stay` using `BhSearchableSelectComponent`, mark single read + deep-link to `/my-bookings?bookingId=...`, mark all read updating `CustomerNotificationsRefreshService`, dynamic reload on language switch via `SessionStateService.getLanguage$()`) in `angular/src/app/public/notifications/customer-notifications-page/customer-notifications-page.component.ts`
- [x] T040 [P] [US4] Build `CustomerNotificationsPageComponent` template (header with unread counter & Mark All Read button, filter bar with `BhSearchableSelectComponent` — 0 native `<select>`, notification cards with severity/category badges & read action, pagination controls, `BhLoadingSpinnerComponent`, `BhEmptyStateComponent`, zero hardcoded text) in `angular/src/app/public/notifications/customer-notifications-page/customer-notifications-page.component.html`
- [x] T041 [P] [US4] Style `CustomerNotificationsPageComponent` matching Customer Portal Concept (`#990000` & `#000000`, crisp card hierarchy, mobile responsive) in `angular/src/app/public/notifications/customer-notifications-page/customer-notifications-page.component.scss`
- [x] T042 [US4] Register `/notifications` route protected by `customerAuthGuard` under `CustomerLayoutComponent` children in `angular/src/app/app.routes.ts`
- [x] T043 [US4] Add `/notifications` menu link (visible only for `Customer` role `!hasManagementRole`) in User Dropdown and Mobile Drawer of `angular/src/app/layout/customer/customer-layout.component.html`

**Checkpoint**: Toàn bộ 4 User Stories hoạt động độc lập và liên kết liền mạch.

---

## Phase 7: Polish & Cross-Cutting Concerns

**Purpose**: Kiểm chứng chất lượng toàn diện, tuân thủ Hiến pháp, chạy test/build và cập nhật trạng thái roadmap.

- [x] T044 Audit zero hardcoded text across all new/modified `.html`, `.ts`, `.cs` files, confirm 100% VI/EN parity in `vi.json`, `en.json`, `fallback-localizations.ts`, and verify 0 native `<select>` elements in `angular/src/app/public/`
- [x] T045 Run `dotnet test test/BookingHotel.Domain.Tests/BookingHotel.Domain.Tests.csproj` and full Backend build `dotnet build BookingHotel.slnx` verifying 0 Errors and 0 Warnings in RM-022 code
- [x] T046 Run Angular strict TypeScript check `npx ngc -p tsconfig.app.json --noEmit` inside `angular/` verifying 0 Errors
- [x] T047 Execute validation scenarios from `specs/022-customer-portal-notifications/quickstart.md` and update `RM-022` completion status & verification notes in `../docs/roadmap.md`

---

## Dependencies & Execution Order

### Phase Dependencies

- **Phase 1 (Setup)**: Bắt đầu ngay lập tức — toàn bộ `T001`–`T006` chạy song song.
- **Phase 2 (Foundational)**: Phụ thuộc Phase 1 (`T001`–`T003`) — **CHẶN** toàn bộ User Stories `US1`–`US4`.
- **Phase 3 (`US1` — P1 MVP)**, **Phase 4 (`US2` — P1)**, **Phase 5 (`US3` — P2)**, **Phase 6 (`US4` — P2)**: Đều mở khóa ngay sau Phase 2; khuyến nghị triển khai tuần tự `US1 → US2 → US3 → US4` hoặc song song Backend (`US2`/`US3`) với Frontend (`US1`/`US4`).
- **Phase 7 (Polish)**: Chạy sau khi hoàn tất tất cả User Stories.

### Parallel Opportunities

```text
# Phase 1 (song song 100%):
T001 + T002 + T003 + T004 + T005 + T006

# Phase 2 (các nhóm song song sau T007):
- T008 || T013 || T014
- Sau T012 + T016: T017 || T018

# Phase 3 (US1):
- T019 || T020 || T021
- T023 || T024 (cùng lúc sau/với T022)

# Phase 4 (US2):
- T026 || T027 || T028 || T031 || T032 (các AppService/Worker khác file)
- T034 || T035 (Frontend refresh triggers)

# Phase 6 (US4):
- T040 || T041 (template & styles)
```

---

## Implementation Strategy

### MVP First (User Story 1 + 2)
1. Hoàn tất **Phase 1** (Enums & Localization) + **Phase 2** (Entity, Migration, Publisher, AppService, Controller, Unit Tests).
2. Hoàn tất **Phase 3 (US1)** → Chuông thông báo theo vai trò & hộp xem nhanh hoạt động ngay trên Trang Khách hàng.
3. Hoàn tất **Phase 4 (US2)** → Đủ 21 sự kiện vòng đời phát sinh tự động & deep-link `/my-bookings?bookingId=...`.
4. Tiếp tục **Phase 5 (US3)** (3 mốc nhắc lịch chủ động) và **Phase 6 (US4)** (Trung tâm Thông báo `/notifications`).
5. Kết thúc bằng **Phase 7** (Audit i18n, `dotnet test`, `dotnet build`, `ngc --noEmit`, cập nhật `docs/roadmap.md`).

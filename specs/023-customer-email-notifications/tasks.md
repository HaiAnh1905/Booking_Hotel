# Tasks: Hệ Thống Thông Báo Khách Hàng Qua Email (RM-023)

**Input**: Design documents from `/specs/023-customer-email-notifications/`  
**Prerequisites**: [plan.md](./plan.md), [spec.md](./spec.md), [research.md](./research.md), [data-model.md](./data-model.md), [contracts/customer-email-logs-api.md](./contracts/customer-email-logs-api.md), [quickstart.md](./quickstart.md)

**Tests**: Bao gồm Domain Unit Tests (`BookingHotel.Domain.Tests`) cho quy tắc lọc 22/24 sự kiện email trọng yếu, kiểm tra email hợp lệ, chính sách retry `1m → 5m → 15m` và chuyển trạng thái `Pending → Sent/Failed/Skipped/Resend`.

**Organization**: Các task được nhóm theo User Story (`US1`–`US4`) theo đúng thứ tự DDD của ABP Framework (`Domain.Shared` → `Domain` → `Application.Contracts` → `Application` → `EntityFrameworkCore` → `HttpApi` → `HttpApi.Host`).

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Có thể thực hiện song song (khác file, không phụ thuộc task chưa xong)
- **[Story]**: Ánh xạ User Story (`[US1]`, `[US2]`, `[US3]`, `[US4]`)
- Mọi đường dẫn tính từ thư mục gốc repository `BookingHotel/`

---

## Phase 1: Setup (Shared Enum & Email Localization)

**Purpose**: Khởi tạo enum trạng thái gửi email và bổ sung khóa bản địa hóa song ngữ Việt – Anh cho khung Email HTML chuẩn thương hiệu `Booking Hotel`.

- [x] T001 [P] Create `CustomerEmailDeliveryStatus` enum (`Pending = 1`, `Sent = 2`, `Failed = 3`, `Skipped = 4`) in `src/BookingHotel.Domain.Shared/Notifications/CustomerEmailDeliveryStatus.cs`
- [x] T002 [P] Add Vietnamese email template localization keys `CustomerEmail:*` (CTA button, booking code label, automated footer with spaced `Booking Hotel` brand name, support notice) in `src/BookingHotel.Domain.Shared/Localization/BookingHotel/vi.json`
- [x] T003 [P] Add matching English email template localization keys `CustomerEmail:*` (100% parity with `vi.json`) in `src/BookingHotel.Domain.Shared/Localization/BookingHotel/en.json`

---

## Phase 2: Foundational (Outbox Entity, Domain Service, Migration & Queue Service)

**Purpose**: Xây dựng nền tảng Transactional Outbox (`CustomerEmailLog`), Domain Service, Migration và Dịch vụ xếp hàng gửi email an toàn không chặn.

**⚠️ CRITICAL**: Toàn bộ User Stories (`US1`–`US4`) phụ thuộc hoàn tất Phase 2.

- [x] T004 Create `CustomerEmailLog` Aggregate Root (inherits `CreationAuditedAggregateRoot<Guid>`, NO `IMultiTenant`, NO soft delete; constraints: `RecipientEmail` max 256 required, `BookingCode` max 64 nullable, `Language` max 10 required default `"vi"`, `Subject` max 256 required, `HtmlBody` required, `DeduplicationKey` max 200 nullable, `Status` default `Pending`, `RetryCount` default `0`, `LastError` max 1000 nullable; domain methods `MarkSent`, `MarkRetryOrFailed`, `MarkSkipped`, `ResetForResend`) in `src/BookingHotel.Domain/Notifications/CustomerEmailLog.cs`
- [x] T005 [P] Create `CustomerEmailPrebuiltRequest` model and `ICustomerEmailNotificationService` contract (`EnqueueEventSafeAsync`, `EnqueuePrebuiltSafeAsync`) in `src/BookingHotel.Domain/Notifications/CustomerEmailPrebuiltRequest.cs` and `src/BookingHotel.Domain/Notifications/ICustomerEmailNotificationService.cs`
- [x] T006 Implement `CustomerEmailDomainService` (22/24 `IsEmailEligible` filter excluding `OnlinePaymentFailed = 202` and `CheckedInStandard = 301`, `IsValidEmail`, retry backoff calculation `1m → 5m → 15m` with `MaxRetryCount = 3`, `BuildEmailDedupKey`, `ShouldSkipStaleReminder` for EC-05) in `src/BookingHotel.Domain/Notifications/CustomerEmailDomainService.cs`
- [x] T007 Register `DbSet<CustomerEmailLog> CustomerEmailLogs` and Fluent API mapping (`AppCustomerEmailLogs` table, column max lengths, `IX_AppCustomerEmailLogs_Status_NextAttempt`, `IX_AppCustomerEmailLogs_Booking_Created`, unique filtered index `UX_AppCustomerEmailLogs_DedupKey` on `DeduplicationKey WHERE [DeduplicationKey] IS NOT NULL`) in `src/BookingHotel.EntityFrameworkCore/EntityFrameworkCore/BookingHotelDbContext.cs`
- [x] T008 Generate EF Core migration `Add_Customer_Email_Logs` in `src/BookingHotel.EntityFrameworkCore/Migrations/` and apply it via `BookingHotel.DbMigrator`
- [x] T009 Implement `CustomerEmailTemplateBuilder` (responsive HTML email wrapper in `#990000` & `#000000`, spaced `Booking Hotel` header/footer, bilingual VI/EN localization via `IStringLocalizer<BookingHotelResource>` with `CultureInfo`, strict `WebUtility.HtmlEncode` XSS protection on all dynamic values, CTA button linking to `{ClientUrl}/my-bookings?bookingId={bookingId}`) in `src/BookingHotel.Application/Notifications/CustomerEmailTemplateBuilder.cs`
- [x] T010 Implement `CustomerEmailNotificationService` (resolves `RecipientEmail` from explicit param → `Booking.GuestEmail` → `IdentityUser.Email`, validates email, skips non-eligible events, checks `DeduplicationKey`, runs inside `RequiresNew` UoW wrapped in `try/catch` so core operations never fail) in `src/BookingHotel.Application/Notifications/CustomerEmailNotificationService.cs`
- [x] T011 [P] Write comprehensive Domain Unit Tests covering 22/24 eligibility filter, email format validation, `1m → 5m → 15m` retry backoff & `Failed` transition after 3 attempts, `ResetForResend`, and stale reminder skip logic in `test/BookingHotel.Domain.Tests/Notifications/CustomerEmailDomainServiceTests.cs`

**Checkpoint**: Outbox storage, HTML template builder, non-blocking enqueue service và unit tests nền tảng sẵn sàng.

---

## Phase 3: User Story 1 & 2 — Hợp nhất Email Đặt phòng Mới (`RM-015`) & Tự động Gửi Email cho 19 Sự kiện Vòng đời Trọng yếu (Priority: P1) 🎯 MVP

**Goal**: Chuyển email xác nhận đặt phòng chi tiết (`RM-015`) sang Outbox (tránh gửi trùng) và tự động xếp hàng email cho toàn bộ 19 sự kiện vòng đời đặt phòng, thanh toán/hoàn tiền và biến động lưu trú trọng yếu (bỏ qua `#202` và `#301`).

**Independent Test**: Tạo đơn mới (`#101`/`#102`) → đúng 01 bản ghi `AppCustomerEmailLogs` dùng mẫu chi tiết `RM-015` có nút CTA; chạy `OnlinePaymentFailed` (`#202`) & `CheckedInStandard` (`#301`) → 0 bản ghi email; chạy `OnlinePaymentSucceeded` (`#201`), `StayExtended` (`#304`), `RoomAddedSameBooking` (`#305`), `LateCheckOutApproved` (`#307`), `CheckedOutCompleted` (`#309`) → mỗi sự kiện tạo đúng 01 bản ghi email chuẩn `Booking Hotel`, 0 dữ liệu nội bộ.

### Implementation for User Stories 1 & 2

- [x] T012 [US1] Enhance `BookingConfirmationEmailBuilder.Build` to accept optional `bookingDetailUrl` and render a `#990000` CTA button linking to `/my-bookings?bookingId=...` in `src/BookingHotel.Application/PublicBookings/BookingConfirmationEmailBuilder.cs`
- [x] T013 [US1] Replace synchronous `_emailSender.SendAsync` in `CustomerBookingAppService.CreateAsync` with `ICustomerEmailNotificationService.EnqueuePrebuiltSafeAsync` (using `DeduplicationKey = "email:booking-created:{bookingId:N}"`) so `#101`/`#102` get async retry, logging, and zero duplicate confirmation emails in `src/BookingHotel.Application/PublicBookings/CustomerBookingAppService.cs`
- [x] T014 [US2] Bridge `CustomerNotificationPublisher.PublishSafeAsync` to automatically enqueue eligible transactional emails via `ICustomerEmailNotificationService.EnqueueEventSafeAsync` (reusing the same `DeduplicationKey` prefixed with `email:`, preserving `#101`/`#102` dedup with `T013`, and supporting bookings with valid email) in `src/BookingHotel.Application/Notifications/CustomerNotificationPublisher.cs`

**Checkpoint**: Toàn bộ 19 sự kiện vòng đời trọng yếu tự động xếp hàng gửi email chuẩn thương hiệu, không chặn giao dịch lõi và không gửi trùng.

---

## Phase 4: User Story 3 — Tiến trình Nhắc lịch Tự động Nền theo Múi giờ Khách sạn (Priority: P2)

**Goal**: Chủ động gửi email nhắc lịch nền cho 3 mốc thời gian (`≤ 30 phút` hết hạn thanh toán, `≤ 24 giờ` nhận phòng với EC-02 guard, `≤ 2 giờ` trả phòng tiêu chuẩn/trả muộn đã duyệt theo `Hotel.TimeZoneId`) ngay cả khi khách ngoại tuyến.

**Independent Test**: Chạy `CustomerEmailReminderWorker.EvaluateAndEnqueueRemindersAsync` 2 lần liên tiếp trên 3 đơn thỏa ngưỡng → lần 1 tạo đúng 3 bản ghi email nhắc lịch, lần 2 tạo 0 bản ghi trùng lặp.

### Implementation for User Story 3

- [x] T015 [US3] Implement `CustomerEmailReminderWorker` (`BackgroundService`, configurable interval default 5 minutes via `CustomerEmail:ReminderIntervalMinutes`, queries active `PendingPayment`/`Confirmed`/`CheckedIn` bookings with `IDataFilter.Disable<IMultiTenant>()`, reuses `CustomerNotificationDomainService.EvaluateReminders`, skips `ReminderUpcomingCheckIn` if booking created `< 2 hours` ago per EC-02, enqueues email reminders idempotently) in `src/BookingHotel.Application/Notifications/CustomerEmailReminderWorker.cs`

---

## Phase 5: User Story 4 — Hàng đợi Gửi SMTP Bất đồng bộ có Retry & API Tra cứu/Gửi lại cho Quản trị (Priority: P2)

**Goal**: Xử lý gửi SMTP bất đồng bộ định kỳ 30s kèm bỏ qua nhắc lịch lỗi thời (`EC-05`), retry 3 lần (`1m → 5m → 15m`), và cung cấp API nội bộ cho System Admin tra cứu `CustomerEmailLog` và gửi lại bản ghi thất bại.

**Independent Test**: Mô phỏng lỗi SMTP → `CustomerEmailDeliveryWorker` tăng `RetryCount` 1→2→3 rồi chuyển `Failed`; gọi `GET /api/app/admin/customer-email-logs` và `POST /api/app/admin/customer-email-logs/{id}/resend` bằng System Admin → chuyển lại `Pending`.

### Implementation for User Story 4

- [x] T016 [US4] Implement `CustomerEmailDeliveryWorker` (`BackgroundService`, configurable interval default 30 seconds via `CustomerEmail:DeliveryIntervalSeconds` & `CustomerEmail:Enabled`, processes up to 20 `Pending` records where `NextAttemptAt <= Clock.Now`, checks EC-05 stale booking status for reminder events → `Skipped`, sends via `IEmailSender.SendAsync`, updates `Sent` or `MarkRetryOrFailed`) in `src/BookingHotel.Application/Notifications/CustomerEmailDeliveryWorker.cs`
- [x] T017 [US4] Register `CustomerEmailDeliveryWorker` and `CustomerEmailReminderWorker` via `AddHostedService` in `src/BookingHotel.HttpApi.Host/BookingHotelHttpApiHostModule.cs`
- [x] T018 [P] [US4] Create Admin DTOs (`GetCustomerEmailLogsInput` with `[Range(1, 100)]`, `CustomerEmailLogDto`) and `ICustomerEmailLogAppService` in `src/BookingHotel.Application.Contracts/Notifications/Dtos/CustomerEmailLogDtos.cs` and `src/BookingHotel.Application.Contracts/Notifications/ICustomerEmailLogAppService.cs`
- [x] T019 [US4] Implement `CustomerEmailLogAppService` (`[Authorize(Roles = "admin,SystemAdmin")]`, `[RemoteService(IsEnabled = false)]`, `GetListAsync` with filters, `ResendAsync` resetting `Failed` → `Pending`) in `src/BookingHotel.Application/Notifications/CustomerEmailLogAppService.cs`
- [x] T020 [US4] Create `CustomerEmailLogController` exposing `GET /api/app/admin/customer-email-logs` and `POST /api/app/admin/customer-email-logs/{id}/resend` in `src/BookingHotel.HttpApi/Controllers/Notifications/CustomerEmailLogController.cs`

---

## Phase 6: Polish & Verification

**Purpose**: Kiểm chứng chất lượng build, unit tests, migration và cập nhật roadmap.

- [x] T021 Run `dotnet test test/BookingHotel.Domain.Tests/BookingHotel.Domain.Tests.csproj` verifying 100% PASS (existing + new `CustomerEmailDomainServiceTests`)
- [x] T022 Rebuild `BookingHotel.HttpApi.Host` verifying 0 Errors and 0 Warnings in RM-023 code, and restart Backend server if running
- [x] T023 Update `RM-023` status to `xong` with verification summary in `../docs/roadmap.md`

---

## Dependencies & Execution Order

- **Phase 1 (T001–T003)** chạy song song 100%.
- **Phase 2 (T004–T011)** chặn các Phase 3–5; trong đó `T005`, `T011` song song sau `T004`.
- **Phase 3 (T012–T014)**, **Phase 4 (T015)**, **Phase 5 (T016–T020)** có thể triển khai nối tiếp hoặc song song ngay sau Phase 2.
- **Phase 6 (T021–T023)** chạy sau cùng để nghiệm thu.

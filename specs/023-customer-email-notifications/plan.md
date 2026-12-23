# Implementation Plan: Hệ Thống Thông Báo Khách Hàng Qua Email (RM-023)

**Branch**: `023-customer-email-notifications` | **Date**: 2026-12-08 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `/specs/023-customer-email-notifications/spec.md`

---

## Summary

Mở rộng hệ thống thông báo `RM-022` sang kênh **Email giao dịch & nhắc lịch tự động nền** theo kiến trúc **Transactional Outbox**:
1. **Domain & EF Core**: Thực thể cấp Host `CustomerEmailLog` (`AppCustomerEmailLogs` + Unique Filtered Index `UX_AppCustomerEmailLogs_DedupKey`), enum `CustomerEmailDeliveryStatus` (`Pending`, `Sent`, `Failed`, `Skipped`), và `CustomerEmailDomainService` (quy tắc chọn 22/24 sự kiện trọng yếu, kiểm tra email hợp lệ, chính sách retry `1m → 5m → 15m`, chuyển trạng thái `MarkSent`/`MarkRetryOrFailed`/`MarkSkipped`/`ResetForResend`).
2. **Templates & Outbox Enqueue**:
   - Giữ nguyên biên nhận chi tiết đầy đủ từ `BookingConfirmationEmailBuilder` (`RM-015`, bổ sung nút CTA `/my-bookings?bookingId=...`) cho sự kiện Đặt phòng mới (`#101`, `#102`) và chuyển sang hàng đợi `ICustomerEmailNotificationService.EnqueuePrebuiltSafeAsync` để loại bỏ hoàn toàn gửi SMTP đồng bộ cũ & chống gửi trùng.
   - Xây dựng `CustomerEmailTemplateBuilder` tạo Email HTML responsive chuẩn thương hiệu `Booking Hotel` (`#990000` & `#000000`), song ngữ VI/EN, mã hóa `WebUtility.HtmlEncode` chống XSS và gắn nút CTA `/my-bookings?bookingId=...` cho 20 sự kiện còn lại; tích hợp tự động vào `CustomerNotificationPublisher` (`RM-022`) để không phải lặp code ở các AppService.
3. **Background Workers & Admin API**:
   - `CustomerEmailDeliveryWorker` (30s): xử lý hàng đợi `Pending`, kiểm tra `EC-05` bỏ qua email nhắc lịch lỗi thời, gửi qua `IEmailSender` và retry tối đa 3 lần.
   - `CustomerEmailReminderWorker` (5m): quét nền các đơn hoạt động theo `Hotel.TimeZoneId`, tái sử dụng `CustomerNotificationDomainService.EvaluateReminders` (+ guard EC-02) và xếp hàng email nhắc lịch ngay cả khi khách ngoại tuyến.
   - `CustomerEmailLogAppService` & `CustomerEmailLogController` (`/api/app/admin/customer-email-logs`): API nội bộ cho System Admin tra cứu nhật ký & gửi lại bản ghi thất bại (không cần màn hình UI riêng).

---

## Technical Context

**Language/Version**: C# / .NET 10 (ABP Framework 10.7)  
**Primary Dependencies**: Volo.Abp (DDD, EF Core, Emailing `IEmailSender`, Localization, UoW, Authorization), `Microsoft.Extensions.Hosting.BackgroundService`  
**Storage**: SQL Server via EF Core Code-First Migration (`AppCustomerEmailLogs` table ở cấp Host)  
**Testing**: xUnit + Shouldly (`BookingHotel.Domain.Tests`), `dotnet build`  
**Target Platform**: ASP.NET Core API Host (`BookingHotel.HttpApi.Host`) — thuần Backend (không thay đổi Angular)  
**Project Type**: Backend Extension (ABP Multi-layer + Hosted Background Workers)  
**Performance Goals**: 0ms độ trễ SMTP trên giao dịch đặt phòng/thanh toán/Lễ tân; email giao dịch gửi đi < 60s (chu kỳ delivery worker 30s)  
**Constraints**: Zero Hardcoded Text (song ngữ VI/EN), Zero Mock Data, `Booking Hotel` tách rời, HTML-encoded chống XSS, ẩn tuyệt đối dữ liệu nội bộ khách sạn, retry tối đa 3 lần (`1m → 5m → 15m`), 0% gửi trùng lặp  
**Scale/Scope**: 1 Entity mới (`CustomerEmailLog`), 1 Enum mới (`CustomerEmailDeliveryStatus`), 1 Domain Service (`CustomerEmailDomainService`), 1 Template Builder (`CustomerEmailTemplateBuilder`), 1 Queue Service, 2 Hosted Workers, 1 Admin Controller (2 endpoints), Unit Tests.

---

## Constitution Check

| Nguyên tắc Hiến pháp | Pre-Design | Post-Design | Ghi chú tuân thủ |
| --- | --- | --- | --- |
| I. Kiến trúc phân lớp DDD & ABP Framework | PASS | PASS | Tách rõ `Domain.Shared` → `Domain` → `Application.Contracts` → `Application` → `EntityFrameworkCore` → `HttpApi` → `HttpApi.Host`. |
| II. Contract-First & Bảo mật Mặc định | PASS | PASS | Admin API có DTO validation (`[Range]`) và `[Authorize(Roles = "admin,SystemAdmin")]`. |
| III. EF Core Migrations qua `DbMigrator` | PASS | PASS | Migration `Add_Customer_Email_Logs` áp dụng qua `BookingHotel.DbMigrator`. |
| IV. Chuẩn hóa Angular & Thin Presentation | PASS | PASS | Thuần Backend (Clarifications Q3 không dựng UI riêng). |
| V. Đa ngôn ngữ (i18n), Zero Fixed Text & Unit Tests | PASS | PASS | Toàn bộ tiêu đề, nhãn, nút CTA trong Email lấy từ `vi.json` & `en.json`; viết đầy đủ unit test Domain cho 22/24 filter, retry backoff, email validation & state machine. |
| VI. Backend-Authoritative | PASS | PASS | 100% xử lý, xếp hàng, nhắc lịch và gửi SMTP tại Backend. |
| VII. Concept Thiết kế & Hệ Màu Khách hàng | PASS | PASS | Email HTML dùng đúng hệ màu Khách hàng Đỏ sẫm (`#990000`) & Đen (`#000000`). |
| VIII. Quy chuẩn Tên Thương hiệu `Booking Hotel` | PASS | PASS | Tiêu đề `[Booking Hotel]`, header & footer đều viết cách rời `Booking Hotel`. |
| IX. Bảo mật Đăng nhập & Phiên | PASS | PASS | Không ảnh hưởng luồng đăng nhập; CTA điều hướng tới `/my-bookings?bookingId=...` được bảo vệ bởi `customerAuthGuard`. |
| X. Zero Mock / Fake Data | PASS | PASS | 100% dữ liệu thực từ SQL Server. |
| XI. Đánh dấu Trường Bắt buộc | PASS | PASS | N/A (thuần Backend). |

**Gate Result**: **PASS (11/11 nguyên tắc, 0 vi phạm)**.

---

## Project Structure

### Documentation (this feature)

```text
BookingHotel/specs/023-customer-email-notifications/
├── spec.md
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   └── customer-email-logs-api.md
├── checklists/
│   └── requirements.md
└── tasks.md                                  # (/speckit.tasks)
```

### Source Code (repository root: `BookingHotel/`)

```text
src/
├── BookingHotel.Domain.Shared/
│   ├── Notifications/
│   │   └── CustomerEmailDeliveryStatus.cs
│   └── Localization/BookingHotel/
│       ├── vi.json                                     # + keys CustomerEmail:* (CTA, footer, labels)
│       └── en.json                                     # + keys CustomerEmail:* (CTA, footer, labels)
├── BookingHotel.Domain/
│   └── Notifications/
│       ├── CustomerEmailLog.cs                         # Host-level Outbox & Delivery Log Aggregate Root
│       ├── CustomerEmailPrebuiltRequest.cs
│       ├── ICustomerEmailNotificationService.cs
│       └── CustomerEmailDomainService.cs               # 22-event filter, email validation, retry backoff, dedup
├── BookingHotel.Application.Contracts/
│   └── Notifications/
│       ├── ICustomerEmailLogAppService.cs
│       └── Dtos/
│           └── CustomerEmailLogDtos.cs
├── BookingHotel.Application/
│   ├── Notifications/
│   │   ├── CustomerEmailTemplateBuilder.cs             # Unified responsive HTML email builder (VI/EN, XSS-safe)
│   │   ├── CustomerEmailNotificationService.cs         # Non-blocking Outbox enqueue + email/language resolution
│   │   ├── CustomerEmailDeliveryWorker.cs              # 30s Outbox processor + EC-05 stale guard + 3x retry
│   │   ├── CustomerEmailReminderWorker.cs              # 5m proactive reminder scanner (Hotel.TimeZoneId + EC-02)
│   │   ├── CustomerEmailLogAppService.cs               # Admin GetList + Resend
│   │   └── CustomerNotificationPublisher.cs            # Auto-enqueue email for eligible events (RM-022 bridge)
│   └── PublicBookings/
│       ├── BookingConfirmationEmailBuilder.cs          # + optional CTA button /my-bookings?bookingId=...
│       └── CustomerBookingAppService.cs                # Route #101/#102 email through Outbox (no direct SMTP)
├── BookingHotel.EntityFrameworkCore/
│   ├── EntityFrameworkCore/
│   │   └── BookingHotelDbContext.cs                    # + DbSet<CustomerEmailLog> + 3 indexes
│   └── Migrations/
│       └── *_Add_Customer_Email_Logs.cs
├── BookingHotel.HttpApi/
│   └── Controllers/Notifications/
│       └── CustomerEmailLogController.cs               # /api/app/admin/customer-email-logs
└── BookingHotel.HttpApi.Host/
    └── BookingHotelHttpApiHostModule.cs                # + AddHostedService<CustomerEmailDeliveryWorker/ReminderWorker>

test/
└── BookingHotel.Domain.Tests/
    └── Notifications/
        └── CustomerEmailDomainServiceTests.cs          # Unit tests: 22/24 filter, retry backoff, validation, states
```

**Structure Decision**: Mở rộng trực tiếp trong namespace `BookingHotel.Notifications` của `RM-022`, giữ cấu trúc ABP phân lớp gọn gàng và không tạo thêm project mới.

---

## Complexity Tracking

> Không có vi phạm Hiến pháp cần biện minh.

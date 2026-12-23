# Research & Architectural Decisions: Hệ Thống Thông Báo Khách Hàng Qua Email (RM-023)

**Feature**: `023-customer-email-notifications`  
**Date**: 2026-12-08  
**Spec**: [spec.md](./spec.md)

---

## Decision 1: Kiến trúc Transactional Outbox (`CustomerEmailLog`) Cấp Host

- **Decision**: Tạo thực thể `CustomerEmailLog` (kế thừa `CreationAuditedAggregateRoot<Guid>`, cấp Host không gắn `IMultiTenant`) đóng vai trò đồng thời là **Hàng đợi gửi email (Outbox)** và **Nhật ký đối soát gửi email (Delivery Log)**.
- **Rationale**:
  - Tách biệt hoàn toàn việc gửi SMTP khỏi giao dịch đặt phòng/thanh toán/Lễ tân (BR-003): thao tác lõi chỉ xếp bản ghi `Pending` vào DB (trong `RequiresNew` UoW non-blocking) nên độ trễ = 0ms đối với SMTP và 0% nguy cơ rollback giao dịch lõi.
  - Bảo vệ chống gửi trùng lặp ở tầng CSDL bằng Unique Filtered Index `UX_AppCustomerEmailLogs_DedupKey` trên `DeduplicationKey WHERE DeduplicationKey IS NOT NULL` (BR-002).
  - Cung cấp sẵn dữ liệu đối soát (`Status`, `RetryCount`, `NextAttemptAt`, `SentAt`, `LastError`) cho API Quản trị hệ thống (FR-006).
- **Alternatives considered**:
  - Gửi `IEmailSender.SendAsync` trực tiếp trong từng AppService → Bị loại vì gây chậm HTTP request, không có retry khi SMTP lỗi tạm thời, và không có nhật ký đối soát.

---

## Decision 2: Tái sử dụng Điểm Phát sinh Sự kiện `RM-022` & Hợp nhất Mẫu `RM-015`

- **Decision**:
  1. **22 sự kiện email trọng yếu** (Clarifications Q1): `CustomerEmailDomainService.IsEmailEligible(eventType)` cho phép 22/24 sự kiện và loại trừ đúng 2 sự kiện (`OnlinePaymentFailed = 202`, `CheckedInStandard = 301`).
  2. **Đặt phòng mới (`#101`, `#102` — Clarifications Q2)**: `CustomerBookingAppService.CreateAsync` dựng nội dung chi tiết đầy đủ bằng `BookingConfirmationEmailBuilder` (bổ sung nút CTA `/my-bookings?bookingId=...`) rồi gọi `ICustomerEmailNotificationService.EnqueuePrebuiltAsync(...)` với `DeduplicationKey = "email:booking-created:{bookingId:N}"`, thay thế hoàn toàn lời gọi `_emailSender.SendAsync` đồng bộ cũ.
  3. **20 sự kiện còn lại**: `CustomerNotificationPublisher.PublishSafeAsync` tự động xếp hàng email thông qua `ICustomerEmailNotificationService.EnqueueEventAsync(...)` (có hỗ trợ cả đơn khách vãng lai có email hợp lệ `RecipientEmail` ngay cả khi `CustomerUserId == null`), dựng HTML chuẩn thương hiệu `Booking Hotel` (`#990000` & `#000000`) bằng `CustomerEmailTemplateBuilder` với `WebUtility.HtmlEncode` chống XSS (EC-06) và Privacy Guard từ `RM-022` (BR-004).
- **Rationale**:
  - Không phải nhân đôi 15–20 điểm gọi trong tất cả AppService; mọi sự kiện vòng đời đã được gắn ở `RM-022` tự động có thêm kênh Email với `DeduplicationKey` chống trùng lặp tuyệt đối.
- **Alternatives considered**:
  - Gọi riêng lẻ `IEmailQueue` lặp lại ở từng method trong `FrontdeskReservationAppService` → Bị loại vì dễ bỏ sót và lặp code.

---

## Decision 3: Hai BackgroundService Độc lập (`DeliveryWorker` & `ReminderWorker`)

- **Decision**: Đăng ký 2 `BackgroundService` trong `BookingHotelHttpApiHostModule` (cùng mẫu với `PendingPaymentExpirationWorker` và `ComplaintSlaCheckWorker`):
  1. `CustomerEmailDeliveryWorker` (chu kỳ mặc định `30 giây`, cấu hình qua `CustomerEmail:DeliveryIntervalSeconds`):
     - Lấy lô `Pending` (tối đa `20` thư/lượt) có `NextAttemptAt <= Clock.Now`.
     - Kiểm tra tính hợp lệ trước khi gửi đối với email nhắc lịch (`EC-05`): nếu đơn đã `Cancelled`/`Completed`/`NoShow` hoặc đơn `PendingPayment` đã `Paid`, chuyển sang `Skipped` thay vì gửi thư lỗi thời.
     - Gọi `IEmailSender.SendAsync(recipient, subject, htmlBody, isBodyHtml: true)`. Thành công → `Sent` (`SentAt = Clock.Now`); lỗi → tăng `RetryCount` (`1 → +1m`, `2 → +5m`, `3 → +15m`), quá `3` lần → `Failed` kèm `LastError`.
  2. `CustomerEmailReminderWorker` (chu kỳ mặc định `5 phút`, cấu hình qua `CustomerEmail:ReminderIntervalMinutes`):
     - Quét các đơn `PendingPayment`/`Confirmed`/`CheckedIn` đang hoạt động (tắt `IMultiTenant`), tái sử dụng `CustomerNotificationDomainService.EvaluateReminders(...)` theo `Hotel.TimeZoneId` (BR-006), áp dụng guard EC-02 (bỏ qua nhắc sắp nhận phòng nếu đơn mới tạo dưới 2 giờ) và xếp hàng email nhắc lịch idempotent.
- **Rationale**:
  - Đảm bảo khách hàng nhận được email nhắc lịch ngay cả khi không mở trình duyệt (SC-003) và email giao dịch được gửi dưới 60 giây trong điều kiện bình thường (SC-001).
- **Alternatives considered**:
  - Dùng Hangfire/Quartz ngoài → Bị loại vì hệ thống đã có sẵn mô hình `BackgroundService` chuẩn nhẹ, không cần thêm hạ tầng mới.

---

## Decision 4: Cấu hình URL CTA & Ngôn ngữ Email

- **Decision**:
  - Đọc `App:ClientUrl` (đã có sẵn trong `appsettings.json`, ví dụ `http://localhost:4200`) để tạo liên kết CTA `{ClientUrl}/my-bookings?bookingId={bookingId}`.
  - Khi xếp hàng từ HTTP request của khách hàng, ghi nhận `Language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName` (`"en"` hoặc `"vi"`); khi chạy từ Worker nền hoặc Lễ tân, mặc định `"vi"`.
  - Hỗ trợ cờ `CustomerEmail:Enabled` (mặc định `true`) và xử lý êm ái nếu chưa cấu hình SMTP thực ở môi trường dev (EC-03).
- **Rationale**:
  - 100% tương thích cấu hình ABP hiện hữu, không hardcode domain hay văn bản cứng.

# API & Internal Contracts: Hệ Thống Thông Báo Khách Hàng Qua Email (RM-023)

**Feature**: `023-customer-email-notifications`  
**Date**: 2026-12-08  

---

## 1. Internal Backend Service Contract (`ICustomerEmailNotificationService`)

Đặt tại `BookingHotel.Domain/Notifications/ICustomerEmailNotificationService.cs`:

```csharp
public interface ICustomerEmailNotificationService
{
    Task EnqueueEventSafeAsync(CustomerNotificationPublishRequest request, string? recipientEmail = null, string? language = null);
    Task EnqueuePrebuiltSafeAsync(CustomerEmailPrebuiltRequest request);
}
```

- Tự động bỏ qua nếu sự kiện không nằm trong 22 sự kiện email trọng yếu (`!CustomerEmailDomainService.IsEmailEligible(eventType)`).
- Tự động giải quyết `RecipientEmail` (ưu tiên `recipientEmail` truyền vào → `Booking.GuestEmail` → `IdentityUser.Email`), kiểm tra định dạng hợp lệ bằng `MailAddress`.
- Chạy trong `RequiresNew` UoW + `try/catch` (non-blocking, BR-003).

---

## 2. Admin Internal API Contract (`CustomerEmailLogController`)

**Base Route**: `/api/app/admin/customer-email-logs`  
**Auth Policy**: `[Authorize(Roles = "admin,SystemAdmin")]` (chỉ Quản trị hệ thống nội bộ — không dựng UI ở phiên bản này theo Clarifications Q3).

### 2.1. Tra cứu Nhật ký Gửi Email

- **Endpoint**: `GET /api/app/admin/customer-email-logs`
- **Query (`GetCustomerEmailLogsInput`)**:
  - `bookingId`: `Guid?`
  - `bookingCode`: `string?`
  - `recipientEmail`: `string?`
  - `status`: `CustomerEmailDeliveryStatus?`
  - `eventType`: `CustomerNotificationEventType?`
  - `skipCount`: `int` (default `0`, `>= 0`)
  - `maxResultCount`: `int` (default `20`, `[Range(1, 100)]`)
- **Response (`200 OK` — `PagedResultDto<CustomerEmailLogDto>`)**: trả danh sách bản ghi (`Id`, `BookingId`, `BookingCode`, `RecipientEmail`, `EventType`, `Language`, `Subject`, `Status`, `RetryCount`, `NextAttemptAt`, `SentAt`, `LastError`, `CreationTime`).

### 2.2. Kích hoạt Gửi lại Bản ghi Thất bại

- **Endpoint**: `POST /api/app/admin/customer-email-logs/{id}/resend`
- **Behavior**:
  - Chỉ cho phép khi `Status == Failed` (nếu không → `400 BusinessException("BookingHotel:EmailLogNotFailed")`).
  - Đặt lại `Status = Pending`, `RetryCount = 0`, `NextAttemptAt = Clock.Now`, `LastError = null` để `CustomerEmailDeliveryWorker` gửi lại ở chu kỳ kế tiếp.
- **Response (`200 OK` — `CustomerEmailLogDto`)**.

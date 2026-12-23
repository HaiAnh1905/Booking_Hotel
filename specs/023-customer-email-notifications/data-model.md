# Data Model: Hệ Thống Thông Báo Khách Hàng Qua Email (RM-023)

**Feature**: `023-customer-email-notifications`  
**Date**: 2026-12-08  
**Spec**: [spec.md](./spec.md)

---

## 1. Enum (`BookingHotel.Domain.Shared/Notifications/CustomerEmailDeliveryStatus.cs`)

| Name | Value | Mô tả |
| --- | --- | --- |
| `Pending` | `1` | Đang chờ gửi hoặc chờ thử lại sau lỗi tạm thời |
| `Sent` | `2` | Đã gửi thành công tới máy chủ SMTP |
| `Failed` | `3` | Đã thất bại sau khi hết số lần thử tối đa (`3` lần) |
| `Skipped` | `4` | Bỏ qua vì không còn phù hợp (ví dụ: email nhắc lịch nhưng đơn đã hủy/đã thanh toán trước khi kịp gửi) |

---

## 2. Entity Schema (`BookingHotel.Domain/Notifications/CustomerEmailLog.cs`)

Kế thừa: `CreationAuditedAggregateRoot<Guid>` (cấp Host, KHÔNG `IMultiTenant`, KHÔNG Soft Delete).

| Field | C# Type | SQL Constraints | Mô tả |
| --- | --- | --- | --- |
| `Id` | `Guid` | PK | Định danh bản ghi email |
| `CustomerUserId` | `Guid?` | NULL | Tài khoản khách hàng (nullable cho khách vãng lai có email hợp lệ) |
| `RecipientEmail` | `string` | `NVARCHAR(256)` NOT NULL | Địa chỉ email người nhận |
| `BookingId` | `Guid?` | NULL | Mã đơn đặt phòng liên quan |
| `BookingCode` | `string?` | `NVARCHAR(64)` NULL | Mã đặt phòng công khai |
| `HotelTenantId` | `Guid?` | NULL | TenantId chuỗi khách sạn (metadata) |
| `HotelId` | `Guid?` | NULL | Cơ sở khách sạn liên quan |
| `EventType` | `CustomerNotificationEventType` | INT NOT NULL | Loại sự kiện (22 giá trị hợp lệ từ `RM-022`) |
| `Language` | `string` | `NVARCHAR(10)` NOT NULL (default `"vi"`) | Ngôn ngữ biên soạn (`"vi"` / `"en"`) |
| `Subject` | `string` | `NVARCHAR(256)` NOT NULL | Tiêu đề email (đã mã hóa sạch, mang prefix `[Booking Hotel]`) |
| `HtmlBody` | `string` | `NVARCHAR(MAX)` NOT NULL | Nội dung HTML responsive chuẩn thương hiệu `Booking Hotel` |
| `DeduplicationKey` | `string?` | `NVARCHAR(200)` NULL | Khóa chống gửi trùng lặp |
| `Status` | `CustomerEmailDeliveryStatus` | INT NOT NULL (default `Pending`) | Trạng thái gửi hiện tại |
| `RetryCount` | `int` | INT NOT NULL (default `0`) | Số lần đã thử gửi thất bại (`0..3`) |
| `NextAttemptAt` | `DateTime?` | DATETIME2 NULL | Thời điểm thử gửi kế tiếp (UTC) |
| `SentAt` | `DateTime?` | DATETIME2 NULL | Thời điểm gửi thành công (UTC) |
| `LastError` | `string?` | `NVARCHAR(1000)` NULL | Thông báo lỗi gần nhất (rút gọn an toàn) |
| `CreationTime` | `DateTime` | DATETIME2 NOT NULL | Thời điểm xếp hàng (UTC, kế thừa ABP) |

### Indexes (`BookingHotelDbContext.cs`)

- Bảng: `AppCustomerEmailLogs`
- `IX_AppCustomerEmailLogs_Status_NextAttempt`: `(Status, NextAttemptAt)` — tối ưu truy vấn lô `Pending` của `CustomerEmailDeliveryWorker`.
- `IX_AppCustomerEmailLogs_Booking_Created`: `(BookingId, CreationTime DESC)` — tối ưu tra cứu lịch sử gửi email theo đơn đặt phòng.
- `UX_AppCustomerEmailLogs_DedupKey`: UNIQUE `(DeduplicationKey)` với filter `[DeduplicationKey] IS NOT NULL` — bảo đảm 0% gửi trùng lặp (BR-002).

---

## 3. State Transitions & Retry Policy

```text
[Pending (RetryCount=0, NextAttemptAt=now)]
    ├──(SMTP OK)───────────────────────────► [Sent (SentAt=now)]
    ├──(Stale reminder EC-05)──────────────► [Skipped (LastError=reason)]
    └──(SMTP Error, RetryCount < 3)────────► [Pending (RetryCount+1, NextAttemptAt=now + 1m/5m/15m)]
    └──(SMTP Error, RetryCount >= 3)───────► [Failed (LastError=error)]
                                                 │
                                                 └──(Admin Manual Resend)──► [Pending (RetryCount=0, NextAttemptAt=now)]
```

### Danh sách 22 Sự kiện Email Hợp lệ (FR-001 & Clarifications Q1)

- **Bật Email (22)**: `101`, `102` (mẫu chi tiết `RM-015` qua hàng đợi), `103`, `104`, `105`, `106`, `107`, `201`, `203`, `204`, `205`, `302`, `303`, `304`, `305`, `306`, `307`, `308`, `309`, `401`, `402`, `403`.
- **Tắt Email — Chỉ In-App `RM-022` (2)**: `202` (`OnlinePaymentFailed`), `301` (`CheckedInStandard`).

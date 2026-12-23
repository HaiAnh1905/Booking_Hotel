# Data Model: Hệ Thống Thông Báo Cho Trang Khách Hàng (RM-022)

**Feature**: `022-customer-portal-notifications`  
**Date**: 2026-12-08  
**Spec**: [spec.md](./spec.md)

---

## 1. Enums (`BookingHotel.Domain.Shared/Notifications/`)

### 1.1. `CustomerNotificationCategory`

| Name | Value | Localization Key | Mô tả |
| --- | --- | --- | --- |
| `Booking` | `1` | `::CustomerNotification:Category:Booking` | Đặt phòng & Xác nhận |
| `Payment` | `2` | `::CustomerNotification:Category:Payment` | Thanh toán, Công nợ & Hoàn tiền |
| `Stay` | `3` | `::CustomerNotification:Category:Stay` | Lưu trú & Nhắc lịch |

### 1.2. `CustomerNotificationSeverity`

| Name | Value | Localization Key | Màu / Nhấn UI |
| --- | --- | --- | --- |
| `Info` | `1` | `::CustomerNotification:Severity:Info` | Trung tính / Đen (`#1e293b`) |
| `Warning` | `2` | `::CustomerNotification:Severity:Warning` | Vàng hổ phách (`#d97706`) |
| `Critical` | `3` | `::CustomerNotification:Severity:Critical` | Đỏ sẫm thương hiệu (`#990000`) |

### 1.3. `CustomerNotificationEventType` (24 sự kiện chuẩn hóa)

| # | Enum Name | Value | Category | Default Severity |
| --- | --- | --- | --- | --- |
| 1 | `BookingConfirmedCreated` | `101` | `Booking` | `Info` |
| 2 | `BookingPendingPaymentCreated` | `102` | `Booking` | `Warning` |
| 3 | `BookingConfirmedByHotel` | `103` | `Booking` | `Info` |
| 4 | `BookingCancelledPaymentExpired` | `104` | `Booking` | `Critical` |
| 5 | `BookingCancelledByCustomer` | `105` | `Booking` | `Info` |
| 6 | `BookingCancelledByHotel` | `106` | `Booking` | `Critical` |
| 7 | `BookingMarkedNoShow` | `107` | `Booking` | `Critical` |
| 8 | `OnlinePaymentSucceeded` | `201` | `Payment` | `Info` |
| 9 | `OnlinePaymentFailed` | `202` | `Payment` | `Warning` |
| 10 | `FrontdeskPaymentSettled` | `203` | `Payment` | `Info` |
| 11 | `RefundPendingRecorded` | `204` | `Payment` | `Info` |
| 12 | `RefundCompleted` | `205` | `Payment` | `Info` |
| 13 | `CheckedInStandard` | `301` | `Stay` | `Info` |
| 14 | `CheckedInEarly` | `302` | `Stay` | `Info` |
| 15 | `RoomReassigned` | `303` | `Stay` | `Info` |
| 16 | `StayExtended` | `304` | `Stay` | `Info` |
| 17 | `RoomAddedSameBooking` | `305` | `Stay` | `Info` |
| 18 | `RoomAddedLinkedBooking` | `306` | `Stay` | `Info` |
| 19 | `LateCheckOutApproved` | `307` | `Stay` | `Info` |
| 20 | `LateCheckOutCancelled` | `308` | `Stay` | `Warning` |
| 21 | `CheckedOutCompleted` | `309` | `Stay` | `Info` |
| 22 | `ReminderPaymentExpiringSoon` | `401` | `Stay` | `Critical` |
| 23 | `ReminderUpcomingCheckIn` | `402` | `Stay` | `Info` |
| 24 | `ReminderUpcomingCheckOut` | `403` | `Stay` | `Warning` |

---

## 2. Entity Schema (`BookingHotel.Domain/Notifications/CustomerNotification.cs`)

Kế thừa: `CreationAuditedAggregateRoot<Guid>` (KHÔNG triển khai `IMultiTenant`, không hỗ trợ Soft Delete để bảo toàn lịch sử đối soát theo Clarifications Q4).

| Field | C# Type | SQL Constraints | Mô tả |
| --- | --- | --- | --- |
| `Id` | `Guid` | PK | Định danh thông báo |
| `CustomerUserId` | `Guid` | NOT NULL | Chủ sở hữu tài khoản khách hàng (`Booking.GuestId`) |
| `BookingId` | `Guid?` | NULL | Mã đơn đặt phòng liên quan (dùng cho deep-link `/my-bookings?bookingId=...`) |
| `BookingCode` | `string?` | `NVARCHAR(64)` NULL | Mã đặt phòng công khai để hiển thị/tra cứu nhanh |
| `HotelTenantId` | `Guid?` | NULL | TenantId của chuỗi khách sạn phát sinh đơn (metadata tham chiếu) |
| `HotelId` | `Guid?` | NULL | Cơ sở khách sạn liên quan |
| `Category` | `CustomerNotificationCategory` | INT NOT NULL | Nhóm thông báo (`Booking`, `Payment`, `Stay`) |
| `EventType` | `CustomerNotificationEventType` | INT NOT NULL | Loại sự kiện chi tiết (`101..403`) |
| `Severity` | `CustomerNotificationSeverity` | INT NOT NULL | Mức độ ưu tiên (`Info`, `Warning`, `Critical`) |
| `TitleKey` | `string` | `NVARCHAR(128)` NOT NULL | Khóa bản địa hóa tiêu đề (ví dụ `CustomerNotification:Title:StayExtended`) |
| `MessageKey` | `string` | `NVARCHAR(128)` NOT NULL | Khóa bản địa hóa nội dung |
| `ParametersJson` | `string` | `NVARCHAR(2000)` NOT NULL (default `{}`) | JSON chứa tham số công khai (`bookingCode`, `hotelName`, `dates`, `amount`, `rooms`,...) |
| `DeduplicationKey` | `string?` | `NVARCHAR(200)` NULL | Khóa chống trùng lặp theo `(CustomerUserId, DeduplicationKey)` |
| `IsRead` | `bool` | BIT NOT NULL (default `false`) | Trạng thái đã đọc |
| `ReadAt` | `DateTime?` | DATETIME2 NULL | Thời điểm khách đánh dấu đã đọc (UTC) |
| `CreationTime` | `DateTime` | DATETIME2 NOT NULL | Thời điểm tạo thông báo (UTC, kế thừa ABP) |
| `CreatorId` | `Guid?` | NULL | Người kích hoạt (kế thừa ABP — **KHÔNG** trả ra DTO cho khách) |

### Indexes (`BookingHotelDbContextModelCreatingExtensions`)

- Bảng: `AppCustomerNotifications` (prefix `BookingHotelConsts.DbTablePrefix`).
- `IX_AppCustomerNotifications_User_Read_Created`: `(CustomerUserId, IsRead, CreationTime DESC)` — tối ưu truy vấn hộp xem nhanh, bộ lọc trạng thái và đếm số chưa đọc.
- `IX_AppCustomerNotifications_User_Cat_Created`: `(CustomerUserId, Category, CreationTime DESC)` — tối ưu bộ lọc theo nhóm tại Trung tâm Thông báo.
- `UX_AppCustomerNotifications_User_DedupKey`: UNIQUE `(CustomerUserId, DeduplicationKey)` với filter `[DeduplicationKey] IS NOT NULL` — bảo đảm 0% thông báo trùng lặp ở tầng CSDL (BR-003).

---

## 3. Domain Rules & State Transitions

### 3.1. State Machine

```text
[Created: IsRead = false, ReadAt = null]
        │
        │ MarkAsRead(utcNow)
        ▼
[Read: IsRead = true, ReadAt = utcNow]   (Idempotent: gọi lại không đổi ReadAt)
```

- Không hỗ trợ chuyển ngược `Read → Unread` và không hỗ trợ xóa bản ghi (Clarifications Q4).

### 3.2. Quy tắc `DeduplicationKey` cho 24 Sự kiện

| Nhóm | Công thức `DeduplicationKey` | Mục đích |
| --- | --- | --- |
| Tạo đơn (`101`, `102`) | `booking-created:{bookingId}` | 1 thông báo tạo đơn duy nhất |
| Xác nhận / Hủy / No-Show (`103`–`107`) | `booking-status:{eventType}:{bookingId}` | Không lặp khi xử lý lại trạng thái |
| Thanh toán online (`201`, `202`) | `payment-tx:{eventType}:{transactionId}` | Chống trùng lặp khi vừa chạy Return URL vừa chạy IPN webhook |
| Thu tiền quầy (`203`) | `frontdesk-paid:{bookingId}:{transactionId}` | Mỗi lượt thu tiền phát sinh đúng 1 thông báo |
| Chờ hoàn / Đã hoàn (`204`, `205`) | `refund:{eventType}:{bookingId}:{amount}` | Hỗ trợ cả hoàn tiền hủy đơn lẫn hoàn tiền trả phòng sớm |
| Check-in / Check-out (`301`, `302`, `309`) | `stay-lifecycle:{eventType}:{bookingId}` | 1 lần duy nhất mỗi đơn |
| Đổi phòng (`303`) | `room-reassigned:{bookingId}:{fromRoom}:{toRoom}:{utcTicks}` | Ghi nhận từng lần đổi phòng thực tế |
| Gia hạn (`304`) | `stay-extended:{bookingId}:{extensionId}` | Ghi nhận từng lần gia hạn |
| Thêm phòng (`305`, `306`) | `room-added:{bookingId}:{additionId}` | Ghi nhận từng lần đặt thêm phòng |
| Late Check-out (`307`, `308`) | `late-checkout:{eventType}:{bookingId}:{approvedTimeOrCancelledAt}` | Ghi nhận duyệt / hủy trả phòng muộn |
| Nhắc sắp hết hạn thanh toán (`401`) | `rem-pay-exp:{bookingId}:{paymentExpiresAtUtc:yyyyMMddHHmm}` | Tối đa 1 lần cho phiên giữ chỗ đó |
| Nhắc sắp nhận phòng (`402`) | `rem-checkin:{bookingId}:{checkInDate:yyyyMMdd}` | Tối đa 1 lần cho ngày nhận phòng đó |
| Nhắc sắp trả phòng (`403`) | `rem-checkout:{bookingId}:{effectiveCheckOutLocal:yyyyMMddHHmm}` | Tự hỗ trợ nhắc lại nếu đổi sang mốc gia hạn / Late Check-out mới (EC-07) |

### 3.3. Quy tắc Lọc Dữ liệu Công khai (Privacy Guard — BR-002)

- `ParametersJson` CHỈ cho phép các khóa chuẩn hóa công khai: `bookingCode`, `hotelName`, `hotelAddress`, `roomTypeName`, `roomNumbers`, `oldRoomNumber`, `newRoomNumber`, `checkInDate`, `checkOutDate`, `newCheckOutDate`, `standardCheckInTime`, `effectiveCheckOutTime`, `nightsCount`, `roomsCount`, `amount`, `outstandingAmount`, `refundAmount`, `paymentExpiresAt`, `linkedBookingCode`, `publicReason`.
- Tuyệt đối KHÔNG truyền hay lưu: `CreatorId` vào DTO, tên nhân viên Lễ tân/Quản lý, `InternalNotes`, `EarlyCheckInWaivedReason`, `LateCheckOutWaivedReason`, `OperationalApprovalTicket`, hay thông tin khách khác.

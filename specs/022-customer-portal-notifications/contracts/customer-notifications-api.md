# API & UI Contracts: Hệ Thống Thông Báo Cho Trang Khách Hàng (RM-022)

**Feature**: `022-customer-portal-notifications`  
**Date**: 2026-12-08  
**Base Route**: `/api/app/customer-notifications`  
**Auth Policy**: `[Authorize]` (bắt buộc đăng nhập; mọi thao tác lọc cứng theo `CurrentUser.GetId()`).

---

## 1. REST Endpoints (`CustomerNotificationController`)

### 1.1. Lấy danh sách thông báo có lọc & phân trang

- **Endpoint**: `GET /api/app/customer-notifications`
- **Query Parameters (`GetCustomerNotificationsInput`)**:
  - `category`: `CustomerNotificationCategory?` (`1 = Booking`, `2 = Payment`, `3 = Stay`, bỏ trống = Tất cả)
  - `isRead`: `bool?` (`false` = Chưa đọc, `true` = Đã đọc, bỏ trống = Tất cả)
  - `skipCount`: `int` (mặc định `0`, `>= 0`)
  - `maxResultCount`: `int` (mặc định `10`, phạm vi `1..50`)
  - `evaluateReminders`: `bool` (mặc định `true` — tự động đánh giá idempotent 3 mốc nhắc lịch trước khi trả danh sách)
- **Response (`200 OK` — `CustomerNotificationListResultDto`)**:
  ```json
  {
    "totalCount": 24,
    "unreadCount": 3,
    "items": [
      {
        "id": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
        "bookingId": "9a12b34c-5678-4012-a345-678901234567",
        "bookingCode": "BK-20261208-0042",
        "category": 3,
        "eventType": 304,
        "severity": 1,
        "title": "Gia hạn lưu trú thành công",
        "message": "Đơn BK-20261208-0042 tại Booking Hotel Sài Gòn đã được gia hạn đến 12/12/2026 (+2 đêm). Công nợ cần thanh toán: 2.400.000 ₫.",
        "isRead": false,
        "readAt": null,
        "creationTime": "2026-12-08T07:30:00Z"
      }
    ]
  }
  ```
- **Error Responses**: `401 Unauthorized` (chưa đăng nhập).

---

### 1.2. Lấy số lượng thông báo chưa đọc (Polling nhẹ 60s)

- **Endpoint**: `GET /api/app/customer-notifications/unread-count`
- **Behavior**:
  - Tự động đánh giá idempotent 3 mốc nhắc lịch (`ReminderPaymentExpiringSoon`, `ReminderUpcomingCheckIn`, `ReminderUpcomingCheckOut`) cho các đơn đang hoạt động thuộc `CurrentUser.GetId()` rồi đếm tổng số thông báo có `IsRead == false`.
- **Response (`200 OK` — `CustomerNotificationUnreadCountDto`)**:
  ```json
  {
    "unreadCount": 3
  }
  ```

---

### 1.3. Đánh dấu 01 thông báo là Đã đọc

- **Endpoint**: `POST /api/app/customer-notifications/{id}/read`
- **Behavior**:
  - Tìm thông báo theo `id`. Nếu không tồn tại → `404 Not Found`.
  - Nếu `notification.CustomerUserId != CurrentUser.GetId()` → `403 Forbidden` (chống IDOR, BR-001).
  - Nếu `IsRead == false` → cập nhật `IsRead = true`, `ReadAt = Clock.Now`. Nếu đã đọc → giữ nguyên (idempotent).
- **Response (`200 OK` — `MarkNotificationReadResultDto`)**:
  ```json
  {
    "id": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
    "isRead": true,
    "readAt": "2026-12-08T07:35:12Z",
    "unreadCount": 2
  }
  ```

---

### 1.4. Đánh dấu tất cả thông báo là Đã đọc

- **Endpoint**: `POST /api/app/customer-notifications/read-all`
- **Body (`MarkAllCustomerNotificationsReadInput`, tùy chọn)**:
  ```json
  {
    "category": null
  }
  ```
- **Behavior**:
  - Cập nhật `IsRead = true`, `ReadAt = Clock.Now` cho toàn bộ thông báo `IsRead == false` thuộc `CurrentUser.GetId()` (có thể lọc theo `category` nếu truyền).
- **Response (`200 OK` — `MarkAllNotificationsReadResultDto`)**:
  ```json
  {
    "markedCount": 5,
    "unreadCount": 0
  }
  ```

---

## 2. Internal Backend Publisher Contract (`ICustomerNotificationPublisher`)

Đặt tại `BookingHotel.Domain/Notifications/ICustomerNotificationPublisher.cs` để các AppService / Worker gọi an toàn (non-blocking):

```csharp
public interface ICustomerNotificationPublisher
{
    Task PublishSafeAsync(CustomerNotificationPublishRequest request);
}
```

- Tự động bỏ qua nếu `request.CustomerUserId == null || request.CustomerUserId == Guid.Empty` (BR-007).
- Chạy trong `IUnitOfWorkManager.Begin(requiresNew: true, isTransactional: true)` có kiểm tra `DeduplicationKey` và bắt mọi exception (log warning, **không** throw ra ngoài) để bảo toàn giao dịch chính (BR-006).

---

## 3. Angular Frontend Routes & UI Contracts

### 3.1. Routes (`app.routes.ts` dưới `CustomerLayoutComponent`)

| Route | Guard | Component | Mô tả |
| --- | --- | --- | --- |
| `/notifications` | `customerAuthGuard` | `CustomerNotificationsPageComponent` | Trung tâm Thông báo đầy đủ (lọc trạng thái, lọc nhóm, phân trang, đánh dấu đã đọc) |
| `/my-bookings?bookingId={id}` | `customerAuthGuard` | `MyBookingsComponent` | Tự động mở modal chi tiết đúng đơn `bookingId` khi điều hướng từ thông báo |

### 3.2. Header Bell Visibility Contract (`CustomerLayoutComponent`)

| Trạng thái & Vai trò | Thành phần hiển thị trên Header |
| --- | --- |
| Chưa đăng nhập | Không hiển thị chuông |
| `Customer` (`!hasManagementRole`) | `<bh-customer-notifications-bell>` (Concept Đỏ sẫm `#990000` & Đen `#000000`) |
| `Receptionist` | `<bh-frontdesk-stay-alerts-bell [hotelId]="receptionistHotelId()">` (tái sử dụng RM-020) |
| `SystemAdmin`, `TenantAdmin`, `HotelManager` (không có role `Receptionist`) | Ẩn chuông thông báo khách hàng (không hiển thị chuông) |

### 3.3. Frontend TypeScript Models (`angular/src/app/public/models/customer-notification.models.ts`)

Khớp 1–1 với enum & DTO ở Mục 1 (`CustomerNotificationCategory`, `CustomerNotificationEventType`, `CustomerNotificationSeverity`, `CustomerNotificationDto`, `CustomerNotificationListResultDto`, `CustomerNotificationUnreadCountDto`, `MarkNotificationReadResultDto`, `MarkAllNotificationsReadResultDto`).

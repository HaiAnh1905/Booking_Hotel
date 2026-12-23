# Data Model: Tự Động Hóa Xử Lý No-Show, Giải Phóng Phòng & Khôi Phục Có Kiểm Soát (RM-025)

## 1. Entity Extensions

### 1.1 `Hotel` (`AppHotels`)
| Column | Type | Default | Constraints | Purpose |
| :--- | :--- | :--- | :--- | :--- |
| `AutoNoShowEnabled` | `bit` (`bool`) | `true` | Required | Bật/tắt tự động xử lý No-Show bởi `AutoNoShowWorker` |
| `NoShowCutoffTime` | `time` (`TimeSpan`) | `23:59:00` | Required | Giờ cắt No-Show theo `Hotel.TimeZoneId` |
| `NoShowCutoffNextDay` | `bit` (`bool`) | `false` | Required | `false`: cùng ngày `CheckInDate`; `true`: rạng sáng `CheckInDate + 1` (Night Audit) |

### 1.2 `Booking` (`AppBookings`)
| Column | Type | Default | Constraints | Purpose |
| :--- | :--- | :--- | :--- | :--- |
| `NoShowProcessedAt` | `datetime2` (`DateTime?`) | `null` | Nullable | Thời điểm xác nhận No-Show (UTC) |
| `NoShowReason` | `nvarchar(500)` (`string?`) | `null` | MaxLength 500 | Lý do xác nhận No-Show (thủ công hoặc tự động) |
| `IsAutoNoShow` | `bit` (`bool`) | `false` | Required | `true` nếu do `AutoNoShowWorker` xử lý; `false` nếu do nhân sự |
| `IsLateArrivalGuaranteed` | `bit` (`bool`) | `false` | Required | Cờ khách đã báo đến muộn (bảo vệ khỏi Auto No-Show) |
| `LateArrivalHoldUntil` | `datetime2` (`DateTime?`) | `null` | Nullable | Mốc giờ giữ phòng theo giờ địa phương khách sạn (lưu không múi giờ giống `CheckInDate`) |
| `LateArrivalNotes` | `nvarchar(500)` (`string?`) | `null` | MaxLength 500 | Ghi chú báo đến muộn của Lễ tân |
| `NoShowReinstatedAt` | `datetime2` (`DateTime?`) | `null` | Nullable | Thời điểm khôi phục đơn từ `NoShow` về `Confirmed` (UTC) |

## 2. Enum Extensions

### 2.1 `StayOperationActionType` (`BookingHotel.Domain.Shared/Bookings/BookingEnums.cs`)
- Thêm các giá trị mới (nối tiếp sau giá trị lớn nhất hiện có):
  - `ManualNoShow`
  - `AutoNoShow`
  - `LateArrivalHoldRecorded`
  - `NoShowReinstated`

### 2.2 `ApprovalTicketType` (`BookingHotel.Domain.Shared/Approvals/ApprovalEnums.cs`)
- `NoShowReinstate = 9` — Phiếu yêu cầu duyệt khôi phục đơn No-Show do Lễ tân gửi lên Hotel Manager.

## 3. Indexes & Migration
- Migration name: `Add_Auto_NoShow_And_Late_Arrival`
- Index hỗ trợ Worker quét nhanh các đơn `Confirmed` chưa Check-in:
  - `IX_AppBookings_Hotel_Status_CheckInDate` trên `(HotelId, BookingStatus, CheckInDate)` (nếu chưa có).

## 4. State Transitions
```mermaid
stateDiagram-v2
    Confirmed --> NoShow : ManualNoShow (Receptionist/Manager) or AutoNoShowWorker (hotelNow >= effectiveCutoff)
    Confirmed --> CheckedIn : Standard / Early Check-in
    NoShow --> Confirmed : Reinstate (Manager direct or Approved NoShowReinstate ticket + Inventory Available)
    NoShow --> CheckedIn : BLOCKED (CannotCheckInNoShowBooking)
```

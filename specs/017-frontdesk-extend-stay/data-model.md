# Mô Hình Dữ Liệu (Data Model): Gia Hạn Lưu Trú Tại Quầy Lễ Tân (RM-017)

**Feature Branch**: `017-frontdesk-extend-stay`  
**Ngày tạo**: 2026-11-27  
**CSDL đích**: SQL Server (EF Core Code-First Migration qua `BookingHotel.EntityFrameworkCore` & `BookingHotel.DbMigrator`)

---

## 1. Sơ Đồ Quan Hệ Thực Thể (ER Diagram)

```mermaid
erDiagram
    AppHotels ||--o{ AppBookings : "has"
    AppBookings ||--o{ AppRoomAssignments : "assigns"
    AppBookings ||--o{ AppPaymentTransactions : "records"
    AppBookings ||--o{ AppBookingStayExtensions : "tracks extensions"
    AppBookings ||--o{ AppStayOperationAuditLogs : "audits stay ops"
    AppRatePlans ||--o{ AppBookingStayExtensions : "applied rate plan"

    AppHotels {
        uniqueidentifier Id PK
        nvarchar TimeZoneId "Default: Asia/Ho_Chi_Minh"
    }

    AppBookings {
        uniqueidentifier Id PK
        datetime2 CheckInDate
        datetime2 CheckOutDate
        decimal TotalAmount
        decimal ExpectedPaymentAmount
        int PaymentStatus
        int BookingStatus
        nvarchar OutstandingCheckoutReason
        uniqueidentifier OutstandingCheckoutApprovedByUserId
        nvarchar OutstandingCheckoutApprovedByUserName
        datetime2 OutstandingCheckoutTime
        decimal OutstandingAmountAtCheckout
    }

    AppBookingStayExtensions {
        uniqueidentifier Id PK
        uniqueidentifier TenantId
        uniqueidentifier HotelId FK
        uniqueidentifier BookingId FK
        datetime2 PreviousCheckOutDate
        datetime2 NewCheckOutDate
        int AddedNights
        int RoomsCount
        uniqueidentifier PreviousRatePlanId
        uniqueidentifier AppliedRatePlanId
        nvarchar RatePlanCodeSnapshot
        nvarchar RatePlanNameSnapshot
        bit IsAlternativeRatePlan
        nvarchar DailyBreakdownJson
        decimal PreviousTotalAmount
        decimal AdditionalAmount
        decimal NewTotalAmount
        nvarchar Notes
        uniqueidentifier ProcessedByUserId
        nvarchar ProcessedByUserName
        datetime2 CreationTime
    }

    AppStayOperationAuditLogs {
        uniqueidentifier Id PK
        uniqueidentifier TenantId
        uniqueidentifier HotelId FK
        uniqueidentifier BookingId FK
        nvarchar BookingCode
        int ActionType
        uniqueidentifier ActorUserId
        nvarchar ActorUserName
        datetime2 ActionTime
        nvarchar BeforeValueJson
        nvarchar AfterValueJson
        nvarchar Reason
    }
```

---

## 2. Chi Tiết Các Thực Thể Mới

### 2.1. `BookingStayExtension` (`AppBookingStayExtensions`)
- **Namespace**: `BookingHotel.Bookings`
- **Base class**: `FullAuditedAggregateRoot<Guid>, IMultiTenant`
- **Mục đích**: Lưu snapshot lịch sử bất biến cho từng lần gia hạn lưu trú thành công (`FR-015`, `SC-005`).

| Thuộc tính | Kiểu C# | Kiểu SQL Server | Bắt buộc | Mô tả |
|---|---|---|---|---|
| `Id` | `Guid` | `uniqueidentifier` | Có | Khóa chính |
| `TenantId` | `Guid?` | `uniqueidentifier` | Không | Multi-tenancy ABP |
| `HotelId` | `Guid` | `uniqueidentifier` | Có | Khách sạn sở hữu Booking |
| `BookingId` | `Guid` | `uniqueidentifier` | Có | FK → `AppBookings.Id` (`OnDelete.Cascade`) |
| `PreviousCheckOutDate` | `DateTime` | `datetime2` | Có | Ngày Check-out trước lần gia hạn này |
| `NewCheckOutDate` | `DateTime` | `datetime2` | Có | Ngày Check-out sau lần gia hạn này |
| `AddedNights` | `int` | `int` | Có | Số đêm cộng thêm (`1..30`) |
| `RoomsCount` | `int` | `int` | Có | Số lượng phòng gia hạn đồng loạt |
| `PreviousRatePlanId` | `Guid?` | `uniqueidentifier` | Không | Rate Plan gốc của Booking (nullable nếu booking cũ dùng Standard) |
| `AppliedRatePlanId` | `Guid?` | `uniqueidentifier` | Không | Rate Plan thực tế áp dụng cho lần gia hạn (nullable nếu chọn Standard Base Rate) |
| `RatePlanCodeSnapshot` | `string` | `nvarchar(32)` | Có | Mã Rate Plan tại thời điểm gia hạn |
| `RatePlanNameSnapshot` | `string` | `nvarchar(128)` | Có | Tên Rate Plan tại thời điểm gia hạn |
| `IsAlternativeRatePlan` | `bool` | `bit` | Có | `true` nếu lễ tân chọn gói thay thế khác gói ban đầu |
| `DailyBreakdownJson` | `string` | `nvarchar(4000)` | Có | JSON mảng `[{ "date": "2026-11-28", "unitPrice": 450000, "roomsCount": 1, "lineTotal": 450000 }]` |
| `PreviousTotalAmount` | `decimal` | `decimal(18,2)` | Có | `Booking.TotalAmount` ngay trước gia hạn |
| `AdditionalAmount` | `decimal` | `decimal(18,2)` | Có | Chi phí phát sinh của lần gia hạn này |
| `NewTotalAmount` | `decimal` | `decimal(18,2)` | Có | `PreviousTotalAmount + AdditionalAmount` |
| `Notes` | `string?` | `nvarchar(1000)` | Không | Ghi chú của lễ tân |
| `ProcessedByUserId` | `Guid?` | `uniqueidentifier` | Không | ID nhân viên thực hiện gia hạn |
| `ProcessedByUserName` | `string?` | `nvarchar(256)` | Không | Tên hiển thị nhân viên thực hiện |
| *(Audit ABP)* | `FullAuditedAggregateRoot` | Chuẩn ABP | Có | `CreationTime`, `CreatorId`, `IsDeleted`, `ConcurrencyStamp`,... |

**Indexes**:
- `IX_AppBookingStayExtensions_BookingId_CreationTime` trên `(TenantId, BookingId, CreationTime)`
- `IX_AppBookingStayExtensions_HotelId_CreationTime` trên `(TenantId, HotelId, CreationTime)`

---

### 2.2. `StayOperationAuditLog` (`AppStayOperationAuditLogs`)
- **Namespace**: `BookingHotel.Bookings`
- **Base class**: `CreationAuditedEntity<Guid>, IMultiTenant`
- **Mục đích**: Nhật ký kiểm toán bắt buộc cho đối soát (`FR-020`, `Q5`). Bản ghi append-only, không chỉnh sửa.

| Thuộc tính | Kiểu C# | Kiểu SQL Server | Bắt buộc | Mô tả |
|---|---|---|---|---|
| `Id` | `Guid` | `uniqueidentifier` | Có | Khóa chính |
| `TenantId` | `Guid?` | `uniqueidentifier` | Không | Multi-tenancy ABP |
| `HotelId` | `Guid` | `uniqueidentifier` | Có | Khách sạn |
| `BookingId` | `Guid` | `uniqueidentifier` | Có | FK → `AppBookings.Id` (`OnDelete.Cascade`) |
| `BookingCode` | `string` | `nvarchar(32)` | Có | Mã Booking phi chuẩn hóa giúp tìm nhanh |
| `ActionType` | `StayOperationAuditActionType` | `int` | Có | `1 = PreviewExtendStay`, `2 = ConfirmExtendStay`, `3 = SelectAlternativeRatePlan`, `4 = CheckoutWithOutstandingBalance` |
| `ActorUserId` | `Guid` | `uniqueidentifier` | Có | ID người thực hiện |
| `ActorUserName` | `string` | `nvarchar(256)` | Có | Tên hiển thị người thực hiện |
| `ActionTime` | `DateTime` | `datetime2` | Có | Thời điểm thực hiện |
| `BeforeValueJson` | `string?` | `nvarchar(4000)` | Không | Snapshot giá trị trước thao tác (JSON) |
| `AfterValueJson` | `string?` | `nvarchar(4000)` | Không | Snapshot giá trị sau thao tác / kết quả preview (JSON) |
| `Reason` | `string?` | `nvarchar(1000)` | Không | Lý do ngoại lệ hoặc ghi chú thao tác |

**Indexes**:
- `IX_AppStayOperationAuditLogs_BookingId_ActionTime` trên `(TenantId, BookingId, ActionTime)`
- `IX_AppStayOperationAuditLogs_HotelId_ActionTime` trên `(TenantId, HotelId, ActionTime)`
- `IX_AppStayOperationAuditLogs_HotelId_ActionType_ActionTime` trên `(TenantId, HotelId, ActionType, ActionTime)`

---

## 3. Mở Rộng Các Thực Thể & Enums Hiện Hữu

### 3.1. `Booking` (`AppBookings`) — Bổ sung 5 cột theo dõi Check-out còn công nợ (`US5 AC-003`)
| Thuộc tính mới | Kiểu C# | Kiểu SQL Server | Mặc định | Mô tả |
|---|---|---|---|---|
| `OutstandingCheckoutReason` | `string?` | `nvarchar(1000)` | `NULL` | Lý do duyệt ngoại lệ Check-out còn công nợ |
| `OutstandingCheckoutApprovedByUserId` | `Guid?` | `uniqueidentifier` | `NULL` | ID nhân viên/quản lý duyệt |
| `OutstandingCheckoutApprovedByUserName` | `string?` | `nvarchar(256)` | `NULL` | Tên nhân viên/quản lý duyệt |
| `OutstandingCheckoutTime` | `DateTime?` | `datetime2` | `NULL` | Thời điểm hoàn tất Check-out còn công nợ |
| `OutstandingAmountAtCheckout` | `decimal?` | `decimal(18,2)` | `NULL` | Số tiền công nợ ghi nhận tại thời điểm Check-out |

### 3.2. `Hotel` (`AppHotels`) — Bổ sung múi giờ khách sạn (`BR-014`)
| Thuộc tính mới | Kiểu C# | Kiểu SQL Server | Mặc định | Mô tả |
|---|---|---|---|---|
| `TimeZoneId` | `string` | `nvarchar(64)` | `'Asia/Ho_Chi_Minh'` | Múi giờ chuẩn của khách sạn để tính ngày lưu trú |

### 3.3. Enums mới / cập nhật trong `BookingHotel.Domain.Shared`
- **`PaymentTransactionStatus`** (`BookingHotel.Domain.Shared/Payments/PaymentEnums.cs`):
  - Bổ sung `Refunded = 5` (phục vụ công thức `TotalPaidAmount = SUM(Succeeded) - SUM(Refunded)`).
- **`StayOperationAuditActionType`** (`BookingHotel.Domain.Shared/Bookings/BookingEnums.cs`):
  - `PreviewExtendStay = 1`
  - `ConfirmExtendStay = 2`
  - `SelectAlternativeRatePlan = 3`
  - `CheckoutWithOutstandingBalance = 4`
- **`ExtendStayRatePlanIssueReason`** (`BookingHotel.Domain.Shared/Bookings/BookingEnums.cs`):
  - `None = 0`
  - `MissingOriginalRatePlan = 1`
  - `RatePlanDeleted = 2`
  - `RatePlanInactive = 3`
  - `ClosedToDeparture = 4`

---

## 4. Migration & Chiến Lược Backfill Dữ Liệu Cũ (`Q4`)

- **Tên Migration dự kiến**: `Add_Frontdesk_Extend_Stay_And_Audit`
- **Thay đổi lược đồ**:
  1. Thêm cột `TimeZoneId` vào `AppHotels` (mặc định `'Asia/Ho_Chi_Minh'`).
  2. Thêm 5 cột theo dõi Check-out công nợ vào `AppBookings`.
  3. Tạo mới bảng `AppBookingStayExtensions` + FK + 2 indexes.
  4. Tạo mới bảng `AppStayOperationAuditLogs` + FK + 3 indexes.
- **Data Backfill Idempotent trong `Up()`**:
  - Với mọi `AppBookings` thỏa `IsDeleted = 0 AND PaymentStatus = 3 (Paid) AND TotalAmount > 0` mà chưa tồn tại dòng `Status = 2 (Succeeded)` trong `AppPaymentTransactions`:
    - Tự động chèn 1 bản ghi `AppPaymentTransactions` (`Channel = 2 / FrontdeskManual`, `Method = 3 / Cash`, `Amount = TotalAmount`, `Status = 2 / Succeeded`, `PaidAt = COALESCE(ActualCheckInTime, CreationTime)`, `TransactionCode = 'MIG-' + UPPER(LEFT(REPLACE(CONVERT(varchar(36), Id), '-', ''), 12))`, `Notes = 'Backfill legacy paid booking (RM-017)'`).
  - Bảo đảm 100% Booking cũ đã thanh toán trước `RM-016` có `TotalPaidAmount == TotalAmount` và `OutstandingAmount == 0` mà runtime tuyệt đối không đọc `DepositAmount`.

---

## 5. Phân Quyền Mới (`BookingHotelPermissions.Bookings`)

| Hằng số quyền | Chuỗi quyền | MultiTenancySide | Vai trò mặc định được cấp |
|---|---|---|---|
| `Bookings.ExtendStay` | `BookingHotel.Bookings.ExtendStay` | `Tenant` | `TenantAdmin`, `HotelManager`, `Receptionist` |
| `Bookings.AllowCheckoutWithOutstandingBalance` | `BookingHotel.Bookings.AllowCheckoutWithOutstandingBalance` | `Tenant` | `TenantAdmin`, `HotelManager` (**KHÔNG cấp cho `Receptionist`**) |

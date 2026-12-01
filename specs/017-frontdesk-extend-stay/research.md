# Nghiên Cứu Kỹ Thuật (Technical Research): Gia Hạn Lưu Trú Tại Quầy Lễ Tân (RM-017)

**Feature Branch**: `017-frontdesk-extend-stay`  
**Ngày tạo**: 2026-11-27  
**Đặc tả tham chiếu**: [spec.md](./spec.md)

---

## 1. Kiến trúc Đồng Thời & Chống Overbooking Chéo Kênh (`FR-007`, `SC-002`)

### Phân tích hiện trạng
- `CustomerBookingAppService` hiện sử dụng `private static readonly ConcurrentDictionary<string, SemaphoreSlim> InventoryLocks` theo khóa `"{HotelId:N}:{RoomTypeId:N}"`.
- Nếu `FrontdeskReservationAppService` tạo một khóa riêng biệt thì hai luồng **Đặt phòng online** và **Gia hạn tại quầy** cho cùng `(HotelId, RoomTypeId)` sẽ không đồng bộ với nhau, tiềm ẩn nguy cơ overbooking khi quỹ phòng chỉ còn 1 phòng cuối cùng.

### Quyết định kỹ thuật
- Tách dịch vụ đồng bộ khóa dùng chung **`IStayInventoryLockProvider`** (`StayInventoryLockProvider` đăng ký `ISingletonDependency` tại tầng `BookingHotel.Application`):
  - Hỗ trợ `AcquireRoomTypeLockAsync(Guid hotelId, Guid roomTypeId)` dùng chung cho cả `CustomerBookingAppService.CreateAsync` và `FrontdeskReservationAppService.ExtendStayAsync`.
  - Hỗ trợ `AcquireBookingLockAsync(Guid bookingId)` để chặn double-click/race condition giữa `ExtendStayAsync`, `MarkPaidAsync`, `CheckOutAsync` và `BookingPaymentAppService`.
- Khi khóa cả Booking và RoomType trong `ExtendStayAsync`, luôn tuân theo thứ tự cố định: **RoomType Lock → Booking Lock** để loại trừ hoàn toàn deadlock.
- Kết hợp tầng CSDL:
  - Chạy `ExtendStayAsync` trong `UnitOfWorkManager.Begin(requiresNew: true, isTransactional: true)`.
  - Kiểm tra `ExpectedCurrentCheckOutDate == booking.CheckOutDate.Date`, `ExpectedAdditionalAmount` (sai số `< 1m` VNĐ), và ABP `ConcurrencyStamp` trên `Booking` (Aggregate Root).

### Phương án thay thế đã cân nhắc
- *Chỉ dùng SQL `SERIALIZABLE` isolation*: dễ gây deadlock lan rộng trên bảng `AppBookings` và `AppRoomAssignments` trong SQL Server khi nhiều khách sạn hoạt động song song. Do đó kết hợp ứng dụng-level scoped lock theo `(HotelId, RoomTypeId)` + transaction + optimistic concurrency (`ConcurrencyStamp`) là tối ưu nhất cho triển khai hiện tại.

---

## 2. Thuật Toán Kiểm Tra Tồn Kho Từng Đêm & Xung Đột Phòng Vật Lý (`US1`, `US3`, `BR-006`, `BR-007`)

### Phân tích hiện trạng
- `PublicHotelDiscoveryDomainService.CalculateAvailableRoomCount` tính tồn kho cho toàn khoảng `[CheckIn, CheckOut)` bằng cách gộp tất cả xung đột trong khoảng; cách này chưa chỉ ra **từng ngày cụ thể bị thiếu phòng** (`US3 Case C`).
- Ngoài ra, khi gia hạn cho Booking đang `CheckedIn`, các phòng vật lý hiện tại của chính Booking đó đang ở trạng thái `RoomOccupancyStatus.Occupied` (bởi chính khách này), nhưng `RoomAssignment.ToDate` hiện mới kết thúc tại `CurrentCheckOutDate`.

### Quyết định kỹ thuật
- Xây dựng Domain Service chuyên biệt **`BookingStayExtensionDomainService`** tại `BookingHotel.Domain/Bookings/`:
  - **Khoảng kiểm tra**: nửa mở `[CurrentCheckOutDate.Date, NewCheckOutDate.Date)`, tách thành danh sách từng đêm `d`.
  - **Kiểm tra phòng vật lý của chính Booking**:
    - Tải toàn bộ `RoomAssignment` đang `IsActive == true` của Booking (phải có tối thiểu 1 bản ghi).
    - Kiểm tra từng `Room` tương ứng: `IsActive == true`, `OperationalStatus == Active` (không `UnderMaintenance`, không `OutOfService`), `OccupancyStatus != Blocked`. Lưu ý **chấp nhận `OccupancyStatus == Occupied`** vì chính Booking này đang lưu trú.
    - Kiểm tra `RoomClosure` (`Pending` hoặc `Active`) trên từng `RoomId` có giao với `[CurrentCheckOutDate, NewCheckOutDate)`.
    - Kiểm tra `RoomAssignment` đang `IsActive == true` của **các Booking khác** (`BookingId != booking.Id`) trên cùng `RoomId`, thuộc nhóm trạng thái giữ tồn kho (`PendingPayment`, `PendingConfirmation`, `Confirmed`, `CheckedIn`) có giao với `[CurrentCheckOutDate, NewCheckOutDate)`.
  - **Kiểm tra tồn kho RoomType theo từng đêm `d`**:
    - Với mỗi đêm `d` (`[d, d.AddDays(1))`):
      - `EligibleRooms`: danh sách phòng thuộc `RoomTypeId` đang `IsActive && OperationalStatus == Active && OccupancyStatus != Blocked`.
      - Loại các phòng có `RoomClosure` (`Pending`/`Active`) phủ đêm `d`.
      - Loại các phòng bị `RoomAssignment` (`IsActive`) của **Booking khác** (trạng thái giữ tồn kho) phủ đêm `d`.
      - `RemainingPhysical = EligibleRooms.Count - UnavailablePhysicalIds.Count`.
      - Trừ thêm tổng `Math.Max(1, b.RoomsCount)` của các Booking **khác** (`b.Id != booking.Id`), thuộc `RoomTypeId`, trạng thái giữ tồn kho, chưa có `RoomAssignment` active phủ đêm `d`, có `b.CheckInDate.Date <= d && b.CheckOutDate.Date > d`.
      - `AvailableOnNight = Math.Max(0, RemainingPhysical - UnassignedOtherCount)`.
      - Số phòng cần đáp ứng: `RequiredRooms = Math.Max(1, booking.RoomsCount)`.
      - Nếu `AvailableOnNight < RequiredRooms`, thêm đêm `d` vào `InventoryShortageDays`.

---

## 3. Đánh Giá Hiệu Lực Rate Plan & Tính Giá Theo Từng Đêm (`BR-004`, `BR-005`, `Q2`)

### Phân tích hiện trạng
- Hệ thống giá (`RM-011` + `RM-014`) lưu:
  - `RatePlan` (master theo Tenant, hỗ trợ Soft Delete).
  - `HotelRatePlan` (cấu hình từng chi nhánh + hạng phòng: `IsActive`, `CustomBasePrice`).
  - `RoomPriceOverride` (điều chỉnh giá và cờ `IsClosedToArrival` / `IsClosedToDeparture` theo dải ngày).
- `RoomPricingDomainService` đã có sẵn `ResolveBranchBasePrice`, `ResolveDailyEffectivePrice`, và quy tắc làm tròn `RoundToNearestThousandVnd`.

### Quyết định kỹ thuật
- Tái sử dụng trực tiếp `RoomPricingDomainService` bên trong `BookingStayExtensionDomainService` để đảm bảo **100% thống nhất làm tròn và bảng giá với RM-011 / RM-014**:
  - **CTA / CTD (`Q2`)**: Bỏ qua hoàn toàn `IsClosedToArrival` (khách đã Check-in); **vẫn áp dụng `IsClosedToDeparture`** trên ngày `NewCheckOutDate.Date`.
  - **Tiêu chí Rate Plan gốc hợp lệ**:
    1. `Booking.RatePlanId.HasValue` và tìm thấy `RatePlan` chưa bị xóa thuộc đúng `Hotel.TenantId`.
    2. `HotelRatePlan` (nếu có) có `IsActive == true`.
    3. Giá cơ sở sau giải quyết `> 0`.
    4. Không bị chặn bởi `CTD` vào ngày `NewCheckOutDate.Date`.
  - **Khi Rate Plan gốc không hợp lệ**:
    - Trả về mã lý do tường minh (`MissingOriginalRatePlan` / `RatePlanDeleted` / `RatePlanInactive` / `ClosedToDeparture`).
    - Trả về danh sách `AlternativeRatePlans` gồm toàn bộ Rate Plan đang hợp lệ (kèm `IncludesBreakfast`, `IsRefundable`, `CancellationCutoffHours`, `PaymentPolicy`, giá từng đêm và tổng phụ thu).
    - Không tự áp dụng im lặng; Receptionist phải chọn tường minh `SelectedRatePlanId` (hoặc `UseStandardBaseRate = true` nếu chi nhánh chưa cấu hình gói giá nào và chỉ còn giá chuẩn hạng phòng).
  - **Bảo toàn giá cũ (`BR-005`)**:
    - Không tính lại giá các đêm trước `CurrentCheckOutDate`.
    - `NewTotalAmount = booking.TotalAmount + AdditionalAmount`.
    - Khi xác nhận gia hạn, nối thêm danh sách `DailyPrices` của các đêm gia hạn vào `Booking.PricingSnapshotJson` mà không chỉnh sửa các đêm trước đó.

---

## 4. Công Thức Công Nợ Chuẩn Hóa Từ `AppPaymentTransactions` & Tương Thích Dữ Liệu Cũ (`US4`, `Q1`, `Q3`, `Q4`)

### Phân tích hiện trạng
- Hiện tại `BookingPaymentDomainService` đang đọc `booking.DepositAmount` ở `ResolvePayableAmount` và `ResolveManualSettlementAmount`, đồng thời `ApplyFrontdeskManualPayment` gán cứng `booking.PaymentStatus = PaymentStatus.Paid` và thu toàn bộ 1 lần.
- `ValidateCanInitiateOnlinePayment` chỉ cho phép `PendingPayment` và `Confirmed`.
- `PaymentTransactionStatus` chưa có giá trị `Refunded`.

### Quyết định kỹ thuật
- Bổ sung `Refunded = 5` vào enum `PaymentTransactionStatus`.
- Chuẩn hóa tính toán tại `BookingPaymentDomainService.CalculatePaymentSummary(decimal totalAmount, IEnumerable<PaymentTransaction> transactions)`:
  - `TotalPaidAmount = Math.Max(0m, SUM(Succeeded) - SUM(Refunded))`
  - `OutstandingAmount = Math.Max(0m, totalAmount - TotalPaidAmount)`
  - `PaymentStatus`: `Unpaid` (`TotalPaidAmount <= 0`), `PartiallyPaid` (`0 < TotalPaidAmount < totalAmount`), `Paid` (`TotalPaidAmount >= totalAmount`).
- **Không sử dụng `DepositAmount`** trong bất kỳ phép tính công nợ hoặc trạng thái thanh toán nào.
- **Thu tiền bổ sung linh hoạt (`Q1`)**:
  - Thêm `decimal? Amount` vào `MarkFrontdeskBookingPaidDto`. Nếu để trống thì mặc định bằng `OutstandingAmount`. Nếu có giá trị thì kiểm tra `0 < Amount <= OutstandingAmount`.
  - Mở rộng `ValidateCanMarkPaidManually` cho phép trạng thái `Completed` khi `OutstandingAmount > 0`.
- **Thanh toán trực tuyến mở rộng (`Q3`)**:
  - Mở rộng `ValidateCanInitiateOnlinePayment` cho phép `CheckedIn` và `Completed` khi `OutstandingAmount > 0`.
  - Tại `InitiateOnlinePaymentAsync`, luôn tính lại `OutstandingAmount` mới nhất từ `AppPaymentTransactions` trong `BookingLock`.
- **Backfill dữ liệu cũ (`Q4`)**:
  - Trong EF Core Migration mới (`Add_Frontdesk_Extend_Stay_And_Audit`), bổ sung lệnh SQL `INSERT INTO AppPaymentTransactions` (idempotent) cho các `AppBookings` cũ có `PaymentStatus = 3` (`Paid`), `TotalAmount > 0`, `IsDeleted = 0` và chưa có dòng `PaymentTransaction` thành công nào.

---

## 5. Múi Giờ Khách Sạn (`BR-014`) & Audit Logging (`FR-020`, `Q5`)

### Phân tích hiện trạng
- `Hotel` hiện có `StandardCheckInTime`, `StandardCheckOutTime` nhưng chưa có `TimeZoneId`.
- Hệ thống đã có mẫu bảng audit domain riêng (`PricingAuditLog` cho RM-011).

### Quyết định kỹ thuật
- Bổ sung cột `TimeZoneId` (`nvarchar(64)`, default `"Asia/Ho_Chi_Minh"`) trên bảng `AppHotels`.
- Viết hàm tiện ích `HotelTimeZoneHelper.GetHotelDate(DateTime utcOrServerTime, string? timeZoneId)` hỗ trợ cả IANA (`Asia/Ho_Chi_Minh`) lẫn Windows ID (`SE Asia Standard Time`) và fallback an toàn UTC+7.
- Tạo bảng `AppStayOperationAuditLogs` (`StayOperationAuditLog`) tuân theo mẫu `PricingAuditLog` của dự án để ghi nhận 4 loại thao tác (`PreviewExtendStay`, `ConfirmExtendStay`, `SelectAlternativeRatePlan`, `CheckoutWithOutstandingBalance`).
- Hiển thị **Lịch sử gia hạn** (`BookingStayExtension`) trực tiếp trong Drawer chi tiết Booking ở Frontdesk & Manager, và hiển thị **Audit Log** ngay trong Drawer chi tiết Booking của Manager kèm API phân trang lọc theo khách sạn (`GET /api/app/manager/bookings/stay-audit-logs`).

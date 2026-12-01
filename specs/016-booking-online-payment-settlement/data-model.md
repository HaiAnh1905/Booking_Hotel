# Mô Hình Dữ Liệu: Thanh Toán Đặt Phòng Trực Tuyến & Xác Nhận Thu Tiền Quầy Lễ Tân (RM-015)

**Tính năng**: `016-booking-online-payment-settlement`  
**Ngày**: 2026-11-26

---

## 1. Enum Mới (`BookingHotel.Domain.Shared/Payments/PaymentEnums.cs`)

| Enum | Giá trị | Ý nghĩa |
|---|---|---|
| `PaymentChannel` | `OnlineGateway = 1` | Thanh toán trực tuyến qua cổng thanh toán (VNPay / Simulated) |
| | `FrontdeskManual = 2` | Lễ tân xác nhận đã thu tiền tại quầy / chuyển khoản trực tiếp |
| `PaymentMethod` | `VnPay = 1` | Cổng thanh toán VNPay |
| | `SimulatedOnline = 2` | Cổng thanh toán trực tuyến mô phỏng (Sandbox nội bộ) |
| | `Cash = 3` | Tiền mặt tại quầy |
| | `BankTransfer = 4` | Chuyển khoản ngân hàng |
| | `CardPos = 5` | Quẹt thẻ POS tại quầy |
| `PaymentTransactionStatus` | `Pending = 1` | Đang chờ khách hoàn tất trên cổng thanh toán |
| | `Succeeded = 2` | Thanh toán thành công đã xác thực |
| | `Failed = 3` | Giao dịch thất bại / bị từ chối / sai lệch dữ liệu |
| | `Cancelled = 4` | Giao dịch bị hủy bởi khách hoặc do đơn bị hủy / đã thanh toán bằng giao dịch khác |

---

## 2. Thực Thể Mới: `PaymentTransaction`

**Bảng CSDL**: `AppPaymentTransactions`  
**Kế thừa**: `FullAuditedAggregateRoot<Guid>`, `IMultiTenant`

| Cột / Thuộc tính | Kiểu dữ liệu | Ràng buộc | Mô tả |
|---|---|---|---|
| `Id` | `Guid` | PK | Khóa chính |
| `TenantId` | `Guid?` | Nullable, Index | Gắn theo `Booking.TenantId` |
| `BookingId` | `Guid` | Required, FK → `AppBookings(Id)` | Đơn đặt phòng được thanh toán |
| `HotelId` | `Guid` | Required | Cơ sở khách sạn của đơn |
| `TransactionCode` | `string` | Required, MaxLength(64), **Unique Index** | Mã giao dịch nội bộ duy nhất (`PAY-yyyyMMdd-XXXXXX`, dùng làm `vnp_TxnRef`) |
| `Channel` | `PaymentChannel` | Required | `OnlineGateway` hoặc `FrontdeskManual` |
| `Method` | `PaymentMethod` | Required | `VnPay`, `SimulatedOnline`, `Cash`, `BankTransfer`, `CardPos` |
| `Amount` | `decimal(18,2)` | Required | Số tiền giao dịch tính từ Backend (VNĐ) |
| `Currency` | `string` | Required, MaxLength(10), Default `"VND"` | Đơn vị tiền tệ |
| `Status` | `PaymentTransactionStatus` | Required | Trạng thái giao dịch (`Pending` / `Succeeded` / `Failed` / `Cancelled`) |
| `GatewayTransactionNo` | `string?` | MaxLength(128) | Mã giao dịch từ cổng thanh toán (VD: `vnp_TransactionNo`) hoặc mã biên lai |
| `GatewayResponseCode` | `string?` | MaxLength(32) | Mã phản hồi từ cổng thanh toán (`00`, `24`, `99`, ...) |
| `GatewayBankCode` | `string?` | MaxLength(64) | Mã ngân hàng / phương thức phụ (`NCB`, `VNPAYQR`, `VISA`, ...) |
| `ReferenceCode` | `string?` | MaxLength(128) | Mã tham chiếu chuyển khoản / hóa đơn POS do Lễ tân nhập |
| `Notes` | `string?` | MaxLength(1000) | Ghi chú đối soát / lý do thất bại |
| `PaidAt` | `DateTime?` | Nullable | Thời điểm giao dịch hoàn tất thành công |
| `ProcessedByUserId` | `Guid?` | Nullable | Id nhân viên Lễ tân xác nhận thu tiền thủ công (nếu có) |
| `ProcessedByUserName` | `string?` | MaxLength(256) | Tên hiển thị nhân viên Lễ tân xác nhận thu tiền |

### Chỉ Mục (Indexes)
- `IX_AppPaymentTransactions_TransactionCode` (**Unique**)
- `IX_AppPaymentTransactions_BookingId_Status` (`BookingId`, `Status`)
- `IX_AppPaymentTransactions_HotelId_CreationTime` (`HotelId`, `CreationTime`)

---

## 3. Ma Trận Chuyển Trạng Thái `Booking`

| Trạng thái `Booking` ban đầu | `PaymentStatus` ban đầu | Hành động | `PaymentStatus` sau | `BookingStatus` sau |
|---|---|---|---|---|
| `PendingPayment (8)` | `Unpaid (1)` | Thanh toán Online thành công (đủ 100%) | `Paid (3)` | **`Confirmed (2)`** |
| `PendingPayment (8)` | `Unpaid (1)` | Thanh toán Online thành công (gói `PayDeposit`) | `PartiallyPaid (2)` | **`Confirmed (2)`** |
| `PendingPayment (8)` | `Unpaid (1)` | Thanh toán Online thất bại / hủy | `Unpaid (1)` | `PendingPayment (8)` |
| `PendingPayment (8)` | `Unpaid (1)` | Lễ tân bấm **Xác nhận đã thu tiền** | `Paid (3)` | **`Confirmed (2)`** |
| `PendingPayment (8)` | `Unpaid (1)` | Lễ tân bấm **Hủy đơn** (có lý do) | `Unpaid (1)` | **`Cancelled (6)`** |
| `PendingConfirmation (1)` / `Confirmed (2)` / `CheckedIn (3)` | `Unpaid (1)` / `PartiallyPaid (2)` | Lễ tân bấm **Xác nhận đã thu tiền** | `Paid (3)` | **Giữ nguyên** trạng thái lưu trú hiện tại |
| Bất kỳ | `Paid (3)` | Khởi tạo thanh toán / Xác nhận thu tiền lần 2 | *(Từ chối)* | Lỗi `BookingHotel:BookingAlreadyPaid` |

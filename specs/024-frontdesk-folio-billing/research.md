# Research & Architectural Decisions: Quản Lý Folio, Phụ Thu Dịch Vụ & Hóa Đơn Lễ Tân (RM-024)

**Feature**: `024-frontdesk-folio-billing`  
**Date**: 2026-12-08  
**Spec**: [spec.md](./spec.md)

---

## Decision 1: Kiến trúc Sổ cái Bất biến (`Folio` + `FolioLineItem`) Đồng bộ 100% với `Booking` & `PaymentTransaction`

- **Decision**:
  - Tạo 3 thực thể Multi-Tenant (`IMultiTenant`): `HotelExtraService` (danh mục dịch vụ theo chi nhánh), `Folio` (gắn 1–1 với `Booking` qua Unique Index `UX_AppFolios_BookingId`), và `FolioLineItem` (chi tiết dòng hạch toán bất biến, chỉ `IsVoided = true`, không xóa cứng).
  - **Single Source of Truth cho tổng tiền & công nợ (BR-001)**:
    - Khi thêm dịch vụ (`ServiceCharge`), hủy dòng (`Void`), hoặc giảm trừ (`ManualAdjustment`), Backend tính lại `Folio` trong transaction có `IStayInventoryLockProvider.AcquireBookingLockAsync(bookingId)` và cập nhật đồng bộ `Booking.TotalAmount = Folio.GrandTotal`, `Booking.PaymentStatus` thông qua `BookingPaymentDomainService.CalculatePaymentSummary(booking.TotalAmount, allTransactions)`.
    - `PaidTotal`, `BalanceDue` và `OverpaidAmount` luôn tính từ `PaymentTransaction` hiện hữu (`RM-016`) → không bao giờ lệch công nợ giữa Booking, Check-out, `/my-bookings` và Folio.
- **Rationale**: Tái sử dụng 100% hạ tầng thanh toán VNPay/thu tiền quầy/hoàn tiền của `RM-016`–`RM-020` mà không tạo bảng thanh toán trùng lặp.

---

## Decision 2: Auto-Sync & Lazy Backfill cho Đơn Đặt Phòng Cũ (`EC-01`)

- **Decision**: Xây dựng `FolioSyncService` (trong `BookingHotel.Application/Folios/`) có hàm `EnsureAndSyncFolioForBookingAsync(Booking booking)` chạy idempotent:
  - Nếu `Booking` chưa có `Folio`: tạo mới `Folio` với mã `FL-{yyyyMMdd}-{6 ký tự ngẫu nhiên}` và khởi tạo các dòng chuẩn từ dữ liệu sẵn có của `Booking`:
    - `RoomCharge` (phần tiền phòng gốc = `TotalAmount - Extensions - EarlyFee - LateFee - Penalty - ServiceCharges + Adjustments`)
    - `StayExtension` (từ `BookingStayExtensions`)
    - `AddedRoom` (từ `BookingRoomAdditions` chế độ `SameBookingMerge`)
    - `EarlyCheckInFee`, `LateCheckOutFee`, `EarlyCheckOutPenalty` (nếu `> 0`)
  - Nếu `Folio` đã tồn tại: đối chiếu các dòng tự động (chỉ bổ sung dòng mới khi có gia hạn / phụ thu / thêm phòng mới), giữ nguyên toàn bộ dòng `ServiceCharge` và `ManualAdjustment`, cập nhật lại tổng tiền và trạng thái `Open` / `Settled` / `Void` theo trạng thái Booking + `BalanceDue`.
- **Rationale**: Không cần viết SQL backfill phức tạp dễ sai lệch cho đơn lịch sử; mọi đơn cũ lẫn đơn mới đều có Folio chuẩn xác ngay lần truy cập đầu tiên.

---

## Decision 3: Tích hợp `OperationalApprovalTicket.FolioId` cho Hủy dòng & Giảm trừ

- **Decision**:
  - Mở rộng `ApprovalTicketType` thêm `FolioLineItemVoid = 7` và `FolioAdjustment = 8`.
  - Lưu payload JSON có cấu trúc (`{ folioId, folioLineItemId, adjustmentAmount }`) vào `OperationalApprovalTicket.MetadataJson` (hoặc trường tham chiếu `FolioId` + `Description` có cấu trúc) để khi Hotel Manager bấm **Phê duyệt (`ApproveAsync`)** tại `/manager/approvals`, `OperationalApprovalAppService` tự động gọi `IFolioAdjustmentExecutor` thực thi hủy dòng (`IsVoided = true`) hoặc thêm dòng `ManualAdjustment` âm và cập nhật `Booking.TotalAmount` / `Folio.GrandTotal` trong cùng giao dịch.
  - Nếu chính Hotel Manager thao tác (có quyền `BookingHotelPermissions.Bookings.ApproveException`), cho phép thực hiện trực tiếp kèm lý do và Audit Log.
- **Rationale**: Tận dụng trọn vẹn màn hình `/manager/approvals` và cột `FolioId` đã tồn tại trên `OperationalApprovalTicket` (BR-004).

---

## Decision 4: Thay thế Công thức Ước tính 12% bằng Doanh thu Dịch vụ Thật trong `ManagerReportAppService`

- **Decision**: Trong `ManagerReportAppService.cs` (dòng 114), thay thế `var serviceRevenue = Math.Round(roomRevenue * 0.12m, 0);` bằng truy vấn tổng `FolioLineItem.Amount` với `ItemType == FolioLineItemType.ServiceCharge && !IsVoided` trong khoảng ngày báo cáo của chi nhánh (FR-009, Hiến pháp X).
- **Rationale**: Loại bỏ triệt để dữ liệu ước tính/giả lập, đảm bảo báo cáo doanh thu dịch vụ phản ánh 100% số liệu thật từ Folio.

---

## Decision 5: In Hóa đơn Print-Ready HTML & Định dạng Ngày theo Ngôn ngữ

- **Decision**:
  - Xây dựng `FolioInvoicePrintModalComponent` hiển thị bản xem trước hóa đơn chuẩn thương hiệu `Booking Hotel` (logo tách rời `#990000` & `#000000`, thông tin khách sạn, mã Folio, mã đơn, bảng kê các dòng chưa `Void`, tổng cộng, đã thanh toán, còn lại) kèm nút **In / Lưu PDF (`window.print()`)** dùng CSS `@media print`.
  - Tái sử dụng `BhDatePipe` (`| bhDate`, `DD/MM/YYYY` cho VI và `MM/DD/YYYY` cho EN) và `BhSearchableSelectComponent` (0 thẻ `<select>` thuần) trên toàn bộ màn hình `/manager/services` và `/frontdesk/folios`.

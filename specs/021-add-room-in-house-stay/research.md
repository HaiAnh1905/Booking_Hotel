# Nghiên cứu Kỹ thuật: Đặt Thêm Phòng Trong Thời Gian Đang Lưu Trú (RM-021)

**Feature Branch:** `021-add-room-in-house-stay`  
**Ngày:** 2026-12-01  
**Trạng thái:** Resolved (0 `NEEDS CLARIFICATION` còn lại)

---

## 1. Quy tắc Gộp đơn (`SameBookingMerge`) vs Đơn liên kết (`LinkedBooking`)

- **Decision:** Chỉ thực hiện `SameBookingMerge` khi **đồng thời** thỏa 4 điều kiện:
  1. `RoomTypeId == parentBooking.RoomTypeId` (cùng hạng phòng)
  2. `CheckInDate.Date == parentBooking.CheckInDate.Date && CheckInDate.Date == hotelToday` (nhận ngay trong chính ngày nhận phòng ban đầu)
  3. `CheckOutDate.Date == parentBooking.CheckOutDate.Date` (cùng ngày trả phòng)
  4. `AppliedRatePlanId == parentBooking.RatePlanId` (cùng gói giá, không dùng gói thay thế)
  Mọi trường hợp còn lại (thêm từ ngày giữa kỳ `CheckInDate > parentBooking.CheckInDate`, khác hạng phòng, khác ngày trả phòng, hoặc khác gói giá) đều tự động chọn chế độ `LinkedBooking`, tạo `Booking` mới gắn `ParentBookingId = parentBooking.Id`.
- **Rationale:** Bảo toàn bất biến toán học `1 Booking = 1 RoomType + 1 CheckInDate..CheckOutDate + 1 RatePlan`, giúp toàn bộ logic tính giá, gia hạn (`RM-017`), trả phòng sớm/muộn (`RM-020`), hoàn hủy và báo cáo doanh thu hoạt động chính xác 100% mà không cần phá vỡ mô hình `Booking` hiện hữu.
- **Alternatives considered:** Gộp vào đơn gốc cả khi thêm từ ngày giữa kỳ → bị loại vì sẽ làm sai lệch công thức `RoomsCount * Nights` trong `CheckOutPolicyDomainService` và `PricingSnapshotJson`.

---

## 2. Tương tác với Phụ thu nhận phòng sớm (`RM-019`)

- **Decision:** Không áp dụng phụ thu nhận phòng sớm (`RM-019`) khi đặt thêm phòng trong thời gian đang lưu trú (`EarlyCheckInFee = 0`, `IsEarlyCheckIn = false`), ngay cả khi thao tác diễn ra trước `StandardCheckInTime`. Giá phòng thêm chỉ tính đúng đơn giá từng đêm theo bảng giá động (`RM-011`) làm tròn `1.000 VNĐ`.
- **Rationale:** Khách đã là khách lưu trú (`CheckedIn`) trong khách sạn; việc tự động áp phí Early Check-in cho phòng đặt thêm sẽ gây phát sinh phí ngoài ý muốn và kéo theo luồng duyệt miễn phí `OperationalApproval` làm chậm thao tác quầy (vi phạm `SC-004 < 45s`).
- **Alternatives considered:** Tự động cộng phí `RM-019` → bị loại theo kết quả Clarify Q2.

---

## 3. Khóa đồng thời & Giao dịch Nguyên tử (`IStayInventoryLockProvider`)

- **Decision:** Tái sử dụng `IStayInventoryLockProvider.AcquireRoomTypeAndBookingLockAsync(hotelId, targetRoomTypeId, parentBooking.Id)` kết hợp `UnitOfWorkManager.Begin(requiresNew: true, isTransactional: true)` cho thao tác `ConfirmAddRoomAsync`.
- **Rationale:** Đảm bảo 2 Lễ tân không thể cùng lúc gán trùng 1 phòng vật lý hoặc vượt tồn kho của `targetRoomTypeId` (đáp ứng `BR-007` và `SC-001`), nhất quán 100% với `RM-015` và `RM-017`.
- **Alternatives considered:** Khóa chỉ trên `parentBooking.Id` → không đủ khi 2 đơn khác nhau cùng thêm phòng thuộc cùng `targetRoomTypeId`.

---

## 4. Quy tắc Kiểm tra Phòng vật lý & Khoảng đệm chuyển giao (`RM-018`)

- **Decision:**
  - **Nhận ngay hôm nay (`CheckInDate == hotelToday`):** Bắt buộc truyền đủ `SelectedRoomIds.Count == RoomsCount` (không trùng nhau). Mỗi phòng phải: thuộc đúng `TargetRoomTypeId`, `OperationalStatus == Active`, `HousekeepingStatus` thuộc `{Clean, Inspected}`, `OccupancyStatus != Occupied`, không trùng `RoomClosure`, và không xung đột khung giờ `(PlannedCheckIn = hotelNow, PlannedCheckOut = CheckOutDate + StandardCheckOutTime)` + `TurnoverBufferMinutes` với bất kỳ `RoomAssignment` đang hoạt động nào khác.
  - **Nhận từ ngày sau (`CheckInDate > hotelToday`):** Cho phép `SelectedRoomIds` rỗng (`0` phòng — gán sau) hoặc `1..RoomsCount` phòng thỏa điều kiện không trùng `RoomClosure` và không xung đột khung giờ `(CheckInDate + StandardCheckInTime, CheckOutDate + StandardCheckOutTime)` + `TurnoverBufferMinutes` (không bắt buộc `Clean` ở thời điểm hiện tại).
- **Rationale:** Tái sử dụng trực tiếp `FrontdeskStayDomainService` và quy tắc `TurnoverBufferMinutes` của `RM-018`, đảm bảo không phát sinh xung đột trên Room Rack và Room Timeline.
- **Alternatives considered:** Cho phép nhận ngay phòng `Dirty` → vi phạm `EC-03` và chuẩn vận hành buồng phòng.

---

## 5. Kế thừa `GuestId`, Hiển thị 3 Cổng & Nhắc nhở Check-out (`RM-020`)

- **Decision:**
  - Khi tạo `LinkedBooking`, tự động kế thừa `GuestId = parentBooking.GuestId`, `IsIdentityVerified = parentBooking.IsIdentityVerified`, `GuestIdentityNumberMasked = parentBooking.GuestIdentityNumberMasked`, cùng thông tin người đặt (`GuestFullName`, `GuestPhone`, `GuestEmail`, `BookerCountry`).
  - Liên kết 2 chiều (`ParentBookingId` + danh sách `LinkedBookings` tóm tắt) được trả về trong `FrontdeskReservationDetailDto`, `ManagerBookingDetailDto`, `CustomerBookingDetailDto` và `FrontdeskCheckOutPreviewDto`.
  - Khi mở hộp thoại Check-out (`PreviewCheckOutAsync`), trả về danh sách `LinkedGroupBookings` để hiển thị banner nhắc nhở **không chặn** nếu còn đơn liên kết đang `CheckedIn` hoặc còn `OutstandingAmount > 0`.
- **Rationale:** Cho phép khách thấy và tự thanh toán online đơn liên kết trên `/my-bookings` (Clarify Q3), đồng thời hỗ trợ Lễ tân Check-out linh hoạt từng phòng trong nhóm mà không sót công nợ (Clarify Q4).
- **Alternatives considered:** Chặn Check-out đơn gốc cho tới khi tất cả đơn liên kết hoàn tất → bị loại vì thực tế các thành viên nhóm có thể trả phòng vào ngày khác nhau.

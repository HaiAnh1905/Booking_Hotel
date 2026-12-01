# Phase 0 Research & Architectural Decisions — RM-020 (Early Check-out, Late Check-out & Proactive Stay Alerts)

**Feature:** `020-early-late-checkout-management`  
**Date:** 2026-12-01  
**Status:** Complete — All technical and domain unknowns resolved

---

## R-01: Hotel Check-out Policy Storage Pattern (Multi-tier Late Check-out + Early Check-out Penalty)

- **Decision:** Mở rộng entity `Hotel` theo đúng mô hình đã kiểm chứng tại `RM-019` (`EarlyCheckInTiersJson`): lưu `CheckOutGraceMinutes` (default `15`), `CheckOutAlertLeadMinutes` (default `60`), `AllowLateCheckOut` (default `true`), `LatestAllowedCheckOutTime` (default `21:00`), `LateCheckOutTiersJson` (JSON array các bậc khung giờ nối tiếp phủ kín `[StandardCheckOutTime, LatestAllowedCheckOutTime)`), `EarlyCheckOutPenaltyType` (enum: `Free = 0`, `PercentageOfUnusedNights = 1`, `OneUnusedNight = 2`; default `Free`), và `EarlyCheckOutPenaltyValue` (decimal, default `0`).
- **Rationale:** Đồng bộ 100% với cấu trúc `EarlyCheckInPolicy` trên `Hotel` (`RM-019`), tránh phải tạo bảng con phức tạp cho tập 2–5 bậc phí cấp khách sạn, hỗ trợ validate phủ kín không chồng lấn tại Domain Service `CheckOutPolicyDomainService`, và dễ backfill bằng EF Core Migration SQL cho toàn bộ khách sạn hiện hữu.
- **Alternatives considered:**
  - Tạo bảng riêng `HotelLateCheckOutFeeTiers`: tăng số lượng join ở mỗi lượt Preview Check-out & Alert polling mà không mang lại lợi ích truy vấn độc lập.
  - Lưu vào ABP `SettingManagement`: khó cô lập theo từng `HotelId` trong cùng một Tenant (một Tenant có nhiều chi nhánh với chính sách khác nhau).

---

## R-02: Pure Domain Service for Check-out Policy, Fee/Penalty Calculation & Conflict Evaluation

- **Decision:** Tạo mới `CheckOutPolicyDomainService` trong `BookingHotel.Domain/Bookings/` (song song với `EarlyCheckInDomainService` của `RM-019`), hoàn toàn không phụ thuộc DB/Repository để viết unit tests thuần túy tại `BookingHotel.Domain.Tests`.
- **Rationale:** Tuân thủ Hiến pháp I (DDD layering), V (Domain unit testing), và VI (Backend-Authoritative). Toàn bộ logic quan trọng — phân loại `Standard` / `EarlyCheckOut` / `LateCheckOut`, kiểm tra thời gian ân hạn, trích xuất đơn giá từng đêm từ `PricingSnapshotJson` (với fallback `TotalAmount / (Nights * RoomsCount)` cho Direct Booking cũ), tính phí phạt Early Check-out theo `RatePlan.CancellationPolicy` (Non-Refundable vs Flexible), tính phụ thu Late Check-out theo bậc khung giờ (bao gồm phần chênh lệch tăng thêm khi vượt mốc đã duyệt và công thức quá hạn nhiều ngày theo Q3), và kiểm tra xung đột `RequestedLateCheckOutDateTime + TurnoverBufferMinutes` với Booking kế tiếp & `RoomClosure` — đều được kiểm chứng 100% bằng unit test.
- **Alternatives considered:** Nhét toàn bộ logic vào `FrontdeskReservationAppService`: khó tái sử dụng giữa Preview, Confirm, Late Check-out Approval và Alert calculation, đồng thời khó unit test ranh giới thời gian.

---

## R-03: Early Check-out Pricing Breakdown, Inventory Release & Manual Refund Tracking (Q1)

- **Decision:**
  - **Pricing breakdown:** Đọc `DailyPrices` từ `Booking.PricingSnapshotJson` (được tạo bởi `CustomerBookingDomainService` & cập nhật khi Extend Stay `RM-017`). Chia làm 2 tập: các đêm thực tế đã lưu trú (`[CheckInDate, actualEffectiveCheckOutDate)` với tối thiểu `1 đêm`) và các đêm chưa sử dụng (`[actualEffectiveCheckOutDate, OriginalCheckOutDate)`). Giữ nguyên toàn bộ phụ thu dịch vụ/nhận phòng sớm đã phát sinh (`EarlyCheckInFee`).
  - **Rate Plan Non-Refundable vs Flexible:** Xác định từ `RatePlan.CancellationPolicy == CancellationPolicyType.NonRefundable` (hoặc snapshot). Với Non-Refundable: `EarlyCheckOutPenaltyAmount = unusedNightsTotal` (`NewTotalAmount` giữ nguyên). Với Flexible: áp dụng `Hotel.EarlyCheckOutPenaltyType` (làm tròn `1.000 VNĐ`, không vượt quá `unusedNightsTotal`).
  - **Inventory & Timeline release:** Trong cùng giao dịch nguyên tử dưới `StayInventoryLockProvider`, cập nhật `Booking.OriginalCheckOutDate = Booking.CheckOutDate`, `Booking.CheckOutDate = hotelToday` (nếu `hotelToday == Booking.CheckInDate` thì giữ `ToDate = CheckInDate.AddDays(1)`? — **Lưu ý quan trọng**: nếu khách Check-in và trả sớm ngay trong cùng ngày `01/12` cho đơn `01/12 → 03/12`, `Booking.CheckOutDate` cập nhật thành `02/12` hay `01/12`? Để giải phóng tồn kho đêm `02/12` mà vẫn giữ đêm `01/12` là 1 đêm đã ở, `EffectiveCheckOutDate = Max(hotelToday, Booking.CheckInDate.AddDays(1))` cho tiền phòng và `RoomAssignment.ToDate = hotelToday` (nếu `hotelToday > CheckInDate`) hoặc `RoomAssignment.PlannedCheckOutDateTime = hotelNow`, `IsActive = false` khi `Completed` — vì `BookingStatus == Completed` đã giải phóng phòng `Dirty` và không còn chiếm dụng cho các đêm tương lai `[hotelToday, OriginalCheckOutDate)`!). Cụ thể: đặt `RoomAssignment.ToDate = hotelToday > CheckInDate ? hotelToday : CheckInDate`, `RoomAssignment.PlannedCheckOutDateTime = hotelNow` → mọi truy vấn tồn kho & Timeline từ `hotelToday` (nếu qua đêm) hoặc từ ngày mai trở đi lập tức thấy phòng trống!
  - **Manual Refund Tracking (Q1):** Bổ sung `EarlyCheckOutRefundDueAmount` (decimal), `EarlyCheckOutRefundStatus` (enum `BookingRefundStatus`: `None = 0`, `PendingRefund = 1`, `Refunded = 2`), `EarlyCheckOutRefundedAt`, `EarlyCheckOutRefundedByUserId`, `EarlyCheckOutRefundedByUserName`, `EarlyCheckOutRefundMethod`, `EarlyCheckOutRefundNotes` trên `Booking`, và endpoint `POST /api/app/frontdesk/reservations/{id}/confirm-refund` (ghi `StayOperationAuditLog`). Không sửa `PaymentTransaction` đã thu.
- **Rationale:** Bảo toàn tính bất biến kế toán (immutable ledger), giải phóng tồn kho tức thời trên cả `RoomAssignment` Timeline lẫn Customer Discovery availability query, và cung cấp quy trình xác nhận hoàn tiền thủ công minh bạch.
- **Alternatives considered:** Tạo `PaymentTransaction` âm tự động — bị loại ở Q1 vì gây nhiễu đối soát cổng thanh toán online (VNPay).

---

## R-04: Late Check-out Conflict Detection & Inline Next-Booking Reassignment (Q2)

- **Decision:**
  - Tái sử dụng trực tiếp nền tảng `RoomAssignment` (`PlannedCheckInDateTime`, `PlannedCheckOutDateTime`) và `Hotel.TurnoverBufferMinutes` từ `RM-018`.
  - Khi Preview Late Check-out đến `RequestedCheckOutTime` cho đơn `CheckedIn` (hỗ trợ cả `RoomsCount == 1` và `RoomsCount > 1`): kiểm tra từng `RoomAssignment` đang active của đơn:
    1. Tìm các `RoomAssignment` active khác trên cùng `RoomId` của các Booking khác (`BookingStatus` ∈ `{Confirmed, CheckedIn, PendingPayment, PendingConfirmation}`) có `PlannedCheckInDateTime < RequestedCheckOutDateTime.AddMinutes(TurnoverBufferMinutes)` và `PlannedCheckOutDateTime > CurrentPlannedCheckInDateTime`.
    2. Tìm các `RoomClosure` active trên cùng `RoomId` giao cắt với `[StandardCheckOutDateTime, RequestedCheckOutDateTime.AddMinutes(TurnoverBufferMinutes)]`.
    3. Với mỗi Booking kế tiếp ở trạng thái `Confirmed` bị xung đột, truy vấn danh sách **phòng trống thay thế cùng `RoomTypeId`** (không trùng `RoomAssignment` hay `RoomClosure` trong toàn bộ khoảng `[NextBooking.PlannedCheckInDateTime, NextBooking.PlannedCheckOutDateTime]` có tính `TurnoverBufferMinutes`).
  - Tại UI modal Late Check-out, Lễ tân chọn phòng thay thế từ `<bh-searchable-select>` và bấm **Chuyển phòng cho đơn kế tiếp** → gọi trực tiếp endpoint đổi phòng an toàn sẵn có từ `RM-018` (`POST /api/app/frontdesk/reservations/{nextBookingId}/reassign-room`), sau đó tự động gọi lại `PreviewLateCheckOutAsync` để xác nhận hết xung đột và mở khóa nút duyệt Late Check-out.
- **Rationale:** Tái sử dụng 100% logic đổi phòng có khóa đồng thời & Audit Log của `RM-018` mà không nhân bản code, đáp ứng đúng Q2 (inline reassignment 1-click).
- **Alternatives considered:** Viết endpoint riêng vừa đổi phòng đơn kế tiếp vừa duyệt Late Check-out trong 1 request — kém linh hoạt hơn khi đơn nhiều phòng có 2 phòng xung đột cần Lễ tân kiểm soát rõ từng phòng.

---

## R-05: Hybrid Waiver Reuse via `OperationalApprovalTicket`

- **Decision:**
  - Tái sử dụng `ApprovalTicketType.LateCheckOut = 4` (đã có sẵn trong `ApprovalEnums.cs`!) cho yêu cầu miễn phụ thu Trả phòng muộn.
  - Bổ sung `ApprovalTicketType.EarlyCheckOut = 6` vào `ApprovalEnums.cs` cho yêu cầu miễn phí phạt Trả phòng sớm.
  - Mở rộng `OperationalApprovalAppService` & `/manager/approvals` hỗ trợ tạo và duyệt cả hai loại phiếu gắn `BookingId` + `Amount`, đồng bộ 100% với luồng `EarlyCheckIn = 3` của `RM-019`.
- **Rationale:** Nhất quán tuyệt đối giữa `RM-019` và `RM-020`, không tạo bảng phê duyệt mới.
- **Alternatives considered:** Dùng chung `PenaltyWaiver = 2` cho Early Check-out — dễ nhầm lẫn với phiếu miễn phạt hủy phòng (Cancellation Penalty) đang có sẵn.

---

## R-06: Proactive Frontdesk Stay Alerts Architecture (Q4 & Q5)

- **Decision:**
  - Thêm endpoint `GET /api/app/frontdesk/dashboard/stay-alerts` (hoặc trên `FrontdeskReservationController`: `GET /api/app/frontdesk/reservations/stay-alerts`) trả về `FrontdeskStayAlertsDto` gồm `TotalCount`, `UrgentCount`, `HotelNow`, và danh sách `Items` đã sắp xếp theo độ ưu tiên:
    1. `OverdueCheckOut` có `HasSameDayNextBooking = true` (Severity = `Critical`)
    2. `OverdueCheckOut` không có đơn kế tiếp cùng ngày (Severity = `High`)
    3. `UpcomingCheckOut` (`0 <= MinutesUntilDeadline <= Hotel.CheckOutAlertLeadMinutes`, Severity = `Warning`)
    4. `NoShowRisk` (`BookingStatus == Confirmed` và `(HotelToday > CheckInDate || (HotelToday == CheckInDate && HotelNowTime >= StandardCheckInTime + 4h))`, Severity = `Info`)
  - Tích hợp thành phần `FrontdeskStayAlertsBellComponent` trực tiếp vào Topbar của `ReceptionistLayoutComponent` (`receptionist-layout`), polling nhẹ mỗi `60 giây` bằng RxJS `timer(0, 60000)` + `switchMap` + tự động làm mới qua shared `FrontdeskAlertsRefreshService` (Subject) ngay sau khi Lễ tân thực hiện Check-out, Late Check-out, Extend Stay hoặc No-Show. Không có nút ẩn/tắt thủ công (Q4).
- **Rationale:** Truy vấn nhẹ (chỉ lọc các đơn `CheckedIn` có `CheckOutDate <= HotelToday` và `Confirmed` có `CheckInDate <= HotelToday` của duy nhất 1 `HotelId`), luôn phản ánh 100% trạng thái thực từ CSDL, tự đồng bộ tức thời sau thao tác tại quầy.
- **Alternatives considered:** SignalR WebSocket push — tăng độ phức tạp hạ tầng không cần thiết cho chu kỳ cảnh báo theo phút (`60s` polling là quá đủ và bền vững khi mất mạng tạm thời).

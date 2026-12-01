# ĐẶC TẢ TÍNH NĂNG: KIỂM SOÁT GIỜ NHẬN PHÒNG TIÊU CHUẨN & EARLY CHECK-IN (RM-019)

**Feature Branch:** `019-early-checkin-time-policy`  
**Ngày tạo:** 2026-11-30  
**Trạng thái:** Clarified — Ready for Planning  
**Mã Roadmap:** `RM-019`  
**Wave:** Wave 1 — Vận hành nâng cao (All-in-One OTA + Integrated PMS)  
**Module:** Frontdesk & Hotel Policy / Check-in Operations  
**Priority:** P1  
**Input:** `/speckit.specify RM-019` (dựa trên `docs/roadmap.md#RM-019` và kế thừa nền tảng khung giờ + khoảng đệm chuyển giao của `RM-018`)

---

## 1. Tổng quan (Overview)

### 1.1. Mục tiêu

Hoàn thiện nghiệp vụ **Check-in theo giờ tiêu chuẩn** và xây dựng quy trình **Nhận phòng sớm trong cùng ngày (Same-Day Early Check-in)** chuẩn vận hành khách sạn, đảm bảo minh bạch tài chính, an toàn buồng phòng và đồng bộ tuyệt đối với Lịch phân bổ phòng (`RM-018`):

- Đối chiếu chính xác thời điểm nhận phòng thực tế (theo múi giờ riêng của từng khách sạn) với **Giờ nhận phòng tiêu chuẩn** (`StandardCheckInTime`, mặc định `14:00`).
- Tự động phân tách hai chế độ khi làm thủ tục Check-in:
  - **Check-in tiêu chuẩn:** Khi thời điểm nhận phòng từ `StandardCheckInTime` trở đi trong ngày nhận phòng (`CheckInDate`), hoặc khi khách đến nhận phòng từ ngày thứ 2 trở đi trong kỳ lưu trú — không phát sinh phụ thu nhận sớm.
  - **Early Check-in (Nhận phòng sớm trong ngày):** Khi khách đến nhận phòng trước `StandardCheckInTime` trong chính ngày `CheckInDate` — hệ thống tự động kích hoạt bước **Xem trước nhận phòng sớm (Preview Early Check-in)** để kiểm tra chính sách, tình trạng phòng sạch, xung đột với khách trả phòng cùng ngày (+ khoảng đệm chuyển giao) và tính phụ thu nhận sớm 100% tại máy chủ.
- Cung cấp màn hình cấu hình **Chính sách & Biểu phí Early Check-in** linh hoạt theo từng cơ sở khách sạn cho Hotel Manager (bật/tắt, khung giờ sớm nhất cho phép, miễn phí hoặc tính phí theo khung giờ).
- Kiểm soát chặt chẽ việc **miễn phụ thu ngoại lệ (Fee Waiver)** theo phân quyền kèm lý do bắt buộc, ghi nhận đầy đủ nhật ký kiểm toán (`Audit Log`) và hiển thị minh bạch trên cả 3 cổng (Lễ tân, Quản lý, Khách hàng).

### 1.2. Phạm vi rõ ràng (Scope Boundaries)

- **Trong phạm vi (In-Scope):**
  - Kiểm soát giờ nhận phòng tiêu chuẩn và luồng Early Check-in **trong cùng ngày `CheckInDate`**.
  - Kiểm tra phòng sạch/sẵn sàng và xung đột khách trả phòng cùng ngày kèm `TurnoverBufferMinutes` (`RM-018`) cho cả Booking 1 phòng và đa phòng (`RoomsCount > 1`).
  - Cấu hình chính sách & biểu phí Early Check-in cấp khách sạn bởi Hotel Manager / Tenant Admin.
  - Tính phụ thu Early Check-in tại Backend, cộng vào tổng giá trị Booking (`TotalAmount`), cập nhật công nợ (`OutstandingAmount`, `PaymentStatus`) tách bạch với giao dịch thanh toán (`PaymentTransaction`).
  - Miễn phụ thu Early Check-in có phân quyền & lý do; cập nhật `PlannedCheckInDateTime` trên Timeline và lưu `StayOperationAuditLog`.
- **Ngoài phạm vi (Out-of-Scope):**
  - **Nhận phòng sớm hơn 1 ngày trở lên** (trước ngày `CheckInDate`) — giữ nguyên quy tắc chặn cứng hiện hành (`CheckInDate` phải nhỏ hơn hoặc bằng ngày hiện tại của khách sạn).
  - Quản lý trả phòng sớm / trả phòng muộn (`Early Check-out` & `Late Check-out`) — thuộc `RM-020`.
  - Đặt thêm phòng trong thời gian đang lưu trú — thuộc `RM-021`.
  - Tự động tạo biên lai/giao dịch thu tiền (`PaymentTransaction`) khi cộng phụ thu Early Check-in — khoản phụ thu ghi vào công nợ để khách thanh toán qua luồng thu tại quầy hoặc thanh toán online sẵn có (`RM-016`, `RM-017`).

### 1.3. Đối tượng sử dụng

- **Receptionist (Lễ tân):**
  - Thực hiện Check-in tiêu chuẩn hoặc Early Check-in cho Booking đã xác nhận (`Confirmed`) tại `/frontdesk/check-in-out` (và liên kết từ Room Rack / Reservations / Timeline).
  - Xem kết quả Preview Early Check-in (tình trạng từng phòng vật lý, xung đột khách trả phòng cùng ngày, mức phụ thu từ máy chủ, tác động công nợ), xác nhận khách đồng ý phụ thu và hoàn tất Check-in.
  - Không được tự sửa đơn giá phụ thu hay tự miễn phí nếu tài khoản không có quyền phê duyệt ngoại lệ; trường hợp cần miễn phí ngoại lệ, Lễ tân có thể gửi phiếu xin duyệt `OperationalApprovalTicket (EarlyCheckIn)` gắn với Booking và tự động áp dụng miễn phí ngay khi Quản lý phê duyệt.
- **Hotel Manager (Quản lý khách sạn) & Tenant Admin:**
  - Thiết lập chính sách & biểu phí Early Check-in riêng cho từng cơ sở khách sạn phụ trách.
  - Thực hiện hoặc phê duyệt miễn phụ thu Early Check-in ngoại lệ (kèm lý do) và tra cứu lịch sử/nhật ký kiểm toán Early Check-in trên từng Booking.
- **Customer (Khách hàng):**
  - Xem rõ thông tin trạng thái đã nhận phòng sớm và khoản phụ thu Early Check-in (nếu phát sinh) trong chi tiết đơn đặt phòng tại `/my-bookings`, cùng số tiền còn phải thanh toán cập nhật chính xác (không hiển thị lý do nội bộ nhạy cảm của nhân viên).

### 1.4. Nguyên tắc nghiệp vụ cốt lõi (Business Rules)

- **BR-001 (Giờ tiêu chuẩn theo múi giờ khách sạn):** Mọi phép so sánh ngày và giờ Check-in đều dựa trên thời gian thực của máy chủ quy đổi theo múi giờ của khách sạn (`Hotel.TimeZoneId`, mặc định `Asia/Ho_Chi_Minh`), tuyệt đối không dựa vào đồng hồ trên trình duyệt của người dùng.
- **BR-002 (Phân loại Standard vs Early Check-in):**
  - Nếu `HotelToday < Booking.CheckInDate`: **Chặn Check-in** (giữ nguyên quy tắc không cho nhận phòng trước ngày đặt).
  - Nếu `HotelToday > Booking.CheckInDate` (và `< Booking.CheckOutDate`): là **Check-in tiêu chuẩn** (khách đến vào ngày sau của kỳ lưu trú, phụ thu = `0`).
  - Nếu `HotelToday == Booking.CheckInDate` và `HotelNowTime >= Hotel.StandardCheckInTime`: là **Check-in tiêu chuẩn** (phụ thu = `0`).
  - Nếu `HotelToday == Booking.CheckInDate` và `HotelNowTime < Hotel.StandardCheckInTime`: tự động kích hoạt chế độ **Early Check-in**.
- **BR-003 (Chính sách cho phép & Ngưỡng giờ sớm nhất — Chặn tuyệt đối):** Khi ở chế độ Early Check-in, nếu khách sạn cấu hình `AllowEarlyCheckIn = false` hoặc thời điểm hiện tại sớm hơn `EarliestAllowedCheckInTime`, hệ thống **chặn tuyệt đối** (không hỗ trợ ghi đè ngoại lệ) và hiển thị lý do rõ ràng kèm mốc giờ sớm nhất được phép nhận phòng (hoặc `StandardCheckInTime` nếu khách sạn tắt Early Check-in).
- **BR-004 (An toàn phòng sạch & Chống xung đột nối tiếp cùng ngày):** Để hoàn tất Early Check-in cho Booking có `N` phòng (`N >= 1`):
  - Phải chọn đủ `N` phòng vật lý cùng đúng hạng phòng, đang hoạt động (`Active`), không bảo trì/ngừng phục vụ, ở trạng thái trống sạch (`Clean`/`Inspected`), không bị chiếm (`Occupied`) và không trùng lịch đóng phòng (`RoomClosure`).
  - Không được xung đột với Booking trả phòng cùng ngày trên cùng phòng vật lý:
    - Nếu Booking trước **chưa Check-out** (đang `CheckedIn` hoặc `Confirmed`): phòng bị chặn cứng do đang có khách/lịch chiếm dụng (và chưa qua mốc trả phòng dự kiến + `TurnoverBufferMinutes`).
    - Nếu Booking trước **đã Check-out thực tế** (`CheckedOut`/`Completed`) trong ngày: khi phòng đã được Housekeeping xác nhận sạch sẵn sàng (`Clean` hoặc `Inspected`), cho phép Early Check-in **ngay lập tức** mà không bắt buộc chờ hết phần thời gian còn lại của `TurnoverBufferMinutes`; ngược lại nếu phòng vẫn đang `Dirty`/`Cleaning` thì tiếp tục chặn cho đến khi dọn sạch.
- **BR-005 (Tính phụ thu 100% tại Backend theo bậc khung giờ):** Phụ thu Early Check-in được tính hoàn toàn ở Backend bằng cách đối chiếu thời điểm nhận phòng (`HotelNowTime`) vào đúng bậc khung giờ (`[FromTime, ToTime)`) trong chính sách nhiều bậc của khách sạn (mỗi bậc hỗ trợ: Miễn phí, `%` giá đêm đầu tiên của Booking, hoặc số tiền cố định mỗi phòng), nhân với số phòng (`RoomsCount`) và làm tròn đến 1.000 VNĐ gần nhất. Client không được truyền đơn giá hay số tiền phụ thu tự tính.
- **BR-006 (Miễn phụ thu ngoại lệ có kiểm soát — Hybrid):** Miễn toàn bộ phụ thu Early Check-in chỉ hợp lệ theo 1 trong 2 kênh: (1) Người dùng có quyền phê duyệt ngoại lệ (`BookingHotel.Bookings.ApproveException`) chọn miễn trực tiếp khi xác nhận và nhập lý do tối thiểu 5 ký tự; hoặc (2) Booking đã có một phiếu `OperationalApprovalTicket` loại `EarlyCheckIn` gắn đúng `BookingId` ở trạng thái `Approved` do Hotel Manager duyệt trước — khi đó Lễ tân được hoàn tất Early Check-in miễn phí (`0 ₫`) và hệ thống lưu vết `EarlyCheckInApprovalTicketId`, người duyệt, lý do từ phiếu vào Booking & Audit Log. Mọi nỗ lực gửi cờ miễn trực tiếp mà không có quyền `ApproveException` và không có phiếu `Approved` hợp lệ đều bị Backend từ chối (`403 Forbidden`).
- **BR-007 (Tách bạch Phụ thu & Thanh toán — Nhất quán RM-017):** Khoản `EarlyCheckInFee` sau khi xác nhận (khi không được miễn) sẽ được cộng vào `Booking.TotalAmount`, cập nhật lại `OutstandingAmount` và `PaymentStatus` (ví dụ đơn đã `Paid` sẽ tự chuyển `PartiallyPaid`), nhưng **tuyệt đối không tự tạo `PaymentTransaction`**.
- **BR-008 (Đồng bộ Timeline & Giao dịch nguyên tử):** Thao tác Check-in sớm chạy trong một giao dịch nguyên tử có khóa đồng thời trên phòng vật lý và Booking; cập nhật đồng thời `Booking.ActualCheckInTime`, các trường Early Check-in, `RoomAssignment.PlannedCheckInDateTime` (lùi về đúng thời điểm nhận sớm để Lịch phân bổ phòng `RM-018` thể hiện chính xác), trạng thái các phòng sang `Occupied`, và ghi `StayOperationAuditLog`.
- **BR-009 (Chống sai lệch phụ thu giữa Preview và Xác nhận):** Nếu phụ thu tính tại thời điểm Xác nhận khác với phụ thu Lễ tân đã xem ở bước Preview (do chuyển khung giờ hoặc Quản lý vừa đổi chính sách), hệ thống từ chối lưu và yêu cầu tải lại Preview mới nhất trước khi xác nhận lại với khách.

---

## Clarifications

### Session 2026-11-30

- Q: Khách sạn nên cấu hình biểu phí nhận phòng sớm (Early Check-in) theo nhiều bậc khung giờ hay chỉ một mức phí cố định cho toàn bộ khoảng thời gian trước giờ tiêu chuẩn? (FR-003) → A: Chọn mô hình **Nhiều bậc khung giờ (Multi-tier)** — Quản lý cấu hình 1 hoặc nhiều khung giờ nối tiếp nhau từ `EarliestAllowedCheckInTime` đến `StandardCheckInTime` (mỗi bậc chọn linh hoạt: Miễn phí / `%` giá đêm đầu / Số tiền cố định mỗi phòng), phủ kín toàn bộ khoảng thời gian không chồng lấn.
- Q: Khi khách cũ của cùng một phòng vật lý đã trả phòng thực tế sớm trong ngày và bộ phận buồng phòng đã đánh dấu phòng sạch (`Clean`/`Inspected`), lễ tân có được bàn giao Early Check-in ngay hay vẫn bắt buộc phải đợi đủ khoảng đệm chuyển giao (`TurnoverBufferMinutes`)? (BR-004) → A: **Cho phép nhận ngay khi phòng đã `Clean`/`Inspected`** sau khi khách cũ đã Check-out thực tế (không cần chờ hết phần thời gian còn lại của `TurnoverBufferMinutes`); vẫn chặn cứng nếu khách cũ chưa trả phòng hoặc phòng còn `Dirty`/`Cleaning`.
- Q: Hệ thống nên kiểm soát việc miễn phụ thu nhận phòng sớm ngoại lệ theo cách nào giữa Lễ tân và Quản lý khách sạn? (FR-010) → A: Chọn cơ chế **Kết hợp (Hybrid)** — Tài khoản có quyền ngoại lệ (`ApproveException`) được miễn trực tiếp kèm lý do (`>= 5` ký tự); Lễ tân không có quyền tự miễn nhưng có thể gửi phiếu `OperationalApprovalTicket (EarlyCheckIn)` gắn với Booking, và khi Quản lý duyệt (`Approved`), Preview tự động nhận diện để Lễ tân hoàn tất Early Check-in miễn phí (`0 ₫`) có lưu vết đầy đủ.
- Q: Khi khách đến nhận phòng sớm hơn cả mốc giờ sớm nhất cho phép của khách sạn (`EarliestAllowedCheckInTime`, ví dụ đến lúc `05:00` sáng trong khi chính sách chỉ cho phép từ `06:00`), hệ thống nên chặn tuyệt đối hay cho phép Quản lý ghi đè ngoại lệ? (EC-02) → A: **Chặn tuyệt đối trước `EarliestAllowedCheckInTime`** (không cho phép ghi đè ngoại lệ); Preview và Confirm đều chặn cứng (`CanProceed = false`) kèm hiển thị mốc giờ sớm nhất cho phép.
- Q: Đối với các khách sạn hiện hữu sau khi cập nhật CSDL và các khách sạn tạo mới chưa kịp tùy chỉnh, chính sách nhận phòng sớm mặc định nên được thiết lập như thế nào? (FR-003) → A: **Mặc định BẬT với biểu phí chuẩn 2 bậc** — `AllowEarlyCheckIn = true`, `EarliestAllowedCheckInTime = 06:00`, bậc 1 `06:00–10:00`: `50%` giá đêm đầu và bậc 2 `10:00–StandardCheckInTime` (mặc định `14:00`): `25%` giá đêm đầu (trường hợp khách sạn có `StandardCheckInTime <= 10:00` thì fallback 1 bậc `[06:00, StandardCheckInTime)` `25%` hoặc tắt an toàn nếu `StandardCheckInTime <= 06:00`).

---

## 2. Kịch bản người dùng & Kiểm thử (User Scenarios & Testing)

### User Story 1 — Nhận diện Giờ Tiêu chuẩn & Xem trước Early Check-in (Priority: P1)

Khi Lễ tân mở màn hình Check-in cho một đơn đặt phòng ở trạng thái `Confirmed` trong ngày nhận phòng, hệ thống tự động đối chiếu đồng hồ theo múi giờ khách sạn với `StandardCheckInTime` để hiển thị rõ đây là **Check-in tiêu chuẩn** hay **Early Check-in**, đồng thời chạy kiểm tra Preview ngay lập tức (chính sách, phòng sạch khả dụng, xung đột, số phút đến sớm và phụ thu dự kiến).

**Why this priority:** Đây là cánh cổng điều phối cốt lõi của toàn bộ tính năng — đảm bảo Lễ tân luôn nhìn thấy trạng thái đúng theo giờ khách sạn trước khi bàn giao chìa khóa.

**Independent Test:** Mở Check-in cho cùng một Booking ở 2 mốc thời gian (trước `StandardCheckInTime` và từ `StandardCheckInTime` trở đi) → xác nhận hệ thống tự phân nhánh đúng chế độ, hiển thị số phút sớm/phụ thu khi sớm và không hiện cảnh báo/phụ thu khi đúng giờ tiêu chuẩn.

**Acceptance Scenarios:**

1. **Given** khách sạn có `StandardCheckInTime = 14:00`, múi giờ `Asia/Ho_Chi_Minh`, và Booking `Confirmed` có `CheckInDate = hôm nay`, **When** Lễ tân mở modal Check-in lúc `14:05`, **Then** hệ thống hiển thị chế độ **Check-in tiêu chuẩn**, phụ thu nhận sớm = `0 ₫`, không yêu cầu xác nhận phụ thu và cho phép Check-in bình thường.
2. **Given** cùng Booking trên nhưng Lễ tân mở modal Check-in lúc `10:30` (sớm `3 giờ 30 phút`), **When** hệ thống gọi Preview Check-in, **Then** giao diện tự động hiển thị huy hiệu **Nhận phòng sớm (Early Check-in)**, số phút đến sớm (`210 phút`), trạng thái chính sách khách sạn, danh sách phòng sạch đủ điều kiện (không xung đột), mức phụ thu do máy chủ tính và tổng công nợ dự kiến sau khi cộng phụ thu.
3. **Given** Booking có `CheckInDate = hôm qua` và `CheckOutDate = ngày mai` (khách đến muộn vào ngày thứ 2 lúc `10:00`), **When** Lễ tân mở Check-in, **Then** hệ thống nhận diện là **Check-in tiêu chuẩn** (không tính là Early Check-in, phụ thu = `0 ₫`).
4. **Given** Booking có `CheckInDate = ngày mai`, **When** Lễ tân mở màn hình Check-in hôm nay, **Then** hệ thống tiếp tục chặn Check-in với thông báo chưa đến ngày nhận phòng.

---

### User Story 2 — Thực hiện Early Check-in Có Phụ Thu & Đồng Bộ Công Nợ / Timeline (Priority: P1)

Khi khách đồng ý với khoản phụ thu nhận phòng sớm hiển thị ở bước Preview (hoặc khung giờ miễn phí), Lễ tân chọn đủ số phòng sạch (`1..RoomsCount`), xác nhận định danh khách, tick xác nhận khách đã đồng ý phụ thu (nếu `EarlyCheckInFee > 0`) và hoàn tất Early Check-in.

**Why this priority:** Đây là luồng nghiệp vụ chính tạo doanh thu hợp lệ, bảo vệ tính toàn vẹn phòng sạch/đa phòng và đồng bộ tức thời sang Timeline + tài chính.

**Independent Test:** Thực hiện Early Check-in lúc `10:00` cho 1 đơn 1 phòng (đã thanh toán đủ) và 1 đơn 2 phòng (chưa thanh toán) → kiểm tra `Booking.IsEarlyCheckIn = true`, `EarlyCheckInFee` tính đúng nhân `RoomsCount`, `TotalAmount` & `OutstandingAmount` tăng chính xác (không tạo `PaymentTransaction`), cả 2 phòng chuyển `Occupied`, thanh Booking trên Timeline cập nhật `PlannedCheckInDateTime` về `10:00`, và ghi Audit Log.

**Acceptance Scenarios:**

1. **Given** đơn 1 phòng giá đêm đầu `1.000.000 ₫` đã thanh toán đủ (`Paid`), khách sạn thu `30%` cho khung `09:00–12:00`, **When** Lễ tân xác nhận Early Check-in lúc `10:00` kèm tick xác nhận khách đồng ý phụ thu `300.000 ₫`, **Then** đơn chuyển `CheckedIn`, `IsEarlyCheckIn = true`, `EarlyCheckInFee = 300.000 ₫`, `TotalAmount` tăng thêm `300.000 ₫`, `PaymentStatus` chuyển thành `PartiallyPaid`, `OutstandingAmount = 300.000 ₫`, không phát sinh thêm giao dịch thanh toán nào, và phòng chuyển `Occupied`.
2. **Given** đơn 2 phòng (`RoomsCount = 2`), **When** Lễ tân thực hiện Early Check-in lúc `10:00` với mức phí cố định `200.000 ₫ / phòng`, **Then** hệ thống yêu cầu chọn đủ 2 phòng sạch không xung đột, tính tổng phụ thu `400.000 ₫` (`2 × 200.000 ₫`), cập nhật `PlannedCheckInDateTime` trên cả 2 phân bổ phòng và bàn giao cả 2 phòng nguyên tử.
3. **Given** phòng đã gán trước cho đơn hiện vẫn đang có khách cũ `CheckedIn` (chưa trả phòng) hoặc đang `Dirty`, **When** Lễ tân mở Preview Early Check-in, **Then** phòng đó bị đánh dấu không sẵn sàng kèm lý do cụ thể và hệ thống gợi ý các phòng sạch cùng hạng đang trống để Lễ tân chọn thay thế trước khi xác nhận.
4. **Given** phụ thu trên màn hình Preview là `300.000 ₫` nhưng Quản lý vừa đổi chính sách sang `500.000 ₫` trước khi Lễ tân nhấn Xác nhận, **When** Lễ tân bấm Xác nhận, **Then** hệ thống từ chối giao dịch với mã lỗi giá phụ thu đã thay đổi và tự động làm mới Preview.

---

### User Story 3 — Cấu Hình Chính Sách & Biểu Phí Early Check-in bởi Hotel Manager (Priority: P1)

Hotel Manager thiết lập quy định nhận phòng sớm riêng cho từng cơ sở khách sạn (bật/tắt cho phép Early Check-in, giờ sớm nhất cho phép nhận phòng, và các khung giờ tính phụ thu: miễn phí / % giá đêm đầu / số tiền cố định mỗi phòng).

**Why this priority:** Không có cấu hình chính sách cấp khách sạn thì Backend không có nguồn dữ liệu thực để tính phụ thu (đảm bảo Zero Hardcoded / Zero Mock Data và tính linh hoạt cho từng chi nhánh trong chuỗi).

**Independent Test:** Hotel Manager vào màn hình Hồ sơ/Chính sách khách sạn, cấu hình bật Early Check-in từ `06:00`, đặt 2 bậc phí (`06:00–10:00`: 50% giá đêm đầu; `10:00–14:00`: 25% giá đêm đầu), lưu lại → mở Preview Early Check-in bên Lễ tân lúc `11:00` thấy tự động áp dụng đúng bậc `25%`; thử tắt `Cho phép Early Check-in` → Lễ tân bị chặn Check-in trước `14:00`.

**Acceptance Scenarios:**

1. **Given** Hotel Manager đang xem chi nhánh phụ trách, **When** mở mục Cấu hình Chính sách Early Check-in (tích hợp trên `/manager/hotel-profile`), **Then** có thể bật/tắt `Cho phép Early Check-in`, chọn `Giờ sớm nhất cho phép` (nhỏ hơn `StandardCheckInTime`), và thiết lập biểu phí theo khung giờ (hoặc miễn phí toàn khung).
2. **Given** Hotel Manager nhập cấu hình không hợp lệ (ví dụ `Giờ sớm nhất >= StandardCheckInTime`, khung giờ chồng lấn nhau, tỷ lệ phần trăm ngoài `0..100%`, hoặc số tiền âm), **When** bấm Lưu, **Then** Backend từ chối với thông báo lỗi cụ thể, không lưu dữ liệu sai lệch.
3. **Given** người dùng có vai trò Receptionist (không có quyền quản trị cấu hình khách sạn), **When** gọi trực tiếp API cập nhật chính sách Early Check-in, **Then** hệ thống trả `403 Forbidden`.

---

### User Story 4 — Miễn Phụ Thu Early Check-in Ngoại Lệ (Waiver) & Phân Quyền (Priority: P2)

Đối với khách VIP hoặc tình huống ngoại lệ dịch vụ, người có quyền phê duyệt ngoại lệ có thể miễn phụ thu Early Check-in kèm ghi nhận lý do bắt buộc và lưu vết kiểm toán đầy đủ.

**Why this priority:** Trong vận hành thực tế, khách sạn thường xuyên cần miễn phí nhận phòng sớm cho khách thân thiết/VIP hoặc đền bù dịch vụ, nhưng phải kiểm soát chặt để tránh thất thoát doanh thu tại quầy.

**Independent Test:** (1) Tài khoản có quyền ngoại lệ (Hotel Manager) tick *Miễn phụ thu Early Check-in*, nhập lý do → xác nhận Check-in → kiểm tra `EarlyCheckInFee = 0`, `EarlyCheckInOriginalFee` được lưu đối soát, `EarlyCheckInWaived = true`, ghi nhận người miễn & Audit Log; (2) Tài khoản Receptionist gửi phiếu xin miễn phí `OperationalApprovalTicket (EarlyCheckIn)` từ màn hình Preview → Hotel Manager duyệt trên `/manager/approvals` → Receptionist mở lại Preview thấy trạng thái đã duyệt và hoàn tất Early Check-in với `EarlyCheckInFee = 0` có gắn `EarlyCheckInApprovalTicketId`; (3) Receptionist không có quyền & không có phiếu `Approved` gửi cờ miễn phí trực tiếp → API trả `403 Forbidden`.

**Acceptance Scenarios:**

1. **Given** tài khoản có quyền phê duyệt ngoại lệ (`ApproveException`) mở Preview Early Check-in có phụ thu `300.000 ₫`, **When** bật tùy chọn **Miễn phụ thu nhận phòng sớm** và nhập lý do `"Khách hàng VIP thân thiết"`, **Then** phụ thu áp dụng trở về `0 ₫`, `TotalAmount` không tăng, `EarlyCheckInWaived = true`, hệ thống lưu `EarlyCheckInOriginalFee = 300.000 ₫`, `EarlyCheckInWaivedBy`, `EarlyCheckInWaivedReason` và ghi `StayOperationAuditLog`.
2. **Given** tài khoản có quyền bật miễn phụ thu trực tiếp nhưng để trống lý do (hoặc dưới 5 ký tự), **When** bấm Xác nhận, **Then** hệ thống chặn và yêu cầu nhập lý do miễn phụ thu hợp lệ.
3. **Given** tài khoản Receptionist (không có quyền `ApproveException`) mở Preview Early Check-in có phụ thu `300.000 ₫`, **When** bấm **"Gửi phiếu xin miễn phí"** nhập lý do và Hotel Manager phê duyệt (`Approved`) phiếu đó trên `/manager/approvals`, **Then** khi Lễ tân tải lại Preview, hệ thống tự động nhận diện phiếu `EarlyCheckIn` đã được duyệt (hiển thị tên Quản lý duyệt & lý do), áp dụng phụ thu `0 ₫` và cho phép Lễ tân hoàn tất Early Check-in miễn phí kèm lưu `EarlyCheckInApprovalTicketId`.
4. **Given** tài khoản Receptionist không có quyền miễn phụ thu và Booking chưa có phiếu `EarlyCheckIn` ở trạng thái `Approved` cố tình gửi yêu cầu Check-in kèm cờ miễn phí lên API, **When** Backend xử lý, **Then** hệ thống từ chối ngay với `403 Forbidden` / mã lỗi phân quyền.

---

### User Story 5 — Minh Bạch Hiển Thị & Nhật Ký Kiểm Toán Xuyên Suốt 3 Cổng (Priority: P2)

Thông tin Early Check-in (thời điểm nhận sớm, số phút sớm, phụ thu đã áp dụng hoặc trạng thái miễn phí) được hiển thị đồng bộ trên Giao diện Lễ tân, Quản lý (kèm Audit Log), Lịch phân bổ phòng Timeline và trang `/my-bookings` của Khách hàng.

**Why this priority:** Đảm bảo minh bạch công nợ cho khách hàng và khả năng hậu kiểm tài chính/vận hành đầy đủ cho Hotel Manager.

**Independent Test:** Sau khi hoàn tất 1 đơn Early Check-in có phí và 1 đơn Early Check-in được miễn phí, mở lần lượt chi tiết đơn trên `/frontdesk/reservations`, `/manager/bookings`, `/frontdesk/room-timeline`, và `/my-bookings` → xác nhận mọi số liệu khớp 100% và ghi chú nội bộ không bị rò rỉ sang Khách hàng.

**Acceptance Scenarios:**

1. **Given** Booking đã hoàn tất Early Check-in có phụ thu `300.000 ₫`, **When** mở Chi tiết Booking tại Lễ tân và Quản lý, **Then** hiển thị huy hiệu **Nhận phòng sớm**, giờ nhận thực tế, mức phụ thu `300.000 ₫`, tổng tiền mới và mục nhật ký tương ứng trong **Nhật ký kiểm toán lưu trú (`StayOperationAuditLog`)**.
2. **Given** cùng Booking trên, **When** Khách hàng mở Chi tiết đơn tại `/my-bookings`, **Then** hiển thị rõ mục **Phụ thu nhận phòng sớm: 300.000 ₫**, tổng tiền cập nhật và số tiền còn phải thanh toán (cho phép thanh toán phần còn thiếu trực tuyến nếu muốn), **không** hiển thị ghi chú nội bộ hay tên nhân viên xử lý.
3. **Given** Booking đã hoàn tất Early Check-in lúc `10:00`, **When** xem trên **Lịch phân bổ phòng Timeline (`RM-018`)**, **Then** đầu trái của thanh Booking bắt đầu đúng vị trí `10:00` thay vì `14:00` tiêu chuẩn.

---

### Edge Cases (Các tình huống biên)

- **EC-01 (Đúng mốc `StandardCheckInTime`):** Khách nhận phòng lúc `14:00:00` (bằng đúng `StandardCheckInTime = 14:00`) → tính là **Check-in tiêu chuẩn**, `IsEarlyCheckIn = false`, phụ thu = `0`.
- **EC-02 (Sớm hơn `EarliestAllowedCheckInTime`):** Khách đến lúc `05:30` trong khi khách sạn chỉ cho phép Early Check-in từ `06:00` → Preview và Confirm đều **chặn tuyệt đối** (`CanProceed = false`, không có tùy chọn ghi đè ngoại lệ) kèm thông báo mốc giờ sớm nhất cho phép (`06:00`).
- **EC-03 (Khách sạn tắt Early Check-in):** `AllowEarlyCheckIn = false` → mọi Check-in trước `StandardCheckInTime` đều bị chặn với thông báo giờ nhận phòng tiêu chuẩn của khách sạn.
- **EC-04 (Phòng cũ đã Check-out sớm thực tế trong ngày):** Booking trước có `PlannedCheckOutTime = 12:00` nhưng đã Check-out thực tế lúc `08:30` và Housekeeping đã dọn sạch `Clean` lúc `09:00` (dù `TurnoverBufferMinutes = 60` tức mốc đệm đến `09:30`) → phòng này được phép bàn giao Early Check-in ngay lúc `09:05` mà không bị chặn nhầm bởi mốc `12:00` dự kiến hay phần thời gian đệm còn lại; ngược lại nếu phòng vẫn `Dirty`/`Cleaning` thì bị chặn.
- **EC-05 (Booking nhiều đêm nhận phòng vào ngày thứ 2):** Booking `30/11 → 03/12`, khách đến nhận phòng lúc `09:00` ngày `01/12` → `HotelToday (01/12) > CheckInDate (30/11)` → tính là Check-in tiêu chuẩn, phụ thu = `0`.
- **EC-06 (Không tìm được giá đêm đầu trong snapshot — Direct Booking cũ):** Nếu Booking tạo trước đây không có `PricingSnapshotJson` chứa `DailyPrices`, hệ thống lấy đơn giá đêm đầu bằng `TotalAmount / (Nights * RoomsCount)` (hoặc `RoomType.BasePrice` nếu `TotalAmount == 0`) làm cơ sở tính % phụ thu, đảm bảo không bao giờ chia cho 0 hay lỗi null.
- **EC-07 (Chuyển khung giờ ngay trước khi nhấn Xác nhận):** Preview tính lúc `09:59` (khung 50%), nhấn Xác nhận lúc `10:01` (khung 25%) → phát hiện chênh lệch `ExpectedEarlyCheckInFee != CalculatedFee`, trả lỗi yêu cầu xem lại Preview mới.
- **EC-08 (Khách chưa thanh toán tiền phòng + thêm phụ thu):** Đơn `PayAtHotel` chưa thanh toán (`Unpaid`, `1.000.000 ₫`) + Early Check-in `200.000 ₫` → `TotalAmount = 1.200.000 ₫`, `PaymentStatus` giữ `Unpaid`, `OutstandingAmount = 1.200.000 ₫`.

---

## 3. Yêu cầu chi tiết (Requirements)

### 3.1. Functional Requirements

- **FR-001 (Đối chiếu giờ tiêu chuẩn theo múi giờ khách sạn):** Hệ thống PHẢI xác định thời điểm hiện tại theo múi giờ của khách sạn (`Hotel.TimeZoneId`) để phân biệt giữa Check-in tiêu chuẩn và Early Check-in trong cùng ngày `CheckInDate`.
- **FR-002 (Bảo toàn quy tắc chặn trước ngày nhận phòng):** Hệ thống PHẢI tiếp tục từ chối mọi yêu cầu Check-in khi ngày hiện tại của khách sạn nhỏ hơn `Booking.CheckInDate` hoặc lớn hơn/bằng `Booking.CheckOutDate`.
- **FR-003 (Cấu hình Chính sách & Biểu phí nhiều bậc Early Check-in cấp khách sạn):** Hệ thống PHẢI cho phép Hotel Manager (và Tenant Admin) cấu hình chính sách Early Check-in cho từng cơ sở gồm: bật/tắt `AllowEarlyCheckIn`, giờ sớm nhất cho phép nhận phòng `EarliestAllowedCheckInTime`, và danh sách **nhiều bậc khung giờ (Multi-tier)** từ `EarliestAllowedCheckInTime` đến `StandardCheckInTime` (tối thiểu 1 bậc khi bật), trong đó mỗi bậc định nghĩa `FromTime`, `ToTime` (nửa mở `[FromTime, ToTime)`), loại phí (`Free` / `PercentageOfFirstNight` / `FixedPerRoom`) và giá trị phí tương ứng. Các cơ sở hiện hữu sau migration và cơ sở tạo mới mặc định khởi tạo `AllowEarlyCheckIn = true`, `EarliestAllowedCheckInTime = 06:00`, bậc 1 `06:00–10:00` (`50%` giá đêm đầu) và bậc 2 `10:00–StandardCheckInTime` (`25%` giá đêm đầu; nếu `StandardCheckInTime <= 10:00` thì khởi tạo 1 bậc `[06:00, StandardCheckInTime)` `25%`, hoặc `AllowEarlyCheckIn = false` nếu `StandardCheckInTime <= 06:00`).
- **FR-004 (Kiểm tra hợp lệ cấu hình chính sách nhiều bậc):** Hệ thống PHẢI xác thực khi lưu cấu hình (khi `AllowEarlyCheckIn = true`): `EarliestAllowedCheckInTime < StandardCheckInTime`; có ít nhất 1 bậc phí; các bậc sau khi sắp xếp theo `FromTime` phải liên tục, không chồng lấn và phủ kín đúng khoảng `[EarliestAllowedCheckInTime, StandardCheckInTime)` (`tier[0].FromTime == EarliestAllowedCheckInTime`, `tier[i].ToTime == tier[i+1].FromTime`, `tier[last].ToTime == StandardCheckInTime`); mỗi bậc có `FromTime < ToTime`; tỷ lệ `%` nằm trong `0..100`; số tiền cố định `>= 0` (và `FeeValue == 0` khi loại là `Free`).
- **FR-005 (API Xem trước Check-in — Preview Check-in):** Hệ thống PHẢI cung cấp API chỉ đọc (read-only) trả về trước khi Lễ tân xác nhận: chế độ (`Standard` vs `EarlyCheckIn`), giờ hiện tại của khách sạn, `StandardCheckInTime`, số phút đến sớm, cờ `CanProceed` và lý do chặn (nếu có), chi tiết từng phòng được chọn/khả dụng (sạch, xung đột khách trả phòng cùng ngày, `RoomClosure`), đơn giá đêm đầu, phụ thu tính theo chính sách (cho 1 phòng và tổng `RoomsCount` phòng), tổng tiền & công nợ dự kiến sau Check-in, cờ `CanWaiveEarlyCheckInFee` theo quyền người dùng hiện tại, và thông tin phiếu duyệt `EarlyCheckIn` mới nhất gắn với Booking (nếu có: `ApprovalTicketId`, `Status`, `Reason`, `ReviewedByManagerName`, `ReviewedAt`, `RejectionReason`).
- **FR-006 (Kiểm tra điều kiện phòng sạch & xung đột cùng ngày):** Khi Preview và khi Xác nhận Early Check-in, hệ thống PHẢI xác minh toàn bộ `RoomsCount` phòng được chọn đều đang `Active`, không bị khóa/bảo trì, ở trạng thái sạch sẵn sàng (`Clean`/`Inspected`), không có khách khác đang `Occupied`, không trùng `RoomClosure`, và không có Booking khác chưa Check-out (`Confirmed`/`CheckedIn`) đang chiếm phòng đó cùng ngày; nếu Booking trước đã Check-out thực tế trong ngày và phòng đã `Clean`/`Inspected`, hệ thống cho phép bàn giao ngay mà không cần chờ hết `TurnoverBufferMinutes`.
- **FR-007 (Tính phụ thu 100% tại Backend):** Hệ thống PHẢI tính toán phụ thu Early Check-in hoàn toàn phía máy chủ dựa trên chính sách đã lưu của khách sạn, nhân `RoomsCount` và làm tròn 1.000 VNĐ; tuyệt đối bỏ qua mọi giá trị phí tự tính từ Client (chỉ dùng `ExpectedEarlyCheckInFee` từ Client cho mục đích đối chiếu chống lệch giá).
- **FR-008 (Xác nhận khách đồng ý phụ thu):** Khi `CalculatedEarlyCheckInFee > 0` và không được miễn phụ thu, hệ thống PHẢI yêu cầu xác nhận rõ ràng rằng khách hàng đã được thông báo và đồng ý khoản phụ thu trước khi hoàn tất Check-in.
- **FR-009 (Chống lệch phụ thu giữa Preview và Xác nhận):** Khi xác nhận Early Check-in, hệ thống PHẢI tính lại phụ thu độc lập tại thời điểm thực thi; nếu giá trị chênh lệch so với phụ thu trên Preview, hệ thống PHẢI từ chối giao dịch và yêu cầu Lễ tân tải lại Preview.
- **FR-010 (Miễn phụ thu ngoại lệ theo cơ chế kết hợp — Hybrid):** Hệ thống PHẢI hỗ trợ 2 cơ chế miễn phụ thu Early Check-in có kiểm soát: (a) Người dùng có quyền `BookingHotel.Bookings.ApproveException` có thể chọn miễn trực tiếp ngay khi xác nhận kèm lý do bắt buộc (`>= 5` ký tự); (b) Lễ tân không có quyền tự miễn có thể tạo phiếu yêu cầu `OperationalApprovalTicket (TicketType = EarlyCheckIn, BookingId)` ngay từ modal Preview — khi Hotel Manager duyệt (`Approved`) trên `/manager/approvals`, hệ thống tự động nhận diện phiếu `Approved` hợp lệ của Booking đó (đúng `HotelId` và `BookingId`) để Lễ tân hoàn tất Early Check-in miễn phí (`0 ₫`) mà không cần quyền `ApproveException`. Mọi yêu cầu miễn phụ thu không thỏa (a) hoặc (b) PHẢI bị Backend từ chối với `403 Forbidden`.
- **FR-011 (Cập nhật tài chính & Tách bạch giao dịch thanh toán):** Khi Early Check-in có phụ thu `> 0` (không bị miễn), hệ thống PHẢI cộng `EarlyCheckInFee` vào `Booking.TotalAmount`, tính lại `OutstandingAmount` và `PaymentStatus` dựa trên tổng `PaymentTransaction` đã thành công, và KHÔNG tự tạo `PaymentTransaction`.
- **FR-012 (Lưu trữ metadata Early Check-in trên Booking):** Hệ thống PHẢI lưu trữ bền vững trên Booking: `IsEarlyCheckIn`, `EarlyCheckInMinutes`, `EarlyCheckInFee` (số tiền thực thu), `EarlyCheckInOriginalFee` (phí gốc trước khi miễn), `EarlyCheckInWaived`, `EarlyCheckInWaivedReason`, `EarlyCheckInWaivedByUserId`, `EarlyCheckInWaivedByUserName`, và `EarlyCheckInApprovalTicketId` (nullable — liên kết tới phiếu `OperationalApprovalTicket` đã duyệt nếu miễn qua luồng phiếu).
- **FR-013 (Đồng bộ Timeline & Trạng thái phòng nguyên tử):** Khi xác nhận Early Check-in thành công, trong cùng một giao dịch nguyên tử có khóa đồng thời, hệ thống PHẢI cập nhật `RoomAssignment.PlannedCheckInDateTime` sang thời điểm nhận phòng sớm thực tế của khách sạn, chuyển toàn bộ `RoomsCount` phòng sang `Occupied`, và giữ tính nhất quán tức thời trên Room Rack & Room Assignment Timeline (`RM-018`).
- **FR-014 (Nhật ký kiểm toán StayOperationAuditLog):** Hệ thống PHẢI ghi nhận bản ghi kiểm toán cho mọi thao tác Early Check-in (gồm cả trường hợp tính phí và trường hợp miễn phụ thu ngoại lệ), lưu người thực hiện, thời điểm, giá trị trước/sau và lý do miễn (nếu có).
- **FR-015 (Phân quyền & Cô lập chi nhánh):** Mọi thao tác xem/cấu hình chính sách và thực hiện Preview/Confirm Early Check-in PHẢI kiểm tra cô lập Tenant và quyền phụ trách khách sạn (`UserHotelAssignment`); quyền sửa chính sách chỉ dành cho Hotel Manager / Tenant Admin.
- **FR-016 (Trải nghiệm giao diện Lễ tân & Quản lý):**
  - Màn hình Check-in (`/frontdesk/check-in-out`) PHẢI tự động hiển thị phần Preview Early Check-in khi trước giờ tiêu chuẩn, sử dụng bộ chọn custom `<bh-searchable-select>`, dấu `*` đỏ không in đậm cho trường bắt buộc, tuân thủ Concept Lễ tân (`#99FF99/#808080`).
  - Màn hình cấu hình chính sách bên Quản lý tuân thủ Concept Quản lý (`#FFFFFF/#00FFFF/#000000`), không dùng `<select>` gốc.
- **FR-017 (Hiển thị trên Cổng Khách hàng `/my-bookings`):** Trang chi tiết đơn của khách hàng PHẢI hiển thị minh bạch huy hiệu nhận phòng sớm (nếu áp dụng) và dòng chi phí `Phụ thu nhận phòng sớm` khi `EarlyCheckInFee > 0`, cùng nút thanh toán phần còn thiếu nếu phát sinh công nợ.
- **FR-018 (Đa ngôn ngữ Việt – Anh & Không dữ liệu ảo):** Toàn bộ nhãn, cảnh báo, thông báo lỗi, tên bậc phí mặc định và bản ghi kiểm toán PHẢI hỗ trợ đầy đủ song ngữ Việt – Anh (`vi.json`, `en.json`, `fallback-localizations.ts`), 100% dựa trên dữ liệu thực từ CSDL.

### 3.2. Key Entities (Thực thể dữ liệu chính)

- **Hotel (mở rộng chính sách Early Check-in nhiều bậc):**
  - Bổ sung nhóm cấu hình nhận phòng sớm cấp khách sạn: cờ `AllowEarlyCheckIn` (mặc định `true`), `EarliestAllowedCheckInTime` (mặc định `06:00`), và tập các bậc biểu phí khung giờ (`EarlyCheckInFeeTier`: `FromTime`, `ToTime`, `FeeType` ∈ `{Free, PercentageOfFirstNight, FixedPerRoom}`, `FeeValue`), sắp xếp nối tiếp phủ kín `[EarliestAllowedCheckInTime, StandardCheckInTime)` (khởi tạo mặc định 2 bậc `06:00–10:00`: `50%` đêm đầu và `10:00–StandardCheckInTime`: `25%` đêm đầu).
- **Booking (mở rộng thông tin Early Check-in):**
  - Bổ sung các thuộc tính lưu vết nhận phòng sớm: `IsEarlyCheckIn`, `EarlyCheckInMinutes`, `EarlyCheckInFee`, `EarlyCheckInOriginalFee`, `EarlyCheckInWaived`, `EarlyCheckInWaivedReason`, `EarlyCheckInWaivedByUserId`, `EarlyCheckInWaivedByUserName`, `EarlyCheckInApprovalTicketId` (nullable).
- **OperationalApprovalTicket (tái sử dụng phân hệ phê duyệt sẵn có):**
  - Tái sử dụng `ApprovalTicketType.EarlyCheckIn` gắn `BookingId` và `Amount` (phụ thu dự kiến) để Lễ tân gửi yêu cầu xin miễn phí và Quản lý duyệt trên `/manager/approvals`; khi `Status == Approved`, Preview/Confirm Check-in tự động nhận diện miễn phụ thu và lưu `EarlyCheckInApprovalTicketId` vào Booking.
- **RoomAssignment (tái sử dụng từ RM-018):**
  - Cập nhật `PlannedCheckInDateTime` từ mốc giờ tiêu chuẩn sang thời điểm nhận phòng sớm thực tế khi hoàn tất Early Check-in để phản ánh chính xác trên Timeline.
- **StayOperationAuditLog (mở rộng loại hành động):**
  - Bổ sung loại hành động kiểm toán cho **Early Check-in** và **Miễn phụ thu Early Check-in**, lưu snapshot JSON trước/sau (`TotalAmount`, `EarlyCheckInFee`, phòng bàn giao, lý do miễn).

---

## 4. Tiêu chí thành công (Success Criteria)

### Measurable Outcomes

- **SC-001 (Độ chính xác nhận diện khung giờ):** 100% lượt Check-in trước `StandardCheckInTime` theo múi giờ khách sạn được tự động phân loại là Early Check-in; 100% lượt từ `StandardCheckInTime` trở đi (hoặc từ ngày thứ 2 của kỳ lưu trú) được phân loại là Standard Check-in với phụ thu = `0`.
- **SC-002 (Độ chính xác tính phụ thu & công nợ):** 100% giao dịch Early Check-in có phí tính đúng phụ thu theo chính sách khách sạn (bao gồm đơn nhiều phòng `RoomsCount > 1` và làm tròn 1.000 VNĐ), cộng đúng vào `TotalAmount`/`OutstandingAmount` và tạo `0` bản ghi `PaymentTransaction` tự động.
- **SC-003 (Chống xung đột phòng tuyệt đối):** 0% trường hợp cho phép bàn giao Early Check-in vào phòng đang `Occupied`, phòng `Dirty`/`Cleaning`, phòng đang đóng/bảo trì (`RoomClosure`) hoặc phòng xung đột Booking trả phòng cùng ngày.
- **SC-004 (Kiểm soát phân quyền tuyệt đối):** 100% nỗ lực sửa chính sách Early Check-in hoặc gửi cờ miễn phụ thu từ tài khoản không có quyền bị Backend từ chối (`403 Forbidden`).
- **SC-005 (Đồng bộ tức thời Timeline):** 100% đơn hoàn tất Early Check-in cập nhật thanh lưu trú trên Room Assignment Timeline về đúng thời điểm nhận phòng sớm ngay sau khi giao dịch thành công mà không cần thao tác thủ công.
- **SC-006 (Tốc độ tác nghiệp tại quầy):** Lễ tân hoàn tất xem Preview và xác nhận Early Check-in trong vòng dưới 30 giây kể từ khi mở modal Check-in.
- **SC-007 (Chất lượng song ngữ & kiểm thử):** 100% chuỗi hiển thị và mã lỗi mới có đủ bản dịch Việt – Anh (0 fixed text), toàn bộ bài kiểm thử đơn vị tầng Domain cho tính phí/ranh giới giờ/xung đột đạt 100% PASS.

---

## 5. Giả định & Điểm cần làm rõ (Assumptions & Clarifications Needed)

### 5.1. Giả định mặc định (Assumptions)
- Giờ chuẩn nhận/trả phòng (`StandardCheckInTime`, `StandardCheckOutTime`), múi giờ (`TimeZoneId`) và khoảng đệm chuyển giao (`TurnoverBufferMinutes`) của `Hotel` đã sẵn có từ `RM-008` và `RM-018`.
- Khách sạn hiện hữu sau khi áp dụng migration và khách sạn tạo mới mặc định bật chính sách Early Check-in chuẩn 2 bậc (`AllowEarlyCheckIn = true`, `EarliestAllowedCheckInTime = 06:00`, `06:00–10:00`: `50%` đêm đầu, `10:00–StandardCheckInTime`: `25%` đêm đầu) theo quyết định chốt ở `Session 2026-11-30`.
- Khách hàng vẫn thực hiện thanh toán phần phụ thu phát sinh bằng các phương thức thu tại quầy (`MarkPaid`) hoặc thanh toán online phần còn thiếu (`PayOutstanding`) đã xây dựng ở `RM-016` và `RM-017`.

### 5.2. Trạng thái làm rõ (`/speckit.clarify RM-019`)
- Toàn bộ 5 quyết định thiết kế trọng yếu đã được chốt trong `## Clarifications → Session 2026-11-30` (biểu phí nhiều bậc, điều kiện nhận ngay khi phòng đã `Clean`/`Inspected` sau Check-out thực tế, cơ chế miễn phụ thu kết hợp quyền `ApproveException` + phiếu `OperationalApprovalTicket (EarlyCheckIn)`, chặn tuyệt đối trước `EarliestAllowedCheckInTime`, và cấu hình mặc định 2 bậc cho cơ sở hiện hữu/tạo mới). Không còn mục `[NEEDS CLARIFICATION]` tồn đọng.

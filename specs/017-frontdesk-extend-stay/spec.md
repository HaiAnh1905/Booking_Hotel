# ĐẶC TẢ TÍNH NĂNG: GIA HẠN LƯU TRÚ TẠI QUẦY LỄ TÂN (RM-017)

**Feature Branch:** `017-frontdesk-extend-stay`  
**Ngày cập nhật:** 2026-11-27  
**Trạng thái:** Clarified — Ready for Planning  
**Mã Roadmap:** `RM-017`  
**Wave:** Wave 1 — Vận hành nâng cao (All-in-One OTA + Integrated PMS)  
**Module:** Frontdesk / Booking Management  
**Priority:** P1

---

# 1. Tổng quan (Overview)

## 1.1. Mục tiêu

Xây dựng chức năng **Gia hạn lưu trú (Extend Stay)** cho phép Receptionist gia hạn thời gian lưu trú của khách hàng đang ở khách sạn thông qua việc cập nhật Booking hiện tại.

Chức năng phải hỗ trợ:

- Kiểm tra tình trạng phòng và khả năng đáp ứng trong khoảng thời gian gia hạn.
- Kiểm tra xung đột với các Booking khác và lịch đóng phòng.
- Tính toán giá gia hạn dựa trên Rate Plan của Booking ban đầu hoặc Rate Plan thay thế.
- Hiển thị chi tiết chi phí phát sinh trước khi xác nhận.
- Cập nhật thời gian lưu trú, Room Assignment và tổng giá trị Booking.
- Ghi nhận công nợ phát sinh sau khi gia hạn.
- Lưu lịch sử gia hạn và nhật ký kiểm toán (Audit Log) để phục vụ đối soát.
- Đồng bộ thông tin Booking và Availability trên toàn bộ nền tảng.

## 1.2. Đối tượng sử dụng

**Receptionist:**
- Tiếp nhận yêu cầu gia hạn trực tiếp từ khách đang lưu trú.
- Thực hiện Preview và xác nhận gia hạn.
- Theo dõi chi phí phát sinh, công nợ và thực hiện thu tiền bổ sung qua Payment Management.

**Hotel Manager:**
- Có quyền xem lịch sử gia hạn và Audit Log trong phạm vi khách sạn phụ trách.
- Có thể xử lý các trường hợp ngoại lệ theo quyền được phân công (bao gồm quyền Check-out còn công nợ nếu được gán).
- Quản lý các quy định giá và chính sách áp dụng cho Rate Plan.

**Customer:**
- Không trực tiếp khởi tạo yêu cầu gia hạn trong phạm vi MVP.
- Có thể xem ngày Check-out mới, tổng giá trị Booking, số tiền đã thanh toán và số tiền còn thiếu trên `/my-bookings`.
- Có thể thanh toán khoản tiền còn thiếu thông qua các phương thức thanh toán trực tuyến được hỗ trợ.

## 1.3. Nguyên tắc nghiệp vụ

1. Chỉ cho phép gia hạn Booking đang ở trạng thái `CheckedIn`.
2. Gia hạn phải giữ nguyên Room Type và phòng vật lý đang được phân bổ.
3. Một Booking có nhiều phòng phải gia hạn toàn bộ các phòng thuộc Booking đó.
4. Không cho phép gia hạn nếu không thể đáp ứng Availability hoặc còn xung đột chưa giải quyết.
5. Giá gia hạn phải được Backend tính toán hoàn toàn (Backend-Authoritative).
6. Việc xác nhận gia hạn không đồng nghĩa với việc thanh toán thành công (không tự động tạo giao dịch thanh toán).
7. Mọi lần gia hạn và thao tác ngoại lệ phải được ghi nhận lịch sử & Audit Log.
8. Booking và Availability phải được cập nhật nhất quán trong giao dịch nguyên tử.

---

# 2. Kịch bản người dùng & kiểm thử (User Stories & Acceptance Criteria)

## User Story 1 — Receptionist xem trước khả dụng và báo giá gia hạn (P1)

**Là Receptionist**, tôi muốn xem trước khả năng gia hạn và chi phí phát sinh để có thể thông báo chính xác cho khách hàng trước khi xác nhận.

### Mô tả

Khi khách hàng đang lưu trú muốn ở thêm một hoặc nhiều đêm, Receptionist mở chi tiết Booking tại:

- `/frontdesk/reservations`
- `/frontdesk/room-rack`

Receptionist chọn chức năng **Gia hạn lưu trú (Extend Stay)** và nhập ngày Check-out mới.

Hệ thống thực hiện Preview, bao gồm:

- Số đêm gia hạn.
- Tình trạng khả dụng của Room Type.
- Tình trạng phòng vật lý hiện tại.
- Các xung đột Booking hoặc Room Closure.
- Rate Plan được áp dụng (hoặc danh sách Rate Plan thay thế nếu gói ban đầu không còn hiệu lực).
- Giá từng đêm gia hạn.
- Tổng chi phí phát sinh.
- Tổng giá trị Booking sau gia hạn.
- Tổng số tiền đã thanh toán (`TotalPaidAmount`).
- Số tiền còn phải thanh toán (`OutstandingAmount`).

Preview không được thay đổi dữ liệu Booking hoặc Availability.

### Acceptance Criteria

**AC-001: Hiển thị chức năng Extend Stay**

- Chỉ hiển thị nút Extend Stay đối với Booking đang `CheckedIn`.
- Booking phải có Room Assignment đang hoạt động.
- Các trạng thái `PendingPayment`, `PendingConfirmation`, `Confirmed`, `Completed`, `Cancelled`, `NoShow` không được phép gia hạn.
- Backend phải kiểm tra lại điều kiện, không chỉ dựa vào việc ẩn nút trên giao diện.

**AC-002: Kiểm tra ngày gia hạn**

- `NewCheckOutDate` phải lớn hơn `CurrentCheckOutDate`.
- Mỗi lần gia hạn tối đa 30 đêm.
- Không cho phép nhập ngày Check-out không hợp lệ.
- Ngày được tính theo múi giờ của khách sạn.

**AC-003: Kiểm tra khả dụng**

Hệ thống kiểm tra:

- Room Type Availability.
- Room Assignment của tất cả phòng trong Booking.
- Room Closure của các phòng vật lý.
- Các Booking khác đã được phân bổ hoặc chưa được phân bổ phòng nhưng đang chiếm tồn kho.

**AC-004: Hiển thị bảng giá Preview**

Hệ thống phải hiển thị:

- Ngày lưu trú.
- Rate Plan được áp dụng (kèm chính sách Breakfast, Cancellation, Payment nếu dùng Rate Plan thay thế).
- Giá từng đêm.
- Số phòng.
- Số đêm gia hạn.
- Tổng chi phí phát sinh.
- Tổng tiền Booking sau gia hạn.
- Tổng tiền đã thanh toán.
- Tổng tiền còn phải thanh toán.

Tất cả số tiền được tính tại Backend. Receptionist không được tự chỉnh sửa đơn giá.

**AC-005: Preview không làm thay đổi dữ liệu**

Việc Preview chỉ thực hiện kiểm tra và tính toán. Không được cập nhật Booking, Room Assignment, Payment hoặc Availability.

---

## User Story 2 — Xác nhận gia hạn và cập nhật Booking (P1)

**Là Receptionist**, tôi muốn xác nhận gia hạn sau khi khách đồng ý với chi phí phát sinh để hệ thống cập nhật chính xác thời gian lưu trú và thông tin Booking.

### Mô tả

Sau khi Preview hợp lệ và khách đồng ý với giá mới, Receptionist nhấn **Confirm Extension**.

Hệ thống thực hiện:

1. Kiểm tra lại Availability.
2. Kiểm tra lại giá và Rate Plan (đối chiếu giá so với Preview).
3. Kiểm tra quyền của Receptionist.
4. Cập nhật `Booking.CheckOutDate`.
5. Cập nhật `RoomAssignment.ToDate` cho toàn bộ phòng trong Booking.
6. Cập nhật tổng giá trị Booking.
7. Ghi nhận lịch sử gia hạn (`BookingStayExtension`) & Audit Log.
8. Cập nhật Availability.
9. Cập nhật `PaymentStatus` dựa trên tổng số tiền thực tế đã thanh toán.

Toàn bộ thao tác cập nhật dữ liệu phải được thực hiện trong một giao dịch nguyên tử.

### Acceptance Criteria

**AC-001: Điều kiện xác nhận**

- Booking vẫn đang ở trạng thái `CheckedIn`.
- Ngày Check-out mới vẫn hợp lệ và khớp điều kiện chống gửi trùng (`ExpectedCurrentCheckOutDate`).
- Tình trạng phòng vẫn đáp ứng yêu cầu.
- Rate Plan và giá vẫn hợp lệ (nếu giá thay đổi sau Preview, yêu cầu tính lại và xác nhận lại giá).
- Khách đã đồng ý với chi phí gia hạn.

**AC-002: Cập nhật Booking**

Khi gia hạn thành công:

- `Booking.CheckOutDate = NewCheckOutDate`.
- `RoomAssignment.ToDate = NewCheckOutDate` cho tất cả Room Assignment đang hoạt động của Booking.
- `Booking.TotalAmount` được cộng thêm chi phí gia hạn.
- `Booking.ExpectedPaymentAmount` được cập nhật theo tổng giá trị mới.
- Không thay đổi Check-in Date.
- Không tạo Booking mới.

**AC-003: Cập nhật thanh toán**

Không tự động tạo giao dịch thanh toán trong quá trình xác nhận gia hạn.

Payment Status được xác định dựa trên tổng số tiền thực tế đã thanh toán (`TotalPaidAmount`):

- `Unpaid`: Chưa có khoản thanh toán thành công (`TotalPaidAmount == 0`).
- `PartiallyPaid`: Đã thanh toán một phần nhưng còn thiếu (`0 < TotalPaidAmount < TotalAmount`).
- `Paid`: Đã thanh toán đầy đủ (`TotalPaidAmount >= TotalAmount`).

Không được sử dụng `DepositAmount` làm đại diện cho tổng số tiền đã thanh toán.

**AC-004: Chống xử lý đồng thời**

Hệ thống phải sử dụng Transaction và cơ chế Concurrency Control phù hợp để:

- Ngăn hai Booking cùng chiếm một phòng trong cùng thời gian.
- Ngăn Receptionist gia hạn trùng lặp.
- Ngăn gia hạn dựa trên dữ liệu Preview đã lỗi thời.
- Ngăn giao dịch thất bại làm thay đổi một phần dữ liệu.

**AC-005: Phân quyền**

Receptionist chỉ được phép thực hiện gia hạn đối với Booking thuộc khách sạn được phân công thông qua `UserHotelAssignment`.

Backend phải từ chối truy cập trái phép ngay cả khi người dùng gọi API trực tiếp.

---

## User Story 3 — Kiểm tra và cảnh báo xung đột phòng (P1)

**Là Receptionist**, tôi muốn hệ thống chỉ rõ các xung đột phòng để có thể chủ động điều phối Booking và xử lý gia hạn.

### Mô tả

Trong quá trình Preview, hệ thống phát hiện các tình huống:

**Trường hợp A: Phòng vật lý đã được phân bổ cho Booking khác**

Ví dụ:

- Khách A đang ở phòng 201 đến ngày 28/11.
- Booking B đã được phân bổ phòng 201 từ ngày 28/11.
- Khách A muốn gia hạn đến ngày 30/11.

Hệ thống hiển thị:

- Mã Booking xung đột.
- Tên khách.
- Ngày Check-in.
- Khoảng thời gian xung đột.
- Phòng bị xung đột.
- Hướng dẫn Receptionist xử lý (kèm nút mở nhanh Booking B).

Receptionist chủ động mở Booking B và điều phối chuyển phòng nếu có phòng phù hợp.

Sau khi xử lý, Receptionist quay lại Preview và kiểm tra lại Availability.

**Trường hợp B: Phòng bị đóng hoặc bảo trì**

Nếu phòng có lịch `RoomClosure` trùng với khoảng thời gian gia hạn:

- Hiển thị lý do đóng phòng.
- Hiển thị khoảng thời gian bị ảnh hưởng.
- Không cho phép xác nhận gia hạn trên phòng đó.

**Trường hợp C: Room Type không còn đủ tồn kho**

Nếu Room Type không còn đủ số phòng cần thiết trong bất kỳ đêm nào thuộc khoảng thời gian gia hạn:

- Hiển thị ngày bị thiếu phòng.
- Hiển thị số phòng còn khả dụng.
- Hiển thị số phòng cần đáp ứng.
- Không cho phép xác nhận gia hạn.

### Acceptance Criteria

**AC-001: Cảnh báo xung đột vật lý**

Hệ thống phải phát hiện xung đột với các Booking khác có trạng thái đang chiếm dụng hoặc đã được xác nhận (`Confirmed`, `PendingConfirmation`, `PendingPayment`, `CheckedIn`).

Cảnh báo phải chứa đủ thông tin để Receptionist xác định Booking cần điều phối.

**AC-002: Receptionist tự xử lý**

Hệ thống không tự động chuyển phòng hoặc thay đổi Room Assignment của Booking khác.

Receptionist thực hiện điều phối bằng chức năng Room Change thuộc module quản lý phòng/Booking.

Sau khi điều phối, phải thực hiện Preview lại.

**AC-003: Không cho phép xác nhận khi xung đột chưa giải quyết**

Dù hệ thống không tự động điều phối, các xung đột chưa được giải quyết vẫn phải ngăn việc xác nhận gia hạn.

**AC-004: Xử lý Room Closure**

Không cho phép gia hạn trên phòng có lịch đóng phòng trùng với bất kỳ đêm nào được yêu cầu.

**AC-005: Kiểm tra tồn kho Room Type**

Phải đảm bảo số phòng khả dụng đáp ứng toàn bộ số phòng thuộc Booking trong từng đêm gia hạn.

---

## User Story 4 — Quản lý thanh toán bổ sung và công nợ (P1)

**Là Receptionist**, tôi muốn hệ thống ghi nhận chính xác số tiền phát sinh sau gia hạn để có thể thu tiền bổ sung và theo dõi công nợ.

### Mô tả

Sau khi gia hạn thành công, Booking có thể phát sinh khoản tiền chưa thanh toán.

Việc thanh toán được thực hiện thông qua chức năng Payment Management riêng, không gộp vào thao tác Extend Stay.

Receptionist có thể:

- Xem tổng giá trị Booking (`TotalAmount`).
- Xem tổng số tiền đã thanh toán (`TotalPaidAmount`).
- Xem số tiền còn phải thanh toán (`OutstandingAmount`).
- Thực hiện ghi nhận thanh toán bổ sung.
- Xem lịch sử giao dịch.

Customer có thể xem số tiền còn thiếu trên My Bookings và sử dụng phương thức thanh toán trực tuyến nếu được hỗ trợ.

### Acceptance Criteria

**AC-001: Công thức tính công nợ**

Sử dụng công thức:

`OutstandingAmount = TotalAmount - TotalPaidAmount`

Trong đó:

`TotalPaidAmount = Tổng các giao dịch thanh toán thành công (Succeeded) - Tổng các khoản hoàn tiền hợp lệ (Refunded)`

Không sử dụng `DepositAmount` làm tổng số tiền đã thanh toán trong runtime. Đối với dữ liệu Booking cũ tạo trước `RM-016` đang ở trạng thái `Paid` nhưng chưa có dòng nào trong `AppPaymentTransactions`, thực hiện một lần migration backfill 1 giao dịch lịch sử tương ứng (`Succeeded`) để đảm bảo công nợ luôn đồng nhất mà không phải fallback đọc `DepositAmount`.

**AC-002: Không tự động thu tiền**

Khi xác nhận gia hạn:

- Không tạo `PaymentTransaction`.
- Không tự động trừ tiền.
- Không thay đổi trạng thái giao dịch cũ.
- Chỉ cập nhật tổng giá trị Booking và số tiền còn phải thanh toán.

**AC-003: Thanh toán bổ sung**

Receptionist có thể mở chức năng Payment Management (nút **Xác nhận đã thu tiền**) để ghi nhận khoản thanh toán bổ sung:

- Cho phép nhập số tiền thu linh hoạt (`Amount`): mặc định điền sẵn đúng `OutstandingAmount` để hỗ trợ thu đủ 1 lần, cho phép nhập nhỏ hơn để thu từng phần (khi đó `PaymentStatus` tự chuyển thành `PartiallyPaid`), và chặn nhập số tiền `<= 0` hoặc vượt quá `OutstandingAmount`.
- Hỗ trợ ghi nhận thanh toán cho Booking đang `PendingPayment`, `Confirmed`, `CheckedIn` và cả `Completed` khi còn `OutstandingAmount > 0`.

Các phương thức thanh toán phụ thuộc vào những phương thức được hệ thống hỗ trợ:

- Cash.
- Bank Transfer.
- POS/Card.
- Online Payment (nếu được cấu hình).

Mỗi khoản thanh toán phải có `PaymentTransaction` riêng.

**AC-004: Cập nhật Payment Status**

- `Unpaid`: Tổng số tiền đã thanh toán bằng 0.
- `PartiallyPaid`: Tổng số tiền đã thanh toán lớn hơn 0 nhưng nhỏ hơn `TotalAmount`.
- `Paid`: Tổng số tiền đã thanh toán bằng (hoặc lớn hơn) `TotalAmount`.

Payment Status phải được cập nhật dựa trên các giao dịch hợp lệ.

**AC-005: Thanh toán trực tuyến từ Customer**

Customer có thể truy cập `/my-bookings` để xem:

- Ngày Check-out mới.
- Tổng tiền Booking mới.
- Tổng tiền đã thanh toán.
- Số tiền còn thiếu.
- Payment Status.

Nếu hệ thống hỗ trợ Online Payment, Customer có thể thanh toán trực tuyến phần `OutstandingAmount` cho Booking đang ở trạng thái `PendingPayment`, `Confirmed`, `CheckedIn`, và cả `Completed` (khi được duyệt Check-out còn công nợ và `OutstandingAmount > 0`).

Backend phải kiểm tra lại số tiền còn thiếu mới nhất tại thời điểm tạo giao dịch, tránh sử dụng giá trị cũ từ trình duyệt.

---

## User Story 5 — Cảnh báo công nợ khi Check-out (P2)

**Là Receptionist**, tôi muốn hệ thống hiển thị cảnh báo công nợ khi khách Check-out để tránh bỏ sót khoản thanh toán chưa hoàn tất.

### Mô tả

Khi Booking đang `CheckedIn` và có `OutstandingAmount` lớn hơn 0, màn hình Check-out phải hiển thị thông tin công nợ.

Receptionist có thể:

1. Thu tiền bổ sung trước khi Check-out.
2. Tiếp tục Check-out nếu khách có thỏa thuận thanh toán sau và Receptionist có quyền cho phép Check-out khi còn công nợ (`AllowCheckoutWithOutstandingBalance`).

### Acceptance Criteria

**AC-001: Hiển thị công nợ**

Hộp thoại Check-out phải hiển thị:

- Total Amount.
- Total Paid Amount.
- Outstanding Amount.
- Payment Status.

**AC-002: Quyền Check-out khi còn công nợ**

Hệ thống cho phép Check-out khi `OutstandingAmount` lớn hơn 0 **chỉ nếu** người dùng có quyền `AllowCheckoutWithOutstandingBalance`.

Không mặc định cấp quyền này cho mọi Receptionist (chỉ cấp cho Hotel Manager / các tài khoản được phân quyền ngoại lệ). Nếu không có quyền, Backend và giao diện chặn Check-out và yêu cầu thu đủ công nợ trước.

**AC-003: Ghi nhận công nợ & ngoại lệ**

Khi Check-out thành công mà vẫn còn công nợ:

- Booking được chuyển sang trạng thái lưu trú hoàn tất (`Completed`) theo quy trình hiện tại.
- Payment Status tiếp tục là `Unpaid` hoặc `PartiallyPaid`.
- `OutstandingAmount` được giữ lại.
- Hệ thống lưu thông tin nhân viên cho phép Check-out.
- Hệ thống ghi nhận thời điểm và lý do ngoại lệ bắt buộc vào Booking / Audit Log.

**AC-004: Không tự động xóa công nợ**

Check-out không được tự động chuyển Payment Status thành `Paid`.

Khoản công nợ vẫn phải được theo dõi trong Payment Management (vẫn cho phép ghi nhận thanh toán sau Check-out nếu `Completed` mà còn công nợ).

---

# 3. Quy tắc nghiệp vụ (Business Rules)

## BR-001: Điều kiện gia hạn

Chỉ Booking có trạng thái `CheckedIn` và có Room Assignment hợp lệ mới được phép gia hạn.

## BR-002: Giữ nguyên phòng và hạng phòng

Gia hạn trực tiếp phải giữ nguyên:

- Room Type.
- Physical Room.
- Số lượng phòng.

Không hỗ trợ đổi Room Type hoặc đổi phòng vật lý ngay trong nghiệp vụ Extend Stay.

Nếu cần chuyển phòng, Receptionist sử dụng chức năng Room Change riêng.

## BR-003: Gia hạn Booking nhiều phòng

Đối với Booking có nhiều phòng:

- Gia hạn toàn bộ phòng trong Booking.
- Không hỗ trợ gia hạn riêng từng phòng trong MVP.
- Số lượng phòng không thay đổi.
- Tất cả Room Assignment đang hoạt động phải được kéo dài tương ứng.
- Tổng chi phí phát sinh phải tính cho toàn bộ số phòng.

## BR-004: Quy tắc lựa chọn Rate Plan

Ưu tiên sử dụng Rate Plan ban đầu của Booking nếu Rate Plan đó vẫn còn hiệu lực và đủ điều kiện áp dụng cho những đêm gia hạn.

Điều kiện đánh giá hiệu lực Rate Plan gốc khi gia hạn:

- **Bỏ qua cờ CTA (Closed to Arrival)** vì khách đã Check-in và đang lưu trú.
- **Vẫn áp dụng cờ CTD (Closed to Departure)** trên ngày `NewCheckOutDate`.
- Rate Plan gốc được xem là **không còn hiệu lực / không đủ điều kiện** nếu xảy ra một trong các trường hợp:
  - Booking cũ không gắn `RatePlanId` hợp lệ;
  - `RatePlan` đã bị xóa mềm hoặc không thuộc Tenant của khách sạn;
  - Cấu hình chi nhánh `HotelRatePlan` của hạng phòng đó có `IsActive == false`;
  - Rate Plan gốc bị chặn bởi `CTD` vào ngày `NewCheckOutDate`.

Nếu Rate Plan ban đầu không còn hiệu lực:

1. Hệ thống thông báo rõ lý do Rate Plan cũ không thể tiếp tục sử dụng.
2. Hệ thống hiển thị danh sách những Rate Plan thay thế còn khả dụng (không dính `CTD` ngày `NewCheckOutDate` và đang active cho hạng phòng đó).
3. Receptionist chủ động lựa chọn Rate Plan thay thế.
4. Hệ thống tính lại giá theo Rate Plan mới.
5. Receptionist thông báo chi phí cho khách.
6. Chỉ xác nhận khi khách đồng ý với mức giá mới.

Không tự động chuyển sang Standard Base Rate mà không có thông báo hoặc lựa chọn phù hợp.

## BR-005: Cách tính giá gia hạn

Giá gia hạn được tính theo từng đêm dựa trên Rate Plan được lựa chọn và bảng giá có hiệu lực tại thời điểm gia hạn.

Ví dụ:

| Ngày | Giá áp dụng |
|---|---:|
| 28/11 | 450.000 VNĐ |
| 29/11 | 550.000 VNĐ |
| 30/11 | 550.000 VNĐ |

Công thức:

`AdditionalAmount = Sum(DailyRoomPrice × RoomsCount) + ApplicableFees - ApplicableDiscounts`

Tổng giá trị mới:

`NewTotalAmount = PreviousTotalAmount + AdditionalAmount`

Yêu cầu:

- Tính giá tại Backend.
- Tính riêng từng đêm.
- Áp dụng thuế và phí theo chính sách.
- Áp dụng quy tắc làm tròn thống nhất với RM-011.
- Lưu Snapshot giá và Rate Plan tại thời điểm gia hạn.
- Không tự ý thay đổi giá của các đêm đã lưu trú hoặc đã được xác nhận trước đó.

Các chính sách Breakfast, Cancellation và Payment của Rate Plan thay thế phải được hiển thị rõ trước khi khách đồng ý.

## BR-006: Khoảng thời gian kiểm tra

Khoảng thời gian gia hạn được tính từ:

`[CurrentCheckOutDate, NewCheckOutDate)`

Ngày Check-out cũ là đêm đầu tiên cần kiểm tra bổ sung.

Ngày Check-out mới không được tính là một đêm lưu trú.

## BR-007: Kiểm tra Availability

Hệ thống phải kiểm tra:

- Room Type Availability.
- Physical Room Assignment.
- Room Closure.
- Các Booking khác đang chiếm tồn kho.

Số lượng phòng khả dụng phải đáp ứng toàn bộ số phòng cần gia hạn trong từng đêm.

## BR-008: Xử lý xung đột

Hệ thống chỉ cung cấp thông tin cảnh báo và hướng dẫn.

Receptionist tự điều phối bằng các chức năng hiện có.

Không tự động đổi phòng hoặc thay đổi Booking của khách khác.

Xung đột chưa được giải quyết phải ngăn việc xác nhận gia hạn.

## BR-009: Giới hạn gia hạn

Mỗi lần gia hạn tối đa 30 đêm.

Khách có thể tiếp tục gia hạn thêm lần nữa nếu Booking vẫn đáp ứng điều kiện.

## BR-010: Gia hạn nhiều lần

Mỗi lần gia hạn mới phải tính từ Check-out Date hiện tại.

Hệ thống phải cộng dồn chính xác:

- Added Nights.
- Additional Amount.
- Total Amount.
- Outstanding Amount.

Mỗi lần gia hạn phải có một bản ghi lịch sử riêng.

## BR-011: Xử lý thanh toán

Không tạo giao dịch thanh toán trong quá trình xác nhận gia hạn.

Thanh toán bổ sung được thực hiện thông qua Payment Management.

Mọi giao dịch phải được lưu riêng và không được ghi đè lịch sử giao dịch cũ.

## BR-012: Check-out khi còn công nợ

Cho phép Check-out nếu nhân viên có quyền ngoại lệ `AllowCheckoutWithOutstandingBalance`.

Phải ghi nhận công nợ, nhân viên thực hiện và lý do cho phép.

## BR-013: Phân quyền theo khách sạn

Receptionist chỉ được phép thực hiện gia hạn đối với Booking thuộc khách sạn được phân công.

Hotel Manager có quyền giám sát và xem lịch sử gia hạn trong phạm vi khách sạn.

## BR-014: Múi giờ và thời gian

Ngày lưu trú được tính theo múi giờ của khách sạn.

Thời điểm Check-in và Check-out phải tuân theo cấu hình của khách sạn.

Không được sử dụng múi giờ trình duyệt làm nguồn xác định ngày lưu trú.

---

# 4. Yêu cầu chức năng (Functional Requirements)

| ID | Yêu cầu |
|---|---|
| FR-001 | Hiển thị nút Extend Stay cho Booking `CheckedIn` có Room Assignment hợp lệ. |
| FR-002 | Cung cấp PreviewExtendStay để kiểm tra ngày, Availability, Room Assignment và Room Closure. |
| FR-003 | Tính giá gia hạn theo Rate Plan ban đầu nếu còn hiệu lực (bỏ qua CTA, vẫn kiểm tra CTD ngày `NewCheckOutDate`, trạng thái active và tồn tại của Rate Plan); nếu không, yêu cầu lựa chọn Rate Plan thay thế. |
| FR-004 | Hiển thị bảng giá chi tiết từng đêm, tổng tiền phát sinh và công nợ dự kiến. |
| FR-005 | Kiểm tra xung đột Booking và cảnh báo Receptionist, không tự động điều phối. |
| FR-006 | Chặn xác nhận khi Availability không đáp ứng hoặc xung đột chưa được giải quyết. |
| FR-007 | Thực hiện ExtendStay trong Transaction có cơ chế Concurrency Control. |
| FR-008 | Cập nhật `Booking.CheckOutDate` và toàn bộ `RoomAssignment.ToDate` đang hoạt động. |
| FR-009 | Cập nhật `TotalAmount` và các trường giá trị thanh toán liên quan. |
| FR-010 | Không tự động tạo `PaymentTransaction` khi xác nhận gia hạn. |
| FR-011 | Tính `OutstandingAmount` dựa trên `SUM(Succeeded) - SUM(Refunded)` từ `AppPaymentTransactions` (kèm migration backfill 1 giao dịch lịch sử cho các Booking cũ đã `Paid` trước RM-016). |
| FR-012 | Cung cấp chức năng ghi nhận thanh toán bổ sung riêng biệt, cho phép nhập số tiền thu linh hoạt (`0 < Amount <= OutstandingAmount`, mặc định điền sẵn `OutstandingAmount`, hỗ trợ thu từng phần và thu sau khi Check-out còn công nợ). |
| FR-013 | Hiển thị cảnh báo công nợ tại màn hình Check-out. |
| FR-014 | Hỗ trợ quyền `AllowCheckoutWithOutstandingBalance` (không cấp mặc định cho Receptionist). |
| FR-015 | Lưu lịch sử từng lần gia hạn (`BookingStayExtension`) và hiển thị trực tiếp trong Drawer chi tiết Booking tại Frontdesk & Manager. |
| FR-016 | Đồng bộ Booking và Availability sau khi gia hạn thành công. |
| FR-017 | Cập nhật thông tin ngày Check-out, tổng tiền, số tiền đã thanh toán, số tiền còn thiếu và Payment Status trên My Bookings; mở rộng thanh toán online phần `OutstandingAmount` cho cả Booking `CheckedIn` và `Completed` (nếu còn công nợ). |
| FR-018 | Kiểm soát quyền truy cập theo Tenant, Hotel và `UserHotelAssignment`. |
| FR-019 | Hỗ trợ bản địa hóa Tiếng Việt và Tiếng Anh (`vi.json`, `en.json`, `fallback-localizations.ts`). |
| FR-020 | Hệ thống phải ghi nhận Audit Log (`StayOperationAuditLog`) cho các thao tác Preview, xác nhận gia hạn, lựa chọn Rate Plan thay thế và Check-out có công nợ; hiển thị Audit Log ngay trong Drawer chi tiết Booking của Manager và cung cấp API tra cứu/lọc theo khách sạn. |

---

# 5. Thực thể dữ liệu chính (Key Entities)

## 5.1. BookingStayExtension

Lưu lịch sử mỗi lần gia hạn.

| Field | Description |
|---|---|
| `Id` | ID lịch sử gia hạn |
| `BookingId` | Booking được gia hạn |
| `HotelId` | Khách sạn |
| `TenantId` | Tenant |
| `PreviousCheckOutDate` | Ngày Check-out cũ |
| `NewCheckOutDate` | Ngày Check-out mới |
| `AddedNights` | Số đêm gia hạn |
| `RoomsCount` | Số phòng |
| `PreviousRatePlanId` | Rate Plan ban đầu |
| `AppliedRatePlanId` | Rate Plan thực tế áp dụng |
| `RatePlanNameSnapshot` | Tên Rate Plan tại thời điểm gia hạn |
| `DailyBreakdownJson` | Chi tiết giá từng đêm |
| `PreviousTotalAmount` | Tổng tiền trước gia hạn |
| `AdditionalAmount` | Chi phí phát sinh |
| `NewTotalAmount` | Tổng tiền sau gia hạn |
| `Notes` | Ghi chú |
| `ProcessedByUserId` | Nhân viên thực hiện |
| `ProcessedByUserName` | Tên nhân viên |
| `CreationTime` | Thời điểm gia hạn |

## 5.2. Booking

Tiếp tục sử dụng thực thể `Booking` hiện có, bổ sung các trường theo dõi ngoại lệ Check-out còn công nợ (nếu cần):

- Cập nhật: `CheckOutDate`, `TotalAmount`, `ExpectedPaymentAmount`, `PaymentStatus`.
- Theo dõi ngoại lệ Check-out còn công nợ: `OutstandingCheckoutReason`, `OutstandingCheckoutApprovedByUserId`, `OutstandingCheckoutApprovedByUserName`, `OutstandingCheckoutTime`.
- Không tạo Booking mới cho nghiệp vụ gia hạn.

## 5.3. RoomAssignment

Cập nhật:

- `ToDate` cho tất cả `RoomAssignment` đang hoạt động của Booking.

Không thay đổi phòng vật lý hoặc Room Type.

## 5.4. PaymentTransaction

Sử dụng thực thể giao dịch thanh toán hiện có (`AppPaymentTransactions`).

Mỗi khoản thanh toán bổ sung phải được ghi nhận thành một giao dịch độc lập.

Không chỉnh sửa hoặc ghi đè giao dịch thanh toán trước đó.

## 5.5. StayOperationAuditLog (AuditLog)

Ghi nhận đầy đủ cho đối soát:

- Người thực hiện (`ActorUserId`, `ActorUserName`).
- Thời gian thực hiện (`ActionTime`).
- Booking & Hotel & Tenant liên quan.
- Loại thao tác (`PreviewExtendStay`, `ConfirmExtendStay`, `SelectAlternativeRatePlan`, `CheckoutWithOutstandingBalance`).
- Giá trị trước và sau khi thay đổi (`BeforeValueJson`, `AfterValueJson`).
- Lý do ngoại lệ nếu có (`Reason`).

---

# 6. Quy trình nghiệp vụ (Business Workflow)

## 6.1. Quy trình gia hạn

1. Khách yêu cầu gia hạn trực tiếp tại quầy lễ tân.
2. Receptionist mở Booking đang `CheckedIn`.
3. Chọn **Extend Stay**.
4. Nhập ngày Check-out mới.
5. Hệ thống kiểm tra Availability.
6. Hệ thống kiểm tra Rate Plan và tính giá (nếu Rate Plan cũ hết hiệu lực, hiển thị danh sách Rate Plan thay thế để Receptionist chọn).
7. Nếu có xung đột, Receptionist xử lý bằng chức năng quản lý phòng/Booking.
8. Receptionist thực hiện Preview lại.
9. Thông báo chi phí cho khách.
10. Khách đồng ý.
11. Receptionist xác nhận gia hạn.
12. Backend cập nhật Booking, Room Assignment, Availability, lịch sử gia hạn và Audit Log trong một giao dịch nguyên tử.
13. Payment Status được cập nhật theo tổng số tiền thực tế đã thanh toán (`TotalPaidAmount`).
14. Customer có thể xem thông tin mới trên `/my-bookings`.

## 6.2. Quy trình thanh toán bổ sung

1. Receptionist mở Payment Management (nút **Xác nhận đã thu tiền** trên Booking).
2. Chọn Booking cần thanh toán.
3. Hệ thống hiển thị `OutstandingAmount`.
4. Receptionist chọn phương thức thanh toán (`Cash` / `BankTransfer` / `CardPos`).
5. Thực hiện ghi nhận giao dịch.
6. Hệ thống xác minh giao dịch và ghi nhận `PaymentTransaction` mới.
7. Cập nhật `PaymentStatus` và `OutstandingAmount`.

## 6.3. Quy trình Check-out còn công nợ

1. Receptionist mở chức năng Check-out.
2. Hệ thống tính `TotalPaidAmount` và `OutstandingAmount`.
3. Nếu `OutstandingAmount > 0`, hiển thị cảnh báo công nợ rõ ràng (Tổng tiền, Đã thanh toán, Còn thiếu).
4. Receptionist có thể thu tiền bổ sung trước khi Check-out; hoặc nếu có quyền `AllowCheckoutWithOutstandingBalance`, được phép kích hoạt Check-out ngoại lệ và bắt buộc nhập lý do.
5. Nếu không có quyền ngoại lệ, hệ thống chặn Check-out cho đến khi thanh toán đủ.
6. Khi hoàn tất Check-out có công nợ: lưu thông tin nhân viên duyệt, thời điểm, lý do và Audit Log; `PaymentStatus` giữ nguyên `Unpaid` hoặc `PartiallyPaid` và tiếp tục theo dõi công nợ.

---

# 7. Tiêu chí thành công (Success Criteria)

## SC-001: Tốc độ xử lý

Receptionist có thể Preview và hoàn tất một yêu cầu gia hạn hợp lệ trong vòng dưới 20 giây đối với trường hợp thông thường, không có xung đột cần điều phối.

## SC-002: Tính chính xác của Availability

100% giao dịch gia hạn thành công phải cập nhật chính xác Availability.

Không xảy ra overbooking do hai giao dịch được xác nhận đồng thời.

## SC-003: Tính chính xác của giá

100% giá gia hạn được tính tại Backend theo Rate Plan và bảng giá hiệu lực.

Không cho phép chỉnh sửa đơn giá trực tiếp từ Frontend.

## SC-004: Tính chính xác của công nợ

`OutstandingAmount` phải luôn khớp với `TotalAmount - TotalPaidAmount` dựa trên tổng các giao dịch thanh toán thành công trừ hoàn tiền hợp lệ.

## SC-005: Lịch sử gia hạn & Kiểm toán

100% lần gia hạn thành công phải có bản ghi `BookingStayExtension` đầy đủ và 100% thao tác theo FR-020 phải được lưu Audit Log.

## SC-006: Phân quyền

100% thao tác gia hạn và Check-out ngoại lệ có công nợ phải được kiểm tra quyền ở Backend.

## SC-007: Đồng bộ dữ liệu

Sau khi gia hạn thành công, các truy vấn Availability tiếp theo phải sử dụng dữ liệu mới nhất.

Không đặt SLA đồng bộ bằng 0 giây; thời gian cập nhật giao diện mục tiêu không quá 2 giây trong điều kiện hệ thống bình thường.

---

# 8. Trường hợp biên và xử lý ngoại lệ (Edge Cases)

| Trường hợp | Cách xử lý |
|---|---|
| Gia hạn nhiều lần | Tính từ Check-out Date hiện tại, lưu bản ghi `BookingStayExtension` riêng cho từng lần |
| Booking có nhiều phòng | Gia hạn đồng loạt toàn bộ phòng và toàn bộ `RoomAssignment` active thuộc Booking |
| Room Type hết phòng | Hiển thị ngày thiếu phòng, số phòng khả dụng vs số phòng cần; chặn xác nhận |
| Phòng vật lý bị Booking khác chiếm | Hiển thị cảnh báo chi tiết Booking xung đột + hướng dẫn điều phối; Receptionist đổi phòng Booking kia rồi Preview lại |
| Phòng có Room Closure | Hiển thị lý do và khoảng thời gian đóng phòng; chặn gia hạn trên phòng đó |
| Phòng bị UnderMaintenance / OutOfService | Không cho phép gia hạn |
| Rate Plan ban đầu bị ngừng / không khả dụng | Thông báo rõ và yêu cầu chọn Rate Plan thay thế còn khả dụng, tính lại giá và hiển thị chính sách mới |
| Giá thay đổi sau Preview | Backend phát hiện lệch giá so với `ExpectedAdditionalAmount` → từ chối xác nhận và yêu cầu Preview & xác nhận lại giá mới |
| Khách không đồng ý giá mới | Receptionist đóng hộp thoại, không xác nhận gia hạn, Booking và Availability giữ nguyên không đổi |
| Gửi xác nhận trùng lặp (Double-click / Race Condition) | Khóa nút khi xử lý; Backend kiểm tra `ExpectedCurrentCheckOutDate` trong Transaction + Concurrency Lock |
| Check-out khi còn công nợ nhưng không có quyền ngoại lệ | Giao diện và Backend chặn Check-out, yêu cầu ghi nhận thanh toán bổ sung trước |
| Check-out khi còn công nợ có quyền ngoại lệ nhưng bỏ trống lý do | Bắt buộc nhập lý do tối thiểu 5 ký tự trước khi cho phép hoàn tất |
| Khách thanh toán online phần còn thiếu từ tab cũ | Backend luôn tính lại `OutstandingAmount` mới nhất tại thời điểm khởi tạo giao dịch online |

---

# 9. Phạm vi loại trừ (Out of Scope)

- Rút ngắn thời gian lưu trú (*Early Check-out / Shorten Stay*) và hoàn tiền cho các đêm chưa ở.
- Đổi Room Type hoặc đổi phòng vật lý ngay bên trong cùng một thao tác Extend Stay (thực hiện tách biệt qua chức năng Room Change hoặc tạo Booking nối tiếp).
- Gia hạn riêng lẻ từng phòng trong một Booking nhiều phòng (MVP gia hạn đồng loạt toàn bộ phòng của Booking).
- Khách hàng tự khởi tạo yêu cầu gia hạn trực tiếp trên Customer Portal (MVP chỉ hiển thị thông tin sau khi Lễ tân gia hạn và hỗ trợ thanh toán phần `OutstandingAmount`).
- Receptionist tự nhập giá chiết khấu tùy ý ngoài bảng giá hệ thống.

---

# 10. Làm rõ nghiệp vụ (Clarifications)

## Phiên 2026-11-27

1. **Q1 — Thanh toán bổ sung tại quầy (`MarkPaid` / Payment Management)**: Cho phép nhập số tiền thu linh hoạt (`Amount`), mặc định điền sẵn đúng `OutstandingAmount` để Lễ tân thu đủ chỉ với 1 lần nhấn, đồng thời cho phép nhập số tiền nhỏ hơn để thu từng phần (tự cập nhật `PaymentStatus = PartiallyPaid`) và chặn nhập số tiền `<= 0` hoặc vượt quá `OutstandingAmount`.
2. **Q2 — Xử lý CTA/CTD trên Rate Plan khi gia hạn (`BR-004`)**: Bỏ qua `CTA` (vì khách đã Check-in và đang ở sẵn), nhưng **vẫn áp dụng `CTD`** vào ngày `NewCheckOutDate`. Nếu Rate Plan gốc bị dính `CTD`, bị tắt (`HotelRatePlan.IsActive == false`), bị xóa mềm hoặc Booking cũ không có `RatePlanId`, hệ thống báo lý do rõ ràng và yêu cầu Lễ tân chọn Rate Plan thay thế còn khả dụng.
3. **Q3 — Phạm vi thanh toán trực tuyến trên `/my-bookings` (`US4 AC-005`)**: Mở rộng `InitiateOnlinePayment` cho phép khách thanh toán online phần `OutstandingAmount` cả khi Booking đang `CheckedIn` **và** khi đã `Completed` (trường hợp được duyệt Check-out còn công nợ).
4. **Q4 — Tương thích dữ liệu cũ khi tính `TotalPaidAmount` (`US4 AC-001`)**: Tính thuần 100% từ bảng `AppPaymentTransactions` theo công thức `SUM(Succeeded) - SUM(Refunded)` (không dùng `DepositAmount` trong runtime), đi kèm migration backfill 1 giao dịch lịch sử `Succeeded` cho các Booking cũ đang ở trạng thái `Paid` trước `RM-016` nhưng chưa có bản ghi giao dịch nào.
5. **Q5 — Hiển thị Lịch sử gia hạn & Nhật ký kiểm toán (`FR-015`, `FR-020`)**: Hiển thị **Lịch sử gia hạn** (`BookingStayExtension`) trực tiếp trong Drawer chi tiết Booking (cả Frontdesk và Manager), và hiển thị **Audit Log** (`StayOperationAuditLog`) trong Drawer chi tiết Booking của Manager (kèm API tra cứu/lọc theo khách sạn).

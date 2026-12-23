# Đặc Tả Tính Năng: Thanh Toán Đặt Phòng Trực Tuyến & Xác Nhận Thu Tiền Quầy Lễ Tân (RM-016)

**Nhánh Tính Năng**: `016-booking-online-payment-settlement`  
**Ngày Tạo**: 2026-11-26  
**Trạng Thái**: Đã làm rõ (Clarified)  
**Mã Roadmap**: `RM-016`  
**Đầu vào**: "Thêm vào roadmap chức năng thanh toán đặt phòng, tích hợp thanh toán online. Khi thanh toán thành công, tự động cập nhập Status thành Paid. Đồng thời bổ sung nhãn chờ thanh toán và nút xác nhận đã thu tiền/ hủy đơn bên Lễ Tân"

## Làm Rõ Yêu Cầu (Clarifications)

### Phiên 2026-11-26
- **Q1 — Cổng thanh toán trực tuyến ưu tiên**: Chọn **VNPay Sandbox thực kèm Cổng mô phỏng nội bộ dự phòng** — tích hợp đầy đủ chuẩn VNPay Sandbox (ký HMAC-SHA512, Return URL & IPN), đồng thời tự động kích hoạt chế độ **Cổng thanh toán mô phỏng nội bộ** (có ký HMAC phía Backend và cho phép chọn kết quả Thành công / Thất bại / Hủy) khi chưa cấu hình `TmnCode` / `HashSecret` để kiểm thử ngay trên môi trường phát triển.
- **Q2 — Phạm vi nút "Xác nhận đã thu tiền" bên Lễ tân**: Áp dụng cho **mọi đơn chưa thanh toán đủ** (`Unpaid` / `PartiallyPaid`) ở các trạng thái đang hiệu lực: với đơn `PendingPayment` sẽ tự động cập nhật `PaymentStatus = Paid` và chuyển `BookingStatus = Confirmed`; với đơn `PendingConfirmation`, `Confirmed`, `CheckedIn` (như đơn `PayAtHotel`) sẽ cập nhật `PaymentStatus = Paid` và giữ nguyên trạng thái lưu trú hiện tại.
- **Q3 — Điều hướng sau khi khách tạo đơn `PendingPayment`**: Điều hướng vào trang **Xác nhận đặt phòng (`/booking/confirmation/:id`)** kèm khung CTA **Thanh toán ngay** nổi bật (và vẫn hỗ trợ bấm **Thanh toán ngay** từ trang `/my-bookings`).

---

## Kịch Bản Người Dùng & Kiểm Thử *(bắt buộc)*

### Câu Chuyện Người Dùng 1 — Khách Hàng Thanh Toán Đặt Phòng Trực Tuyến (Ưu tiên: P1)

Khách hàng sau khi đặt một gói giá yêu cầu thanh toán trước (`PendingPayment`) muốn thanh toán trực tuyến ngay từ trang **Xác nhận đặt phòng** (`/booking/confirmation/:id`) hoặc từ danh sách **Đơn đặt phòng của tôi** (`/my-bookings`). Khi hoàn tất giao dịch qua cổng thanh toán online, hệ thống tự động xác thực kết quả giao dịch, cập nhật trạng thái thanh toán của đơn thành **Đã thanh toán (`Paid`)**, cập nhật trạng thái đơn sang **Đã xác nhận (`Confirmed`)** và hiển thị biên nhận thanh toán thành công để khách yên tâm chờ nhận phòng.

**Lý do ưu tiên**: Đây là mắt xích cốt lõi khép kín luồng đặt phòng trực tuyến (`RM-014`), giải quyết trực tiếp việc các đơn `PendingPayment` hiện không thể hoàn tất thanh toán để chuyển sang quy trình vận hành của khách sạn.

**Kiểm thử độc lập**: Tạo một đơn đặt phòng thuộc gói *Thanh toán trước* → mở trang xác nhận đơn hoặc `/my-bookings` → bấm **Thanh toán ngay** → hoàn tất giao dịch trên cổng thanh toán → quay về trang kết quả thanh toán và kiểm tra đơn tự động chuyển sang `PaymentStatus = Paid`, `BookingStatus = Confirmed`, lịch sử giao dịch được lưu đầy đủ.

**Kịch bản nghiệm thu**:

1. **Cho trước** khách hàng sở hữu một đơn đặt phòng đang ở trạng thái **Chờ thanh toán (`PendingPayment`)** và chưa thanh toán (`Unpaid`), **Khi** khách mở trang Xác nhận đặt phòng (`/booking/confirmation/:id`) hoặc trang Đơn đặt phòng của tôi (`/my-bookings`), **Thì** hệ thống hiển thị rõ số tiền cần thanh toán và nút **Thanh toán ngay**.
2. **Cho trước** khách bấm **Thanh toán ngay** cho đơn `PendingPayment`, **Khi** hệ thống khởi tạo phiên thanh toán, **Thì** hệ thống tạo bản ghi giao dịch chờ xử lý (`Pending`), tính số tiền cần thu 100% từ dữ liệu đơn phía máy chủ (không tin giá trị từ trình duyệt) và điều hướng khách tới cổng thanh toán trực tuyến.
3. **Cho trước** khách hoàn tất thanh toán thành công trên cổng thanh toán và được chuyển về trang kết quả thanh toán (`/booking/payment/return`), **Khi** máy chủ xác thực thành công chữ ký giao dịch và đối chiếu khớp số tiền với đơn đặt phòng, **Thì** hệ thống tự động cập nhật giao dịch thành `Succeeded`, cập nhật `PaymentStatus = Paid` (hoặc `PartiallyPaid` nếu là chính sách đặt cọc), cập nhật số tiền đã thu và tự động chuyển `BookingStatus` từ `PendingPayment` sang `Confirmed`.
4. **Cho trước** cổng thanh toán gửi thông báo kết quả (callback/IPN) lặp lại nhiều lần cho cùng một mã giao dịch đã thành công, **Khi** máy chủ tiếp nhận các lần gọi sau, **Thì** hệ thống xử lý an toàn theo nguyên tắc chống trùng lặp (*Idempotent*), không ghi nhận thanh toán hai lần và giữ nguyên trạng thái `Paid` / `Confirmed`.
5. **Cho trước** khách hủy thao tác trên cổng thanh toán hoặc giao dịch bị từ chối/thất bại, **Khi** khách quay về trang kết quả thanh toán, **Thì** giao dịch được đánh dấu `Failed` / `Cancelled`, đơn đặt phòng vẫn giữ trạng thái `PendingPayment` & `Unpaid`, và khách được cung cấp nút **Thử thanh toán lại**.

---

### Câu Chuyện Người Dùng 2 — Lễ Tân Nhận Diện Đơn Chờ Thanh Toán & Xác Nhận Đã Thu Tiền Tại Quầy (Ưu tiên: P1)

Lễ tân khi làm việc tại màn hình **Quản lý Đặt phòng** (`/frontdesk/reservations`) cần nhìn thấy rõ ràng nhãn trạng thái **Chờ thanh toán** (thay vì badge trống màu xám như hiện tại), lọc được các đơn đang chờ thanh toán, và có nút **Xác nhận đã thu tiền** để ghi nhận trường hợp khách chuyển khoản trực tiếp hoặc thanh toán tại quầy. Sau khi Lễ tân xác nhận đã thu tiền, đơn tự động chuyển sang **Đã thanh toán (`Paid`)** và **Đã xác nhận (`Confirmed`)**, mở khóa ngay các nút **Gán phòng** và **Check-in**.

**Lý do ưu tiên**: Giúp Lễ tân vận hành trọn vẹn các đơn đặt phòng online chưa qua cổng hoặc thanh toán trực tiếp tại quầy mà không bị tắc ở bước gán phòng.

**Kiểm thử độc lập**: Đăng nhập tài khoản Lễ tân thuộc đúng khách sạn → mở `/frontdesk/reservations` → kiểm tra đơn `PendingPayment` hiển thị badge **Chờ thanh toán** → mở Drawer chi tiết → bấm **Xác nhận đã thu tiền**, chọn phương thức thu tiền (Tiền mặt / Chuyển khoản / Thẻ tại quầy) và xác nhận → kiểm tra đơn chuyển sang `Paid` và `Confirmed`, đồng thời các nút **Gán phòng** và **Check-in** xuất hiện ngay lập tức.

**Kịch bản nghiệm thu**:

1. **Cho trước** khách sạn có các đơn đặt phòng ở trạng thái `PendingPayment`, **Khi** Lễ tân truy cập `/frontdesk/reservations` (hoặc Quản lý khách sạn truy cập `/manager/bookings`), **Thì** bảng danh sách, bộ lọc trạng thái và Drawer chi tiết hiển thị đầy đủ nhãn **Chờ thanh toán** (hỗ trợ song ngữ Việt – Anh) thay vì bị trống.
2. **Cho trước** Lễ tân mở Drawer chi tiết một đơn ở trạng thái `PendingPayment` và `Unpaid`, **Khi** xem thanh nút thao tác, **Thì** hệ thống hiển thị hai hành động chính: **Xác nhận đã thu tiền** và **Hủy đơn**.
3. **Cho trước** Lễ tân bấm **Xác nhận đã thu tiền**, **Khi** chọn phương thức thanh toán thực tế (Tiền mặt, Chuyển khoản ngân hàng, Quẹt thẻ tại quầy), nhập mã tham chiếu/ghi chú (tùy chọn) và xác nhận, **Thì** hệ thống lưu một giao dịch thanh toán thủ công (`ManualSettlement`), cập nhật `PaymentStatus = Paid`, cập nhật `BookingStatus = Confirmed` và hiển thị thông báo thành công.
4. **Cho trước** đơn vừa được Lễ tân xác nhận đã thu tiền thành công, **Khi** Drawer chi tiết tải lại ngay sau đó, **Thì** trạng thái hiển thị **Đã xác nhận** + **Đã thanh toán**, và các nút **Gán phòng**, **Chỉnh sửa**, **Check-in** hoạt động bình thường.
5. **Cho trước** Lễ tân thuộc Khách sạn A cố gắng gọi API xác nhận thu tiền cho đơn thuộc Khách sạn B, **Khi** máy chủ kiểm tra phân quyền theo cơ sở được phân công, **Thì** hệ thống từ chối yêu cầu với lỗi truy cập trái phép.

---

### Câu Chuyện Người Dùng 3 — Lễ Tân Hủy Đơn Chờ Thanh Toán Quá Hạn Hoặc Theo Yêu Cầu Khách (Ưu tiên: P2)

Lễ tân cần có nút **Hủy đơn** ngay trong Drawer chi tiết đối với các đơn đang ở trạng thái **Chờ thanh toán (`PendingPayment`)** (khi khách không thanh toán quá thời hạn hoặc liên hệ báo hủy) để giải phóng quỹ phòng trống cho khách khác đặt.

**Lý do ưu tiên**: Tránh tình trạng đơn `PendingPayment` bị treo vĩnh viễn không hủy được, làm kẹt danh sách đặt phòng của Lễ tân.

**Kiểm thử độc lập**: Mở Drawer một đơn `PendingPayment` tại `/frontdesk/reservations` → bấm **Hủy đơn** → nhập lý do hủy bắt buộc → xác nhận → kiểm tra đơn chuyển sang `Cancelled`, lý do hủy được lưu và đơn không còn giữ chỗ/chờ thanh toán.

**Kịch bản nghiệm thu**:

1. **Cho trước** Lễ tân mở Drawer một đơn `PendingPayment`, **Khi** bấm **Hủy đơn** và nhập lý do hủy hợp lệ, **Thì** hệ thống chuyển `BookingStatus` sang `Cancelled`, lưu `CancellationReason`, đồng thời hủy mọi giao dịch đang chờ (`Pending`) gắn với đơn đó.
2. **Cho trước** Lễ tân bấm **Hủy đơn** nhưng để trống lý do hủy, **Khi** bấm xác nhận, **Thì** hệ thống chặn thao tác và hiển thị thông báo yêu cầu nhập lý do hủy.
3. **Cho trước** đơn `PendingPayment` đã bị Lễ tân hủy, **Khi** khách hàng mở lại đơn hoặc thử bấm thanh toán từ tab cũ, **Thì** máy chủ từ chối khởi tạo phiên thanh toán và thông báo đơn không còn ở trạng thái chờ thanh toán.

---

### Câu Chuyện Người Dùng 4 — Tra Cứu Lịch Sử Giao Dịch Thanh Toán Của Đơn Đặt Phòng (Ưu tiên: P3)

Khách hàng và Lễ tân muốn xem lại thông tin thanh toán của đơn (mã giao dịch, phương thức thanh toán, số tiền đã thanh toán, thời điểm thanh toán, trạng thái giao dịch) trong chi tiết đơn để dễ dàng đối chiếu khi cần hỗ trợ.

**Lý do ưu tiên**: Tăng độ minh bạch và hỗ trợ đối soát giữa khách hàng và bộ phận lễ tân khi phát sinh khiếu nại hoặc kiểm tra công nợ.

**Kiểm thử độc lập**: Sau khi một đơn được thanh toán online hoặc Lễ tân xác nhận đã thu tiền → mở trang chi tiết xác nhận đơn bên Khách hàng và Drawer chi tiết bên Lễ tân → xác minh thông tin giao dịch gần nhất (mã giao dịch, phương thức, số tiền, thời gian) được hiển thị chính xác.

**Kịch bản nghiệm thu**:

1. **Cho trước** đơn đặt phòng đã có ít nhất một giao dịch thanh toán thành công (online hoặc thu tại quầy), **Khi** Khách hàng xem `/booking/confirmation/:id` hoặc Lễ tân xem Drawer chi tiết tại `/frontdesk/reservations`, **Thì** hệ thống hiển thị phương thức thanh toán, số tiền đã thanh toán, mã tham chiếu giao dịch và thời điểm thanh toán.

---

### Các Trường Hợp Biên & Xử Lý Ngoại Lệ (Edge Cases)

- **Thanh toán đồng thời (Race Condition)**: Khách đang ở bước cuối cổng thanh toán online đồng thời Lễ tân bấm **Xác nhận đã thu tiền** (hoặc ngược lại). Hệ thống phải kiểm tra trạng thái hiện tại trong giao dịch nguyên tử / khóa đồng bộ; nếu đơn đã `Paid`, không ghi nhận thu tiền lần 2 và hiển thị trạng thái đã thanh toán.
- **Giả mạo tham số callback từ trình duyệt**: Người dùng tự sửa query string trên URL `/booking/payment/return` (ví dụ sửa mã thành công `00` hoặc sửa số tiền). Máy chủ bắt buộc kiểm tra chữ ký mật mã (*HMAC/Checksum*) và đối chiếu số tiền với `PaymentTransaction.Amount` đã lưu trước đó; mọi sai lệch đều bị từ chối và ghi log cảnh báo.
- **Số tiền giao dịch không khớp**: Nếu cổng thanh toán trả về số tiền khác với `ExpectedPaymentAmount` của đơn, máy chủ từ chối cập nhật `Paid`, đánh dấu giao dịch bất thường (`Failed`) và giữ nguyên `PendingPayment`.
- **Khách thanh toán cho đơn không thuộc về mình**: Máy chủ kiểm tra quyền sở hữu (`Booking.GuestId == CurrentUser.Id` hoặc email khớp chủ đơn) trước khi tạo phiên thanh toán hoặc trả thông tin giao dịch.
- **Đơn đã bị hủy hoặc đã thanh toán nhưng khách bấm lại nút thanh toán**: Máy chủ trả về lỗi nghiệp vụ rõ ràng và không tạo phiên giao dịch mới.
- **Gói giá `PayAtHotel` (Thanh toán tại khách sạn)**: Đơn `PayAtHotel` khởi tạo ở trạng thái `PendingConfirmation` và `Unpaid` — Lễ tân vẫn có thể dùng nút **Xác nhận đã thu tiền** khi khách thanh toán lúc nhận phòng/trả phòng mà không làm sai luồng `Confirmed`/`CheckedIn` hiện có.

---

## Yêu Cầu Chức Năng & Dữ Liệu *(bắt buộc)*

### Yêu Cầu Chức Năng (Functional Requirements)

- **FR-001**: Hệ thống PHẢI cho phép khách hàng đã đăng nhập khởi tạo phiên thanh toán trực tuyến cho các đơn đặt phòng thuộc sở hữu của mình đang ở trạng thái `PendingPayment` và chưa thanh toán (`Unpaid`), từ cả trang Xác nhận đặt phòng (`/booking/confirmation/:id`) và trang Đơn đặt phòng của tôi (`/my-bookings`).
- **FR-002**: Hệ thống PHẢI tính toán số tiền cần thanh toán hoàn toàn tại Backend dựa trên `ExpectedPaymentAmount` (hoặc `TotalAmount`) của đơn đặt phòng, tuyệt đối không nhận số tiền thanh toán từ phía client.
- **FR-003**: Hệ thống PHẢI tích hợp cổng thanh toán trực tuyến **VNPay Sandbox** (xác thực chữ ký HMAC-SHA512 hai chiều cho Return URL & IPN), đồng thời hỗ trợ **Cổng thanh toán mô phỏng nội bộ** (Simulated Online Checkout có ký HMAC phía Backend) **CHỈ ĐƯỢC PHÉP kích hoạt trong môi trường `Development`** khi chưa cấu hình `TmnCode`/`HashSecret` và đã khai báo `SimulatedSecret` (`IsDevelopmentSimulationAllowed`); ở Staging/Production bắt buộc từ chối nếu thiếu cấu hình cổng thanh toán thật.
- **FR-004**: Khi nhận kết quả thanh toán thành công đã xác thực chữ ký và khớp số tiền (qua trang Return và/hoặc Webhook/IPN), hệ thống PHẢI tự động cập nhật trạng thái giao dịch thành `Succeeded`, cập nhật `Booking.PaymentStatus = Paid` (hoặc `PartiallyPaid` nếu thu một phần), và **chỉ tự động chuyển `Booking.BookingStatus` từ `PendingPayment` sang `Confirmed` khi `TotalPaid >= ExpectedPaymentAmount`** (thu một phần nhỏ hơn mức yêu cầu không tự xác nhận đơn). **Trường hợp callback thanh toán thành công đến trễ sau khi đơn đã bị hủy (`Cancelled`/`NoShow`)**: hệ thống TUYỆT ĐỐI không lật lại trạng thái đơn đã hủy (tránh overbooking phòng đã giải phóng), đồng thời ghi nhận log đối soát/cảnh báo kế toán để thực hiện hoàn tiền cho khách.
- **FR-005**: Hệ thống PHẢI đảm bảo tính chống xử lý trùng lặp (*Idempotency*) cho mọi callback/IPN thanh toán và thao tác xác nhận thu tiền để không cập nhật lặp hoặc sinh lỗi khi nhận nhiều thông báo cho cùng một giao dịch.
- **FR-006**: Hệ thống PHẢI cung cấp trang kết quả thanh toán dành cho khách hàng (`/booking/payment/return`) hiển thị rõ ràng trạng thái giao dịch (Thành công / Thất bại / Đã hủy), mã đơn đặt phòng, mã giao dịch, số tiền và nút điều hướng quay lại chi tiết đơn hoặc thử thanh toán lại (nếu thất bại).
- **FR-007**: Hệ thống PHẢI hiển thị đầy đủ nhãn trạng thái **Chờ thanh toán** (`BookingStatus.PendingPayment = 8`) và tùy chọn lọc tương ứng tại phân hệ Quầy Lễ tân (`/frontdesk/reservations`) và Quản lý khách sạn (`/manager/bookings`), đồng bộ song ngữ Việt – Anh (`vi.json`, `en.json`).
- **FR-008**: Hệ thống PHẢI bổ sung nút **Xác nhận đã thu tiền** trong Drawer chi tiết đặt phòng của Lễ tân cho mọi đơn chưa thanh toán đủ công nợ (`OutstandingAmount > 0`), bao gồm `PendingPayment`, `PendingConfirmation`, `Confirmed`, `CheckedIn`, **và cả đơn `Completed` còn công nợ sau Check-out** (đồng bộ `017`). Chặn thu tiền trên đơn `Cancelled` và `NoShow`.
- **FR-009**: Khi Lễ tân thực hiện **Xác nhận đã thu tiền**, hệ thống PHẢI yêu cầu chọn phương thức thu tiền (Tiền mặt, Chuyển khoản ngân hàng, Thẻ tại quầy), cho phép nhập số tiền thu (toàn bộ hoặc một phần) và mã tham chiếu/ghi chú, lưu một bản ghi `PaymentTransaction` gắn thông tin nhân viên thực hiện, tính lại `PaymentStatus` (`Paid` / `PartiallyPaid`), và nếu đơn đang ở `PendingPayment` thì **chỉ tự động chuyển `BookingStatus` sang `Confirmed` khi tổng tiền đã thanh toán đạt đủ `ExpectedPaymentAmount`**.
- **FR-010**: Hệ thống PHẢI mở khóa nút **Hủy đơn** trong Drawer chi tiết Lễ tân cho các đơn ở trạng thái `PendingPayment` (bắt buộc nhập lý do hủy), cập nhật `BookingStatus = Cancelled` và hủy các giao dịch thanh toán đang chờ (`Pending`) của đơn đó.
- **FR-011**: Hệ thống PHẢI kiểm soát phân quyền nghiêm ngặt: Khách hàng chỉ được khởi tạo và xem giao dịch của đơn do chính mình sở hữu; Lễ tân chỉ được xác nhận thu tiền và hủy đơn thuộc khách sạn mình được phân công (`UserHotelAssignment`).
- **FR-012**: Hệ thống PHẢI lưu trữ và hiển thị tóm tắt lịch sử giao dịch thanh toán (mã giao dịch, kênh/phương thức, số tiền, trạng thái, thời gian) trong chi tiết đơn của Khách hàng và Lễ tân.
- **FR-013**: Toàn bộ chuỗi văn bản hiển thị trên giao diện (nút, nhãn trạng thái, thông báo lỗi/thành công, hộp thoại xác nhận thu tiền) PHẢI được bản địa hóa đầy đủ cả Tiếng Việt (`vi.json`) và Tiếng Anh (`en.json`), không dùng văn bản cứng hay dữ liệu ảo (*Zero Mock Data*).
- **FR-014 (Thời hạn giữ phòng & Tự động hủy đơn Chờ thanh toán quá hạn)**: Mọi đơn ở trạng thái `PendingPayment` chỉ được giữ phòng tối đa **15 phút** kể từ thời điểm tạo đơn (cấu hình qua `VnPay:PendingPaymentExpirationMinutes`, mặc định `15` phút). Tiến trình nền `PendingPaymentExpirationWorker` chạy định kỳ mỗi **1 phút** (`VnPay:ExpirationCheckIntervalMinutes`) dưới khóa đồng thời (`IStayInventoryLockProvider`) để tự động chuyển các đơn `PendingPayment` quá hạn chưa thanh toán sang `Cancelled`, hủy toàn bộ giao dịch `Pending`, giải phóng phòng/tồn kho ngay lập tức và gửi thông báo tới khách hàng. Lễ tân vẫn có thể chủ động bấm **Hủy đơn** sớm hơn khi cần.

### Thực Thể Dữ Liệu Chính (Key Entities)

- **PaymentTransaction (Giao dịch thanh toán)**: Đại diện cho một lần khởi tạo thanh toán trực tuyến hoặc một lần ghi nhận thu tiền thủ công tại quầy cho một đơn đặt phòng. Các thuộc tính cốt lõi: mã giao dịch nội bộ (`TransactionCode`), liên kết `BookingId` & `HotelId` & `TenantId`, kênh thanh toán (`OnlineGateway` / `FrontdeskManual`), nhà cung cấp/phương thức (`VNPay`, `SimulatedGateway`, `Cash`, `BankTransfer`, `CardPos`), số tiền (`Amount`), đơn vị tiền tệ (`VND`), trạng thái giao dịch (`Pending`, `Succeeded`, `Failed`, `Cancelled`), mã tham chiếu từ cổng thanh toán (`GatewayTransactionNo`), mã phản hồi (`GatewayResponseCode`), thời điểm hoàn tất (`PaidAt`), người ghi nhận (nếu thu tại quầy) và ghi chú/dữ liệu đối soát.
- **Booking (Đơn đặt phòng — mở rộng hành vi)**: Tận dụng các trường sẵn có (`BookingStatus`, `PaymentStatus`, `ExpectedPaymentAmount`, `DepositAmount`, `TotalAmount`, `CancellationReason`), bổ sung quy tắc chuyển trạng thái hợp lệ từ `PendingPayment` → `Confirmed` (khi `Paid`) hoặc `PendingPayment` → `Cancelled` (khi hủy).

---

## Tiêu Chí Thành Công *(bắt buộc)*

### Kết Quả Đo Lường Được (Measurable Outcomes)

- **SC-001**: 100% đơn đặt phòng ở trạng thái `PendingPayment` sau khi thanh toán trực tuyến thành công đều tự động cập nhật sang `PaymentStatus = Paid` (hoặc `PartiallyPaid` theo chính sách cọc) và `BookingStatus = Confirmed` trong vòng dưới 3 giây sau khi cổng thanh toán phản hồi.
- **SC-002**: 100% các đơn `PendingPayment` hiển thị rõ nhãn **Chờ thanh toán** (không còn badge trống) ở cả tiếng Việt và tiếng Anh trên toàn bộ màn hình Quầy Lễ tân và Quản lý khách sạn.
- **SC-003**: Lễ tân có thể hoàn tất thao tác **Xác nhận đã thu tiền** cho một đơn `PendingPayment` trong tối đa 3 cú nhấp chuột (Mở chi tiết → Xác nhận đã thu tiền → Lưu), và ngay sau đó có thể bấm **Gán phòng** & **Check-in** mà không cần tải lại toàn bộ trang.
- **SC-004**: 100% các yêu cầu callback giả mạo chữ ký, sai số tiền hoặc gửi trùng lặp đều bị chặn/xử lý an toàn mà không làm sai lệch trạng thái thanh toán của đơn đặt phòng.
- **SC-005**: Lễ tân có thể hủy bất kỳ đơn `PendingPayment` nào kèm lý do bắt buộc trong vòng dưới 10 giây, giải phóng ngay trạng thái chờ thanh toán.

---

## Giả Định & Phạm Vi Loại Trừ (Assumptions & Out of Scope)

### Giả Định
- Đơn vị tiền tệ mặc định cho toàn bộ giao dịch thanh toán trong giai đoạn này là **VNĐ (`VND`)**, làm tròn theo đơn vị nghìn đồng giống `RM-014`.
- Khi thanh toán thành công (cả online lẫn Lễ tân xác nhận đã thu tiền) đối với đơn `PendingPayment`, đơn sẽ chuyển thẳng sang **`Confirmed` (Đã xác nhận)** để Lễ tân có thể gán phòng vật lý ngay mà không cần thêm bước duyệt thủ công.
- Đơn `PendingPayment` có thời hạn giữ phòng tự động **15 phút** (xử lý định kỳ mỗi 1 phút bởi `PendingPaymentExpirationWorker` theo `FR-014`) để tránh treo tồn kho phòng vô thời hạn; ngoài ra Lễ tân vẫn có thể chủ động hủy sớm bằng nút **Hủy đơn**.

### Ngoài Phạm Vi (Out of Scope)
- Hoàn tiền tự động qua API cổng thanh toán (*Automated Refund*) khi khách hủy đơn đã thanh toán (chỉ dừng ở ghi nhận trạng thái thanh toán).
- Xuất hóa đơn VAT điện tử và quyết toán dịch vụ phát sinh (Minibar, Spa, Laundry Folio).
- Thanh toán chia nhỏ nhiều đợt/nhiều thẻ trong cùng một giao dịch online.

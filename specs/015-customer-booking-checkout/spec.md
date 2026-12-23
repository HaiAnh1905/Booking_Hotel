# Đặc Tả Tính Năng: Thông Tin Đặt Phòng, Kiểm Tra, Tạo Đơn & Xác Nhận Đặt Phòng Cho Khách Hàng (RM-015)

**Nhánh tính năng (Feature Branch)**: `015-customer-booking-checkout`  
**Ngày tạo**: 2026-11-26  
**Cập nhật chuẩn hóa**: 2026-12-09  
**Trạng thái**: Hoàn tất & Chuẩn hóa (Synchronized)  
**Tham chiếu Roadmap**: RM-015  
**Đầu vào**: Mô tả từ người dùng: "RM-015 Khách hàng nhập thông tin cần thiết để khách sạn biết ai là người đặt phòng và ai sẽ trực tiếp lưu trú: Booking Information (Booker, Guest theo từng phòng, Special Requests), Booking Review, Booking Creation (kiểm tra lại phòng trống, giá, chống đặt trùng bằng `IdempotencyKey` và đối chiếu `ExpectedTotalAmount`), xử lý Payment Policy (`PayAtHotel`, `PayOnline`), Booking Confirmation (hiển thị chi tiết, gửi email, lưu vào My Bookings) trong tổng thể quy trình 9 bước Customer Booking."

---

## Ngữ Cảnh & Quy Trình Đặt Phòng Khách Hàng 9 Bước

Đặc tả này bao phủ **Bước 5 đến Bước 8** trong tổng thể quy trình 9 bước đặt phòng dành cho khách hàng trên nền tảng **Booking Hotel**, đồng thời kết nối liền mạch sang **Bước 9 (Đơn đặt phòng của tôi – My Bookings)**:

1. **Tìm kiếm khách sạn (Hotel Search)** *(đã hoàn thành ở RM-013 & RM-014)* — Tìm kiếm khách sạn và điều kiện lưu trú.
2. **Chi tiết khách sạn (Hotel Details)** *(đã hoàn thành ở RM-013)* — Xem hồ sơ, hình ảnh và quy định của khách sạn.
3. **Chọn hạng phòng & gói giá (Room & Rate Plan Selection)** *(đã hoàn thành ở RM-013)* — Chọn hạng phòng và gói giá phù hợp.
4. **Tóm tắt lựa chọn lưu trú (Stay Selection Summary)** *(đã hoàn thành ở RM-013)* — Kiểm tra phòng trống, sức chứa, giá và chính sách.
5. **Thông tin đặt phòng (Booking Information)** *(phạm vi đặc tả này)* — Nhập thông tin người đặt, thông tin khách lưu trú theo từng phòng và yêu cầu đặc biệt.
6. **Kiểm tra thông tin đặt phòng (Booking Review)** *(phạm vi đặc tả này)* — Xem lại toàn bộ thông tin, tổng chi phí và xác nhận điều khoản, chính sách.
7. **Tạo đơn & Thanh toán (Booking Creation & Payment)** *(phạm vi đặc tả này)* — Xác thực lại phòng trống và giá, chống đặt trùng phòng cuối cùng, tạo đơn đặt phòng và xử lý thanh toán theo chính sách gói giá.
8. **Xác nhận đặt phòng (Booking Confirmation)** *(phạm vi đặc tả này)* — Hiển thị mã đặt phòng cùng đầy đủ thông tin, gửi email xác nhận và lưu đơn vào My Bookings.
9. **Đơn đặt phòng của tôi (My Bookings)** *(chuyển tiếp liền mạch)* — Theo dõi, xem chi tiết (chỉnh sửa/hủy theo điều kiện sẽ mở rộng ở hạng mục kế tiếp).

**Quy tắc vòng đời cốt lõi**: Tuyệt đối KHÔNG tạo đơn đặt phòng chính thức khi khách chỉ mới chọn Hạng phòng hoặc Gói giá. Đơn đặt phòng chỉ được tạo khi khách hàng đã hoàn tất nhập Thông tin đặt phòng, kiểm tra lại ở bước Booking Review, đồng ý với điều khoản/chính sách và nhấn xác nhận đặt phòng.

---

## Làm Rõ Yêu Cầu (Clarifications)

### Phiên 2026-11-26

- Q: Khách vãng lai (chưa đăng nhập) có được phép hoàn tất đặt phòng trực tiếp không, hay bắt buộc phải đăng nhập trước khi vào trang Thông tin đặt phòng? → A: Bắt buộc đăng nhập trước khi đặt phòng; hệ thống tự động giữ nguyên phòng/gói giá đã chọn sau khi đăng nhập và gắn mọi đơn vào **My Bookings**.
- Q: Đối với các gói giá yêu cầu thanh toán trước (`Pay Online`), hệ thống nên xử lý bước thanh toán như thế nào trong phạm vi RM-015? → A: Ghi nhận đầy đủ `Payment Policy = PayOnline`, tổng số tiền cần thanh toán (`ExpectedPaymentAmount = TotalAmount`) và trạng thái `Pending Payment` / `Unpaid` với thời hạn giữ phòng mặc định **15 phút** (tự động hủy quá hạn qua `PendingPaymentExpirationWorker`), hiển thị hướng dẫn thanh toán trên trang Confirmation; tích hợp cổng thanh toán trực tuyến được thực hiện liền mạch ở `RM-016`.
- Q: Khi khách xác nhận một đơn đặt phòng theo chính sách **Pay at Hotel**, trạng thái ban đầu (`Booking Status`) của đơn nên là gì? → A: **Pending Confirmation** (Chờ khách sạn xác nhận), giữ chỗ phòng ngay lập tức để chống đặt trùng và đồng bộ sang danh sách chờ Lễ tân xác nhận.
- Q: Trong phạm vi RM-015, mục **My Bookings** cần hỗ trợ đến mức chức năng nào cho khách hàng? → A: Trang danh sách **My Bookings** (lọc theo trạng thái) và **Xem chi tiết đơn đặt phòng** (chỉ đọc); tách tính năng khách tự chỉnh sửa/hủy đơn (tính phạt hủy/hoàn tiền) sang hạng mục tiếp theo.
- Q: Khi khách hàng đặt từ 2 phòng trở lên và chính người đặt cũng lưu trú (không chọn "Đặt cho người khác"), việc nhập tên khách lưu trú cho các phòng còn lại (Phòng 2..N) nên áp dụng quy tắc nào? → A: Phòng 1 tự động lấy thông tin người đặt (cho phép sửa); Phòng 2..N tùy chọn nhập tên khách riêng (nếu để trống hệ thống tự mặc định theo tên người đặt phòng).
- Q: Các chính sách thanh toán hiện hành trên gói giá gồm những loại nào? → A: Hệ thống vận hành chuẩn hóa 2 chính sách thanh toán gắn với `RatePlan`: **`PayAtHotel`** (gói linh hoạt `IsRefundable = true`) và **`PayOnline`** (gói không hoàn hủy `IsRefundable = false`, thanh toán toàn bộ trực tuyến). Chính sách đặt cọc một phần sẽ chỉ mở rộng khi `RatePlan` bổ sung cấu hình tỷ lệ cọc.

---

## Kịch Bản Người Dùng & Kiểm Thử *(bắt buộc)*

### User Story 1 - Nhập Thông Tin Đặt Phòng Cho Một Hoặc Nhiều Phòng (Độ ưu tiên: P1)

Khách hàng sau khi chọn hạng phòng, gói giá, ngày nhận–trả phòng, số khách và số phòng tại trang Chi tiết khách sạn sẽ chuyển sang trang **Thông tin đặt phòng (Booking Information)**. Khách nhập thông tin người đặt phòng, chọn đặt cho bản thân hay đặt cho người khác, khai báo thông tin khách lưu trú theo từng phòng khi đặt nhiều phòng, và có thể thêm các yêu cầu đặc biệt.

**Lý do ưu tiên**: Thu thập chính xác thông tin người đặt, khách lưu trú theo từng phòng và yêu cầu đặc biệt là nền tảng bắt buộc trước khi có thể kiểm tra và tạo bất kỳ đơn đặt phòng nào.

**Kiểm thử độc lập**: Có thể kiểm thử trọn vẹn bằng cách đi từ Tóm tắt lựa chọn lưu trú sang trang Thông tin đặt phòng cho cả đơn 1 phòng (người đặt là người ở) và đơn 2 phòng (đặt cho người khác, nhập tên khách riêng cho từng phòng + yêu cầu đặc biệt), kiểm tra validation các trường bắt buộc và chuyển sang bước Kiểm tra thông tin mà chưa tạo đơn đặt phòng.

**Kịch bản chấp nhận (Acceptance Scenarios)**:

1. **Given** khách hàng đã xác thực lựa chọn lưu trú trên trang Chi tiết khách sạn, **When** nhấn tiếp tục đến trang Thông tin đặt phòng, **Then** hệ thống hiển thị thông tin khách sạn, hạng phòng, gói giá, ngày lưu trú, số phòng, số khách và bảng chi tiết giá từ hệ thống cùng biểu mẫu nhập Thông tin đặt phòng mà chưa tạo bản ghi đơn đặt phòng nào.
2. **Given** khách hàng đã đăng nhập mở trang Thông tin đặt phòng, **When** biểu mẫu được tải, **Then** Họ và tên, Địa chỉ email và Số điện thoại của người đặt được điền sẵn từ hồ sơ tài khoản và vẫn cho phép chỉnh sửa.
3. **Given** khách hàng bỏ trống trường bắt buộc của người đặt (Họ và tên, Email, Số điện thoại) hoặc nhập sai định dạng email/SĐT, **When** nhấn tiếp tục sang bước Kiểm tra thông tin, **Then** hệ thống chặn chuyển bước và hiển thị thông báo lỗi song ngữ rõ ràng ngay bên dưới từng trường; nhãn các trường bắt buộc có dấu sao màu đỏ (`*`) không in đậm.
4. **Given** khách hàng chọn đặt phòng cho người khác (người đặt không phải người lưu trú), **When** khu vực thông tin khách lưu trú mở rộng, **Then** khách hàng có thể nhập Họ và tên khách lưu trú (bắt buộc), Quốc tịch khách (tùy chọn) và Thông tin liên hệ khách (tùy chọn).
5. **Given** khách hàng đặt nhiều phòng (ví dụ 2 hoặc 3 phòng), **When** điền phần Thông tin khách lưu trú, **Then** biểu mẫu cung cấp khung khai báo khách riêng biệt cho từng phòng (Phòng 1, Phòng 2, ..., Phòng N) để khách sạn biết rõ ai lưu trú ở phòng nào.
6. **Given** khách hàng nhập Yêu cầu đặc biệt (giường phụ, phòng không hút thuốc, nhận phòng sớm, giờ dự kiến đến hoặc ghi chú khác), **When** xem khu vực Yêu cầu đặc biệt, **Then** hệ thống hiển thị rõ lưu ý rằng các yêu cầu đặc biệt không mặc nhiên được đảm bảo và cần khách sạn xác nhận.

---

### User Story 2 - Kiểm Tra Thông Tin Đặt Phòng & Xác Nhận Chính Sách Trước Khi Tạo Đơn (Độ ưu tiên: P1)

Sau khi nhập xong Thông tin đặt phòng, khách hàng chuyển sang bước **Kiểm tra thông tin đặt phòng (Booking Review)** nơi toàn bộ chi tiết đơn được trình bày đầy đủ để rà soát lần cuối. Khách hàng kiểm tra thông tin, đồng ý điều khoản đặt phòng và xác nhận chính sách hủy & thanh toán trước khi kích hoạt tạo đơn.

**Lý do ưu tiên**: Tránh đặt nhầm hoặc sai thông tin, đảm bảo minh bạch về giá và chính sách, đồng thời thực thi quy tắc chỉ tạo đơn sau khi khách xác nhận tường minh.

**Kiểm thử độc lập**: Có thể kiểm thử bằng cách hoàn tất bước Thông tin đặt phòng, kiểm tra trang Booking Review hiển thị đầy đủ thông tin người đặt, khách từng phòng, yêu cầu đặc biệt, bảng giá theo đêm, tổng tiền và chính sách; xác nhận nút đặt phòng bị chặn nếu chưa tick đồng ý điều khoản/chính sách; và quay lại chỉnh sửa thông tin mà không mất dữ liệu đã nhập.

**Kịch bản chấp nhận (Acceptance Scenarios)**:

1. **Given** khách hàng hoàn tất bước Thông tin đặt phòng và nhấn Tiếp tục, **When** bước Kiểm tra thông tin mở ra, **Then** trang hiển thị đầy đủ: tên & địa chỉ khách sạn, hạng phòng, gói giá, ngày nhận–trả phòng và số đêm, số phòng & số khách, thông tin người đặt, thông tin khách từng phòng, yêu cầu đặc biệt (kèm lưu ý không mặc nhiên đảm bảo), bảng phân tách giá theo đêm, tổng tiền thanh toán, chính sách hủy và chính sách thanh toán.
2. **Given** khách hàng đang ở bước Kiểm tra thông tin và phát hiện sai số điện thoại hoặc tên khách, **When** nhấn Quay lại chỉnh sửa, **Then** hệ thống quay về bước Thông tin đặt phòng và giữ nguyên toàn bộ dữ liệu đã nhập trước đó.
3. **Given** khách hàng chưa tick đồng ý điều khoản đặt phòng hoặc chưa xác nhận chính sách hủy và thanh toán, **When** cố gắng nhấn Xác nhận đặt phòng, **Then** hệ thống chặn gửi đơn và yêu cầu khách xác nhận đồng ý trước.

---

### User Story 3 - Tạo Đơn Chuẩn Xác Tại Hệ Thống, Chống Đặt Trùng Phòng Cuối & Xử Lý Chính Sách Thanh Toán (Độ ưu tiên: P1)

Khi khách nhấn **Xác nhận đặt phòng** ở bước Review, hệ thống thực hiện kiểm tra thẩm quyền phía máy chủ (phòng trống, giá, quy tắc gói giá, dữ liệu khách), bảo vệ chống đặt trùng khi hai khách cùng đặt phòng cuối cùng, tạo đơn đặt phòng chính thức, ghi nhận trạng thái thanh toán theo chính sách của gói giá và gán trạng thái đơn ban đầu phù hợp.

**Lý do ưu tiên**: Bảo vệ tính toàn vẹn doanh thu, chống overbooking phòng cuối cùng, đảm bảo không tin cậy dữ liệu giá từ trình duyệt và đồng bộ trạng thái đơn/thanh toán với quy trình vận hành khách sạn.

**Kiểm thử độc lập**: Có thể kiểm thử bằng cách xác nhận đơn với các chính sách thanh toán khác nhau (đặc biệt `Pay at Hotel`) và giả lập 2 yêu cầu xác nhận đồng thời cho phòng trống cuối cùng, đảm bảo chỉ có đúng 1 đơn thành công và yêu cầu còn lại nhận thông báo hết phòng rõ ràng.

**Kịch bản chấp nhận (Acceptance Scenarios)**:

1. **Given** khách hàng xác nhận một đơn hợp lệ theo chính sách `Pay at Hotel`, **When** hệ thống xử lý xác nhận, **Then** hệ thống kiểm tra lại phòng trống thực tế, tính lại tổng tiền từ quy tắc bảng giá hiện hành, kiểm tra tính hợp lệ của thông tin khách, tạo đơn với Mã đặt phòng duy nhất, giữ chỗ phòng trống ngay lập tức, ghi nhận Trạng thái thanh toán là **Chưa thanh toán (Unpaid)** (không cần thanh toán trực tuyến lúc đặt) và đặt Trạng thái đơn ban đầu là **Chờ xác nhận (Pending Confirmation)**.
2. **Given** khách hàng xác nhận một đơn có gói giá yêu cầu thanh toán trực tuyến trước (`Pay Online`), **When** hệ thống xử lý xác nhận, **Then** hệ thống tạo đơn với Trạng thái thanh toán **Chưa thanh toán (Unpaid)**, ghi nhận `ExpectedPaymentAmount = TotalAmount`, đặt Trạng thái đơn là **Chờ thanh toán (Pending Payment)** với thời hạn giữ phòng **15 phút** và hiển thị nút/hướng dẫn thanh toán trực tuyến trên màn hình Xác nhận đặt phòng.
3. **Given** chỉ còn đúng 1 phòng trống cho hạng phòng và khoảng ngày đã chọn, **When** hai khách hàng nhấn Xác nhận đặt phòng cùng một thời điểm, **Then** hệ thống tuần tự hóa kiểm tra tồn kho để chỉ đúng 1 đơn được tạo thành công, còn khách thứ hai nhận thông báo phòng đã hết và không phát sinh overbooking.
4. **Given** giá phòng, phòng trống hoặc hạn chế CTA/CTD thay đổi trong khoảng thời gian khách đang điền biểu mẫu, **When** hệ thống kiểm tra lại lúc xác nhận, **Then** hệ thống từ chối dữ liệu cũ, thông báo rõ cho khách về thay đổi (ví dụ hết phòng hoặc giá đã cập nhật) và không tạo đơn theo mức giá cũ.

---

### User Story 4 - Xác Nhận Đặt Phòng, Gửi Email Thông Báo & Xem Trong My Bookings (Độ ưu tiên: P2)

Ngay sau khi đơn đặt phòng được tạo thành công, khách hàng thấy trang **Xác nhận đặt phòng (Booking Confirmation)** với Mã đặt phòng và đầy đủ thông tin, nhận được email xác nhận, và có thể xem lại đơn vừa tạo trong mục **My Bookings**.

**Lý do ưu tiên**: Cung cấp bằng chứng đặt phòng tức thì cho khách hàng, đồng thời kết nối trơn tru sang trải nghiệm tự tra cứu (My Bookings) và phân hệ vận hành của Lễ tân khách sạn.

**Kiểm thử độc lập**: Có thể kiểm thử bằng cách hoàn tất đặt phòng, kiểm tra toàn bộ các trường bắt buộc hiển thị trên trang Xác nhận, kiểm tra email xác nhận được gửi tới email người đặt, và mở trang **My Bookings** (cùng màn hình chi tiết đơn) để xác nhận đơn mới xuất hiện với trạng thái & dữ liệu chính xác.

**Kịch bản chấp nhận (Acceptance Scenarios)**:

1. **Given** đơn đặt phòng vừa được tạo thành công, **When** khách hàng được chuyển tới trang Xác nhận đặt phòng, **Then** trang hiển thị đầy đủ: Mã đặt phòng (`Booking Reference / Booking Code`), Tên khách sạn, Thông tin phòng và Gói giá (`Rate Plan`), Ngày Check-in / Check-out, Thông tin người đặt (và thông tin khách lưu trú từng phòng), Yêu cầu đặc biệt, Tổng tiền, Trạng thái thanh toán (`Payment Status`), Trạng thái đặt phòng (`Booking Status`) và Chính sách nhận phòng / trả phòng.
2. **Given** đơn đặt phòng vừa được tạo thành công, **When** quá trình xác nhận hoàn tất, **Then** hệ thống gửi email xác nhận (gồm mã đặt phòng, thông tin khách sạn, ngày lưu trú, hạng phòng/gói giá, tổng tiền và chính sách) tới địa chỉ email người đặt. (Nếu máy chủ email gặp lỗi tạm thời, đơn đặt phòng vẫn được giữ nguyên và lỗi gửi mail được ghi log mà không làm mất đơn.)
3. **Given** khách hàng đã đăng nhập hoàn tất đặt phòng, **When** nhấn "Xem đơn đặt phòng của tôi" hoặc mở mục **My Bookings**, **Then** đơn mới xuất hiện ngay trong danh sách và có thể nhấn vào để xem đầy đủ chi tiết đơn.
4. **Given** đơn đặt phòng vừa được tạo cho một khách sạn, **When** Lễ tân hoặc Quản lý của khách sạn đó mở danh sách đặt phòng, **Then** đơn lập tức xuất hiện đúng chi nhánh kèm đầy đủ thông tin người đặt, khách từng phòng, yêu cầu đặc biệt, trạng thái thanh toán và trạng thái đơn.

---

### Các Trường Hợp Biên (Edge Cases)

- **Chưa đăng nhập khi nhấn đặt phòng**: Nếu người dùng chưa đăng nhập nhấn tiếp tục đặt phòng hoặc truy cập trực tiếp URL đặt phòng, hệ thống bảo toàn nguyên vẹn lựa chọn (khách sạn, hạng phòng, gói giá, ngày, số khách, số phòng), chuyển hướng sang trang Đăng nhập, và sau khi đăng nhập thành công đưa thẳng họ về trang Thông tin đặt phòng với đầy đủ lựa chọn cũ.
- **Thiếu hoặc sai lệch phiên/URL**: Nếu truy cập trang Thông tin đặt phòng với ngày quá khứ, thiếu tham số hoặc mã khách sạn/hạng phòng/gói giá không hợp lệ, hệ thống hiển thị trạng thái lỗi rõ ràng kèm nút quay về Chi tiết khách sạn hoặc Tìm kiếm khách sạn.
- **Tranh chấp phòng trống cuối cùng (Race Condition)**: Hai khách nhấn xác nhận phòng cuối cùng cùng lúc; hệ thống bảo đảm kiểm tra nguyên tử sao cho tổng số phòng đã đặt không bao giờ vượt quá số phòng vật lý khả dụng.
- **Thay đổi giá giữa phiên đặt phòng**: Nếu Quản lý khách sạn cập nhật giá hoặc thêm ghi đè giá trong lúc khách đang điền biểu mẫu, bước kiểm tra lại phía máy chủ phát hiện sai lệch, thông báo giá mới và yêu cầu khách xác nhận lại trước khi tạo đơn.
- **Bật CTA/CTD hoặc Đóng phòng giữa phiên**: Nếu phòng bị chuyển sang bảo trì/đóng phòng hoặc bật khóa nhận/trả phòng trước lúc xác nhận, hệ thống chặn tạo đơn và hiển thị lý do song ngữ rõ ràng.
- **Lỗi gửi email xác nhận**: Nếu SMTP tạm thời không kết nối được, đơn đặt phòng vẫn được lưu thành công, trang Xác nhận vẫn hiển thị bình thường và lỗi gửi email được ghi nhận vào log hệ thống.
- **Chống nhấn đúp nút xác nhận (Duplicate Submit)**: Nếu khách nhấn đúp nút "Xác nhận đặt phòng" hoặc thử lại do mạng chậm, hệ thống ngăn tạo ra hai đơn trùng lặp cho cùng một thao tác đặt.
- **Thiếu thông tin khách trên nhiều phòng**: Khi khách chọn "Đặt phòng cho người khác" cho đơn nhiều phòng, hệ thống yêu cầu nhập tối thiểu họ tên khách lưu trú chính (Phòng 1); các phòng còn lại (Phòng 2..N) nếu để trống sẽ tự mặc định theo tên khách chính (hoặc theo tên người đặt nếu người đặt có lưu trú) để tránh chặn thao tác khi khách chưa chốt danh sách người đi cùng.

---

## Yêu Cầu Chức Năng & Dữ Liệu *(bắt buộc)*

### Yêu Cầu Chức Năng (Functional Requirements)

#### Thông Tin Đặt Phòng (Bước 5)
- **FR-001**: Hệ thống PHẢI cung cấp trang Thông tin đặt phòng yêu cầu đăng nhập, đi tới từ luồng Chi tiết khách sạn / Tóm tắt lựa chọn lưu trú, mang theo thông tin khách sạn, hạng phòng, gói giá, ngày nhận–trả phòng, số khách và số phòng. Người dùng chưa đăng nhập PHẢI được chuyển hướng sang đăng nhập đồng thời giữ nguyên lựa chọn lưu trú để quay lại trực tiếp trang Thông tin đặt phòng sau khi đăng nhập.
- **FR-002**: Hệ thống TUYỆT ĐỐI KHÔNG tạo bản ghi Booking chính thức trước khi khách hoàn tất Thông tin đặt phòng, rà soát ở bước Booking Review và nhấn xác nhận đặt phòng.
- **FR-003**: Hệ thống PHẢI thu thập **Thông tin người đặt (Booker Information)**: Họ và tên (bắt buộc), Địa chỉ email (bắt buộc, đúng định dạng email), Số điện thoại (bắt buộc, đúng định dạng SĐT) và Quốc gia / Quốc tịch (tùy chọn).
- **FR-004**: Hệ thống PHẢI tự động điền sẵn Thông tin người đặt (Họ tên, Email, SĐT) từ tài khoản đang đăng nhập và vẫn cho phép người dùng chỉnh sửa cho đơn này.
- **FR-005**: Hệ thống PHẢI cho phép khách chọn người đặt đồng thời là người lưu trú hoặc đặt phòng cho người khác; khi đặt cho người khác, PHẢI thu thập **Thông tin khách lưu trú (Guest Information)**: Họ và tên khách lưu trú (bắt buộc), Quốc tịch khách (tùy chọn) và Thông tin liên hệ khách (tùy chọn).
- **FR-006**: Khi đặt nhiều phòng (`rooms > 1`), hệ thống PHẢI hỗ trợ khai báo thông tin khách lưu trú riêng biệt cho từng phòng (Phòng 1 đến Phòng N): khi người đặt cũng lưu trú, Phòng 1 tự động lấy tên người đặt (cho phép chỉnh sửa) và Phòng 2..N là tùy chọn (nếu để trống tự mặc định theo tên người đặt); khi đặt cho người khác, Phòng 1 bắt buộc nhập họ tên khách lưu trú chính và Phòng 2..N tùy chọn (mặc định theo khách chính nếu để trống).
- **FR-007**: Hệ thống PHẢI hỗ trợ nhập **Yêu cầu đặc biệt (Special Requests)** gồm các tùy chọn phổ biến (giường phụ, phòng không hút thuốc, nhận phòng sớm), thời gian dự kiến đến khách sạn và ghi chú khác, kèm thông báo hiển thị rõ rằng các yêu cầu đặc biệt không mặc nhiên được đảm bảo và cần khách sạn xác nhận.

#### Kiểm Tra Thông Tin Đặt Phòng (Bước 6)
- **FR-008**: Hệ thống PHẢI có bước Kiểm tra thông tin đặt phòng (Booking Review) hiển thị toàn bộ thông tin người đặt, khách lưu trú từng phòng, yêu cầu đặc biệt, tóm tắt khách sạn & phòng, quyền lợi gói giá, chi tiết giá từng đêm, thuế/phí, tổng tiền thanh toán, chính sách hủy và chính sách thanh toán trước khi tạo đơn.
- **FR-009**: Hệ thống PHẢI cho phép khách quay lại từ bước Kiểm tra thông tin về bước Thông tin đặt phòng để chỉnh sửa mà không làm mất dữ liệu đã nhập.
- **FR-010**: Hệ thống PHẢI yêu cầu khách chủ động tick đồng ý điều khoản đặt phòng và xác nhận chính sách hủy & thanh toán trước khi cho phép nhấn xác nhận tạo đơn.

#### Tạo Đơn Đặt Phòng & Chống Đặt Trùng (Bước 7)
- **FR-011**: Khi khách nhấn xác nhận đặt phòng, hệ thống PHẢI thực hiện lần lượt 6 bước xác thực tại máy chủ: (1) kiểm tra lại phòng trống thực tế, (2) kiểm tra lại gói giá, điều kiện CTA/CTD và tính lại giá chuẩn xác, (3) kiểm tra hợp lệ thông tin người đặt & khách lưu trú, (4) tạo đơn đặt phòng, (5) ghi nhận thông tin & trạng thái thanh toán, và (6) cập nhật trạng thái đơn phù hợp.
- **FR-012**: Hệ thống PHẢI bỏ qua mọi tổng tiền hay đơn giá gửi từ trình duyệt; mọi con số tài chính lưu trên đơn PHẢI do hệ thống tự tính lại từ bảng giá hiện hành của khách sạn.
- **FR-013**: Hệ thống PHẢI ngăn chặn overbooking khi nhiều khách cùng đặt phòng trống cuối cùng trong các khoảng thời gian giao nhau.
- **FR-014 (Chống tạo đơn trùng & Phát hiện đổi giá bắt buộc)**: Yêu cầu tạo đơn đặt phòng PHẢI bắt buộc cung cấp đầy đủ hai trường **`IdempotencyKey`** (khóa định danh duy nhất cho mỗi lượt xác nhận nhằm chống tạo trùng đơn khi khách nhấn đúp hoặc gửi lại yêu cầu) và **`ExpectedTotalAmount`** (tổng tiền hiển thị ở bước Booking Review để máy chủ đối chiếu và từ chối nếu bảng giá vừa thay đổi trước lúc xác nhận). Máy chủ PHẢI từ chối yêu cầu nếu thiếu hoặc không hợp lệ bất kỳ trường nào trong hai trường này.

#### Xử Lý Chính Sách Thanh Toán (Bước 7)
- **FR-015**: Hệ thống PHẢI hỗ trợ đầy đủ 2 chính sách thanh toán hiện hành gắn với gói giá (`RatePlan`):
  - **Pay at Hotel (Thanh toán tại khách sạn)**: áp dụng cho các gói giá linh hoạt (`IsRefundable = true`); hoàn tất đặt phòng không cần thanh toán trực tuyến tại thời điểm đặt, đồng thời ghi nhận rõ Trạng thái thanh toán là **Chưa thanh toán (Unpaid)**.
  - **Pay Online (Thanh toán trực tuyến toàn bộ)**: áp dụng cho các gói giá không hoàn hủy (`IsRefundable = false`); tạo đơn ở trạng thái **Chờ thanh toán (Pending Payment)**, Trạng thái thanh toán **Chưa thanh toán (Unpaid)**, ghi nhận toàn bộ số tiền cần thanh toán trước (`ExpectedPaymentAmount = TotalAmount`) và hiển thị hướng dẫn thanh toán trực tuyến. *(Chính sách đặt cọc một phần theo tỷ lệ riêng của từng gói giá nằm ngoài phạm vi hiện tại và sẽ mở rộng khi `RatePlan` bổ sung cấu hình tỷ lệ cọc.)*
- **FR-016**: Hệ thống PHẢI gán trạng thái ban đầu của đơn một cách nhất quán theo chính sách thanh toán: **Chờ xác nhận (Pending Confirmation)** cho đơn `Pay at Hotel` (giữ chỗ phòng ngay và xuất hiện ở hàng đợi chờ xác nhận của Lễ tân; Lễ tân có SLA xác nhận trước `StandardCheckInTime` của ngày nhận phòng — nếu quá ngày nhận phòng mà chưa xác nhận sẽ bị cảnh báo/xử lý hủy để tránh giữ tồn kho vô thời hạn), và **Chờ thanh toán (Pending Payment)** cho đơn thanh toán trước `Pay Online` với **thời hạn giữ phòng mặc định 15 phút** (`VnPay:PendingPaymentExpirationMinutes`, đồng bộ với `016 FR-014`); nếu hết thời hạn mà chưa có giao dịch thanh toán thành công, tiến trình nền `PendingPaymentExpirationWorker` tự động hủy đơn để giải phóng tồn kho phòng.

#### Xác Nhận Đặt Phòng, Email & My Bookings (Bước 8 & Chuyển Tiếp Bước 9)
- **FR-017**: Ngay sau khi tạo đơn thành công, hệ thống PHẢI hiển thị màn hình Xác nhận đặt phòng gồm đầy đủ: Mã đặt phòng duy nhất (`Booking Code`), Tên khách sạn, Thông tin phòng & Gói giá, Ngày Check-in / Check-out, Thông tin người đặt (và khách từng phòng), Yêu cầu đặc biệt, Tổng tiền, Trạng thái thanh toán, Trạng thái đặt phòng và Chính sách nhận phòng / trả phòng.
- **FR-018**: Hệ thống PHẢI gửi email xác nhận đặt phòng tới email người đặt sau khi tạo đơn mà không làm hỏng giao dịch đặt phòng nếu máy chủ email gặp lỗi tạm thời.
- **FR-019**: Hệ thống PHẢI gắn đơn đặt phòng với tài khoản khách hàng đang đăng nhập để hiển thị ngay trong **My Bookings** (có lọc theo trạng thái) và cung cấp màn hình xem chi tiết đơn đầy đủ thông tin.
- **FR-019a (Khách tự hủy đơn & Hạn hoàn tiền — B3)**: Trên **My Bookings**, khách hàng ĐƯỢC PHÉP tự hủy đơn do chính mình sở hữu khi đơn đang ở trạng thái `PendingPayment`, `PendingConfirmation` hoặc `Confirmed` và chưa qua ngày nhận phòng (`CanCustomerCancel`):
  - **Chính sách hoàn tiền theo Snapshot (`PricingSnapshotJson`)**:
    - Nếu gói giá `IsRefundable == true` và thời điểm hủy (theo `Hotel.TimeZoneId`) **trước mốc `CheckInDate + StandardCheckInTime − CancellationCutoffHours`**: miễn phí hủy, hoàn **100%** số tiền đã thanh toán (`TotalPaidAmount`).
    - Nếu hủy **sau mốc cắt (`CancellationCutoffHours`)** hoặc gói giá `IsRefundable == false` (Không hoàn hủy): không hoàn tiền (`RefundDueAmount = 0`).
  - Nếu `RefundDueAmount > 0`, đơn chuyển `BookingStatus = Cancelled` kèm `CancellationRefundStatus = PendingRefund` để Lễ tân/Quản lý xác nhận hoàn tiền và ghi giao dịch `PaymentTransaction(Refunded)` (`020 FR-005`).
  - Giải phóng ngay toàn bộ phân phòng (`RoomAssignment.IsActive = false`) & tồn kho, gửi thông báo In-App (`RM-022`) + Email (`RM-023`). Chặn tuyệt đối IDOR (khách không xem/hủy được đơn của người khác).
- **FR-020**: Đơn đặt phòng mới tạo PHẢI lập tức hiển thị trong phân hệ vận hành của đúng khách sạn (Lễ tân & Quản lý khách sạn) theo đúng phạm vi Tenant và cơ sở.

#### Đa Ngôn Ngữ, Thương Hiệu & Quy Chuẩn Giao Diện
- **FR-021**: Toàn bộ nhãn, placeholder, lưu ý, thông báo lỗi, huy hiệu trạng thái, nội dung email và nút bấm PHẢI được bản địa hóa đầy đủ cả Tiếng Việt và Tiếng Anh, tuyệt đối không dùng chuỗi văn bản cứng (fixed text).
- **FR-022**: Tất cả các trang đặt phòng phía khách hàng PHẢI tuân thủ Concept màu Khách hàng (Đỏ sẫm `#990000` & Đen `#000000`), viết tên thương hiệu cách rời là **Booking Hotel**, và đánh dấu mọi nhãn trường bắt buộc bằng dấu sao màu đỏ (`*`) không in đậm.

### Các Thực Thể Chính (Key Entities)

- **Booking (Đơn đặt phòng)**: Đại diện cho một đơn đặt phòng chính thức gắn với một khách sạn và một Tenant. Thuộc tính chính: Mã đặt phòng duy nhất (`BookingCode`), Khách sạn, Hạng phòng, Gói giá, Ngày nhận–trả phòng, Số phòng, Số khách, Thông tin người đặt (họ tên, email, SĐT, quốc gia/quốc tịch), Yêu cầu đặc biệt (các tùy chọn + giờ đến dự kiến + ghi chú), Tổng tiền chuẩn xác, Chính sách thanh toán, Trạng thái thanh toán (`Unpaid`, `PartiallyPaid`, `Paid`, `Refunded`), Trạng thái đơn (`PendingPayment`, `PendingConfirmation`, `Confirmed`, ...), và tài khoản Khách hàng sở hữu đơn.
- **Booking Room Guest (Khách lưu trú theo từng phòng)**: Đại diện cho khách lưu trú tại từng phòng cụ thể (`RoomIndex`: 1..N) trong đơn nhiều phòng hoặc đặt hộ. Thuộc tính chính: Số thứ tự phòng, Họ tên khách lưu trú, Quốc tịch khách (tùy chọn), Thông tin liên hệ khách (tùy chọn), cờ xác định có trùng với người đặt hay không.
- **Booking Payment Record (Thông tin thanh toán đơn)**: Theo dõi chính sách thanh toán (`PayAtHotel`, `PayOnline`), số tiền cần thanh toán, số tiền đã thanh toán và trạng thái thanh toán gắn với đơn đặt phòng.
- **Stay Selection Quote (Bản ghi giá & chính sách lưu trú)**: Ảnh chụp bất biến về phòng trống, đơn giá theo từng đêm, tổng tiền, thuế/phí, quyền lợi bữa sáng, thời hạn hủy miễn phí và chính sách thanh toán được xác thực trước và tại thời điểm tạo đơn.

---

## Tiêu Chí Thành Công *(bắt buộc)*

### Kết Quả Đo Lường Được (Measurable Outcomes)

- **SC-001**: Khách hàng có thể hoàn tất quy trình từ Tóm tắt lựa chọn lưu trú qua Thông tin đặt phòng và Kiểm tra thông tin đến Xác nhận đặt phòng trong dưới 3 phút cho một đơn 1–2 phòng tiêu chuẩn.
- **SC-002**: 100% đơn đặt phòng được tạo đều đã qua kiểm tra phòng trống và tính lại giá từ quy tắc hiện hành của khách sạn; 0 đơn bị lưu với tổng tiền cũ hoặc bị chỉnh sửa từ trình duyệt.
- **SC-003**: Khi có các yêu cầu xác nhận đồng thời cho phòng trống cuối cùng trong khoảng ngày trùng nhau, xảy ra 0 trường hợp overbooking — đúng 1 khách nhận được Mã đặt phòng và các yêu cầu còn lại nhận thông báo hết phòng rõ ràng.
- **SC-004**: 100% đơn `Pay at Hotel` được tạo mà không yêu cầu thanh toán trực tuyến nhưng vẫn ghi nhận chính xác Trạng thái thanh toán là **Chưa thanh toán (Unpaid)** và hiển thị đủ 9 hạng mục thông tin trên trang Xác nhận đặt phòng.
- **SC-005**: 100% đơn đặt phòng của khách hàng xuất hiện tức thì trong **My Bookings** và trong danh sách đặt phòng của Lễ tân đúng cơ sở với đầy đủ thông tin người đặt, khách từng phòng và yêu cầu đặc biệt.
- **SC-006**: 100% giao diện, thông báo validation và email xác nhận hiển thị chính xác ở cả Tiếng Việt và Tiếng Anh, không có key chưa dịch hoặc chữ cứng.

---

## Giả Định & Phạm Vi (Assumptions)

- **Đăng nhập & My Bookings**: Khách hàng bắt buộc đăng nhập trước khi vào trang Thông tin đặt phòng hoặc tạo đơn. Lựa chọn lưu trú (khách sạn, hạng phòng, gói giá, ngày, số khách, số phòng) được bảo toàn xuyên suốt quá trình đăng nhập, và mọi đơn đặt phòng đều gắn trực tiếp vào tài khoản khách để theo dõi trong **My Bookings**.
- **Phạm vi chính sách thanh toán**: Hệ thống vận hành 2 chính sách thanh toán gắn trực tiếp với gói giá: `PayAtHotel` (gói linh hoạt — tạo đơn `PendingConfirmation` và thanh toán tại khách sạn) và `PayOnline` (gói không hoàn hủy — tạo đơn `PendingPayment` và thanh toán toàn bộ trực tuyến qua cổng thanh toán RM-016). Chính sách đặt cọc theo tỷ lệ sẽ chỉ mở rộng khi `RatePlan` bổ sung cấu hình tỷ lệ cọc.
- **Một hạng phòng cho mỗi đơn đặt**: Thống nhất với RM-013, mỗi luồng đặt phòng áp dụng cho 1 Hạng phòng + 1 Gói giá với số lượng `rooms >= 1` phòng; phần khai báo khách theo từng phòng bao phủ từ Phòng 1 đến Phòng N trong đơn đó.
- **Phạm vi My Bookings**: Trong RM-015, **My Bookings** bao gồm danh sách đơn đặt phòng của khách (có lọc theo trạng thái), xem chi tiết đơn và tự hủy đơn theo chính sách snapshot (`FR-019a`). Luồng thanh toán trực tuyến được kết nối liền mạch tại `RM-016`.
- **Tái sử dụng hạ tầng sẵn có**: Kế thừa toàn bộ thực thể `Hotel`, `RoomType`, `Room`, `RatePlan`, `HotelRatePlan`, `RoomPriceOverride`, `RoomClosure`, `Booking`, cấu hình SMTP và `CustomerLayoutComponent` đã xây dựng từ RM-001 đến RM-014.

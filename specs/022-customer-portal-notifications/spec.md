# ĐẶC TẢ TÍNH NĂNG: HỆ THỐNG THÔNG BÁO CHO TRANG KHÁCH HÀNG (RM-022)

**Feature Branch:** `022-customer-portal-notifications`  
**Ngày tạo:** 2026-12-08  
**Trạng thái:** Clarified — Ready for Planning  
**Mã Roadmap:** `RM-022`  
**Wave:** Wave 1 — Vận hành nâng cao (All-in-One OTA + Integrated PMS)  
**Module:** Customer Portal / Customer Notifications  
**Priority:** P1  
**Input:** `/speckit.specify RM-022` (dựa trên `docs/roadmap.md#RM-022`, kế thừa Giao diện Khách hàng `RM-004` & `RM-013`, Đặt phòng `RM-015`, Thanh toán trực tuyến `RM-016`, Gia hạn lưu trú `RM-017`, Nhận phòng sớm `RM-019`, Trả phòng sớm/muộn & Cảnh báo lưu trú `RM-020`, Đặt thêm phòng trong kỳ lưu trú `RM-021`)

---

## 1. Tổng quan (Overview)

### 1.1. Mục tiêu

Xây dựng **Hệ thống Thông báo chủ động ngay trong ứng dụng (In-App Notifications)** dành riêng cho khách hàng trên **Trang Khách hàng (Customer Portal)**, giúp khách hàng nắm bắt kịp thời, minh bạch mọi diễn biến quan trọng trong suốt vòng đời đặt phòng, thanh toán và lưu trú mà không cần liên hệ quầy Lễ tân hoặc tự kiểm tra lặp đi lặp lại trang lịch sử đơn:

- **Truy cập nhanh ngay trên thanh điều hướng khách hàng:** Bổ sung biểu tượng chuông thông báo kèm bộ đếm số lượng chưa đọc nổi bật theo phong cách nhận diện Khách hàng (Đỏ sẫm `#990000` & Đen `#000000`), cho phép mở hộp xem nhanh các thông báo mới nhất ở mọi trang công khai/khách hàng khi đã đăng nhập.
- **Trung tâm Thông báo đầy đủ:** Cung cấp trang quản lý toàn bộ lịch sử thông báo của khách hàng với bộ lọc theo trạng thái (Tất cả / Chưa đọc) và theo nhóm sự kiện (Đặt phòng, Thanh toán, Lưu trú & Nhắc lịch), hỗ trợ phân trang và thao tác đánh dấu đã đọc linh hoạt.
- **Phủ trọn vòng đời Đặt phòng – Thanh toán – Lưu trú:** Tự động thông báo khi có thay đổi trạng thái đơn đặt phòng, kết quả thanh toán/công nợ/hoàn tiền, biến động lưu trú do Lễ tân thực hiện (nhận phòng, nhận phòng sớm, gia hạn lưu trú, đặt thêm phòng, trả phòng sớm/muộn, hoàn tất trả phòng), đồng thời chủ động nhắc lịch các mốc sắp tới (đơn chờ thanh toán sắp hết hạn giữ chỗ, sắp đến giờ nhận phòng, sắp đến giờ trả phòng).
- **Điều hướng sâu & Minh bạch, Bảo mật tuyệt đối:** Bấm vào từng thông báo tự động đánh dấu đã đọc và đưa khách hàng tới đúng đơn đặt phòng tương ứng. Mọi thông báo được cô lập tuyệt đối theo tài khoản chủ đơn và ẩn hoàn toàn thông tin nội bộ khách sạn.

### 1.2. Phạm vi rõ ràng (Scope Boundaries)

- **Trong phạm vi (In-Scope):**
  - Biểu tượng chuông thông báo kèm bộ đếm chưa đọc và hộp thả xuống xem nhanh trên thanh điều hướng của Trang Khách hàng (chỉ hiển thị với khách hàng đã đăng nhập).
  - Trang Trung tâm Thông báo dành riêng cho khách hàng có phân trang, lọc theo trạng thái đọc và nhóm sự kiện.
  - Ghi nhận và hiển thị thông báo tự động phát sinh từ các sự kiện nghiệp vụ cốt lõi: Đặt phòng & Xác nhận/Hủy đơn, Thanh toán trực tuyến & Thu tiền quầy / Phát sinh công nợ / Hoàn tiền, và Biến động lưu trú (Nhận phòng / Nhận phòng sớm, Gia hạn lưu trú, Đặt thêm phòng, Phê duyệt/Hủy trả phòng muộn, Trả phòng sớm & Hoàn tất trả phòng).
  - Nhắc lịch chủ động theo thời gian thực của từng cơ sở khách sạn: đơn chờ thanh toán sắp hết hạn giữ chỗ, sắp đến ngày/giờ nhận phòng, và sắp đến giờ trả phòng (tiêu chuẩn hoặc giờ trả phòng muộn đã duyệt).
  - Quản lý trạng thái đã đọc (đánh dấu đã đọc từng thông báo, tự động đánh dấu đã đọc khi bấm xem chi tiết, đánh dấu tất cả đã đọc) và cập nhật tự động định kỳ.
  - Hỗ trợ song ngữ Việt – Anh linh hoạt theo ngôn ngữ hiện tại của khách hàng và hiển thị trạng thái rỗng chuẩn mực khi chưa có thông báo.
- **Ngoài phạm vi (Out-of-Scope):**
  - Kênh thông báo ngoài ứng dụng như tin nhắn SMS, Zalo OA, hoặc Web/Mobile Push Notification ở cấp hệ điều hành (email xác nhận sẵn có giữ nguyên độc lập).
  - Gửi thông báo quảng cáo, khuyến mãi đại trà hoặc chiến dịch marketing do Quản trị viên soạn thủ công.
  - Tùy chỉnh chi tiết bật/tắt từng loại thông báo riêng lẻ theo sở thích cá nhân (toàn bộ thông báo giao dịch/lưu trú thiết yếu đều được bật mặc định trong phiên bản này).
  - Chuông thông báo nội bộ cho Lễ tân hoặc Quản lý khách sạn (đã thuộc phạm vi `RM-020` và các phân hệ quản trị).

### 1.3. Đối tượng sử dụng

- **Khách hàng đã đăng nhập (Authenticated Customer — vai trò `Customer`):**
  - Theo dõi số lượng thông báo chưa đọc ngay trên thanh điều hướng ở bất kỳ trang nào thuộc Trang Khách hàng thông qua **Chuông Thông báo Khách hàng**.
  - Xem nhanh thông báo mới nhất trong hộp thả xuống, đánh dấu đã đọc hoặc bấm mở thẳng chi tiết đơn đặt phòng liên quan.
  - Tra cứu toàn bộ lịch sử thông báo, lọc theo loại sự kiện hoặc trạng thái chưa đọc tại trang Trung tâm Thông báo.
- **Nhân viên đã đăng nhập khi truy cập Trang Khách hàng (Lễ tân / Quản lý khách sạn / Quản trị chuỗi / Quản trị hệ thống):**
  - **Ẩn** Chuông Thông báo Khách hàng; thay vào đó thanh điều hướng hiển thị chuông thông báo tương ứng theo vai trò nhân viên hiện có (ví dụ: Lễ tân hiển thị Chuông Cảnh báo Lưu trú Quầy Lễ tân sẵn có từ `RM-020`; các vai trò chưa có chuông thông báo riêng sẽ không hiển thị chuông).
- **Khách vãng lai chưa đăng nhập (Unauthenticated Guest):**
  - Không hiển thị chuông thông báo trên thanh điều hướng; nếu truy cập trực tiếp đường dẫn Trung tâm Thông báo sẽ được chuyển hướng sang trang Đăng nhập và quay lại sau khi xác thực thành công.

### 1.4. Nguyên tắc nghiệp vụ cốt lõi (Business Rules)

- **BR-001 (Cách ly chủ sở hữu, Phạm vi liên chuỗi & Bảo mật quyền riêng tư tuyệt đối):** Mỗi thông báo gắn với duy nhất một tài khoản khách hàng sở hữu đơn đặt phòng tương ứng và được tổng hợp tập trung xuyên suốt mọi chuỗi/cơ sở khách sạn mà khách hàng đó đã đặt trên nền tảng (đồng nhất với trang Đơn đặt phòng của tôi). Khách hàng CHỈ được phép xem, đếm và đánh dấu đã đọc các thông báo thuộc chính tài khoản đang đăng nhập; mọi yêu cầu truy cập hoặc cập nhật thông báo của người khác đều bị từ chối.
- **BR-002 (Ẩn tuyệt đối dữ liệu nội bộ khách sạn):** Nội dung thông báo gửi tới khách hàng CHỈ chứa các thông tin công khai dành cho khách (mã đặt phòng, tên khách sạn, số phòng/hạng phòng, ngày giờ lưu trú, số tiền/công nợ/hoàn tiền, lý do hủy công khai). Tuyệt đối KHÔNG hiển thị ghi chú nội bộ của nhân viên, tên nhân viên thao tác, thông tin phiếu duyệt ngoại lệ hay thông tin của khách hàng khác.
- **BR-003 (Chống tạo trùng lặp thông báo — Deduplication):**
  - Mỗi sự kiện nghiệp vụ duy nhất (ví dụ một lần xác nhận thanh toán, một lần gia hạn hoặc một mốc nhắc lịch cho cùng một đơn đặt phòng) chỉ tạo tối đa **01** thông báo tương ứng nhờ khóa chống trùng lặp theo ngữ cảnh.
  - Các lời nhắc lịch theo thời gian (sắp hết hạn thanh toán, sắp nhận phòng, sắp trả phòng) chỉ phát sinh một lần duy nhất cho mỗi mốc của đơn đặt phòng và tự động không phát sinh nếu đơn đã chuyển sang trạng thái kết thúc hoặc đã bị hủy.
- **BR-004 (Đa ngôn ngữ động theo người xem — Dynamic Localization):** Thông báo không lưu cứng nội dung theo một ngôn ngữ cố định duy nhất mà lưu cấu trúc loại sự kiện kèm dữ liệu tham số (mã đơn, tên khách sạn, ngày/giờ, số tiền...) để khi khách hàng chuyển đổi ngôn ngữ giao diện giữa Tiếng Việt và Tiếng Anh, toàn bộ tiêu đề và nội dung thông báo (cả thông báo cũ lẫn mới) đều hiển thị chuẩn xác theo ngôn ngữ đang chọn.
- **BR-005 (Múi giờ chính xác theo cơ sở khách sạn):** Toàn bộ các mốc nhắc lịch liên quan đến giờ nhận phòng và giờ trả phòng được tính theo múi giờ địa phương của cơ sở khách sạn lưu trú (không phụ thuộc múi giờ trình duyệt của khách hàng).
- **BR-006 (Không chặn luồng nghiệp vụ chính — Non-Blocking Resilience):** Việc phát sinh thông báo sự kiện là tác vụ hỗ trợ trải nghiệm khách hàng; nếu có sự cố ngoài ý muốn khi tạo thông báo thì tuyệt đối KHÔNG làm thất bại hoặc hoàn tác giao dịch đặt phòng, thanh toán hay thao tác tác nghiệp tại quầy Lễ tân.
- **BR-007 (Bỏ qua đơn không gắn tài khoản khách hàng):** Đối với các đơn đặt phòng tạo trực tiếp cho khách vãng lai không có tài khoản người dùng trên hệ thống, hệ thống không phát sinh thông báo trong ứng dụng.

---

## Clarifications

### Session 2026-12-08

- Q: Khi khách hàng bấm vào một thông báo gắn với đơn đặt phòng (kể cả thông báo chờ thanh toán hay biến động lưu trú), hệ thống nên điều hướng tới màn hình nào? → A: **Option A** — Luôn điều hướng tới trang **Đơn đặt phòng của tôi (`/my-bookings`)** và tự động mở hộp thoại chi tiết của đúng đơn đặt phòng liên quan.
- Q: Khi một khách hàng đặt phòng ở nhiều chuỗi khách sạn khác nhau trên cùng nền tảng `Booking Hotel`, chuông thông báo và Trung tâm Thông báo nên hiển thị thông báo theo phạm vi nào? → A: **Option A** — Hiển thị tập trung toàn bộ thông báo từ mọi chuỗi/cơ sở khách sạn thuộc tài khoản khách hàng trong cùng một danh sách duy nhất (đồng nhất với `/my-bookings`).
- Q: Khi một tài khoản nhân viên (Quản trị viên, Quản lý khách sạn hoặc Lễ tân) đã đăng nhập và truy cập vào các trang công khai của Trang Khách hàng, chuông thông báo khách hàng có nên hiển thị cho họ không? → A: **Ẩn chuông thông báo của khách hàng, thay vào đó hiển thị chuông dựa vào vai trò (role) của nhân viên** (tài khoản `Customer` hiển thị Chuông Thông báo Khách hàng; tài khoản `Receptionist` hiển thị Chuông Cảnh báo Lưu trú Quầy Lễ tân sẵn có từ `RM-020`; các vai trò quản trị khác hiển thị chuông tương ứng khi đã có chuông riêng, hiện tại ẩn nếu chưa có).
- Q: Khách hàng có được phép xóa thông báo khỏi lịch sử trong Trung tâm Thông báo hay chỉ hỗ trợ đánh dấu đã đọc? → A: **Option A** — Chỉ cho phép đánh dấu đã đọc (từng mục / tất cả), không cho phép xóa thông báo để bảo toàn lịch sử đối soát giao dịch và lưu trú.

---

## 2. Kịch bản người dùng & Kiểm thử (User Scenarios & Testing)

### User Story 1 — Xem nhanh Thông báo qua Chuông trên Thanh Điều hướng Khách hàng (Priority: P1)

Khi khách hàng đã đăng nhập và đang duyệt bất kỳ trang nào trên Trang Khách hàng (Trang chủ, Danh sách khách sạn, Chi tiết khách sạn, Thanh toán, Đơn đặt phòng của tôi), họ nhìn thấy biểu tượng chuông thông báo kèm số lượng thông báo chưa đọc ngay trên thanh điều hướng; bấm vào chuông sẽ mở hộp danh sách xem nhanh các thông báo mới nhất để nắm tình hình tức thì.

**Why this priority:** Chuông thông báo trên thanh điều hướng là điểm chạm trực quan và phổ biến nhất, tạo giá trị ngay lập tức cho khách hàng ở mọi màn hình mà không làm gián đoạn hành trình duyệt web.

**Independent Test:** Đăng nhập bằng tài khoản khách hàng đang có 3 thông báo chưa đọc và 2 thông báo đã đọc → kiểm tra biểu tượng chuông trên thanh điều hướng hiển thị huy hiệu số `3` → bấm mở hộp xem nhanh → xác nhận hiển thị đúng 5 thông báo sắp xếp mới nhất trước, phân biệt rõ trực quan giữa mục chưa đọc và đã đọc, hiển thị thời gian tương đối và không chứa bất kỳ văn bản cứng nào.

**Acceptance Scenarios:**

1. **Given** khách hàng đã đăng nhập và có `3` thông báo chưa đọc, **When** truy cập Trang chủ hoặc trang Danh sách khách sạn, **Then** biểu tượng chuông thông báo hiển thị trên thanh điều hướng kèm huy hiệu số `3` nổi bật theo hệ màu thương hiệu Khách hàng (`#990000`).
2. **Given** khách hàng bấm vào biểu tượng chuông thông báo, **When** hộp xem nhanh mở ra, **Then** hệ thống tải từ máy chủ và hiển thị danh sách thông báo gần nhất (tối đa `10` mục), phân biệt rõ mục chưa đọc (nền nhấn nhẹ + chấm đánh dấu) và mục đã đọc, kèm biểu tượng phân loại, tiêu đề, nội dung tóm tắt và thời gian tương đối.
3. **Given** khách hàng chưa đăng nhập (khách vãng lai), **When** truy cập bất kỳ trang công khai nào, **Then** biểu tượng chuông thông báo hoàn toàn không hiển thị.
4. **Given** khách hàng đã đăng nhập nhưng chưa có thông báo nào, **When** bấm vào biểu tượng chuông, **Then** huy hiệu số đếm bị ẩn và hộp xem nhanh hiển thị trạng thái rỗng chuẩn mực (không dựng thông báo mẫu giả lập).

---

### User Story 2 — Nhận Thông báo Tự động theo Vòng đời Đặt phòng, Thanh toán & Lưu trú và Điều hướng sâu (Priority: P1)

Mỗi khi có sự kiện quan trọng xảy ra trên đơn đặt phòng của khách hàng (tạo đơn thành công, thanh toán trực tuyến thành công/thất bại, Lễ tân xác nhận đã thu tiền hoặc hủy đơn, nhận phòng / nhận phòng sớm, gia hạn lưu trú, đặt thêm phòng trong kỳ lưu trú, phê duyệt/hủy trả phòng muộn, trả phòng sớm hoặc hoàn tất trả phòng, cập nhật hoàn tiền), hệ thống tự động tạo thông báo tương ứng và cho phép khách bấm vào thông báo để đi thẳng tới đúng chi tiết đơn đặt phòng đó.

**Why this priority:** Đây là giá trị cốt lõi của tính năng: giúp khách hàng được cập nhật tức thời mọi biến động tài chính và lưu trú liên quan trực tiếp đến đơn của mình, giảm thiểu hiểu nhầm và thắc mắc tại quầy.

**Independent Test:** Thực hiện lần lượt: (a) khách tạo đơn mới (`PendingPayment`), (b) hoàn tất thanh toán trực tuyến thành công, và (c) Lễ tân thực hiện gia hạn lưu trú thêm 1 đêm trên đơn đó → kiểm tra tài khoản khách hàng nhận đủ 3 thông báo tương ứng theo thứ tự thời gian, chứa đúng mã đặt phòng, tên khách sạn và số tiền/ngày mới, không lộ ghi chú nội bộ nhân viên → bấm vào thông báo gia hạn → xác nhận thông báo tự chuyển sang `Đã đọc`, số đếm giảm đi 1 và trình duyệt điều hướng đúng tới chi tiết đơn đặt phòng đó trên trang Đơn đặt phòng của tôi.

**Acceptance Scenarios:**

1. **Given** khách hàng vừa hoàn tất đặt phòng mới (thanh toán tại khách sạn hoặc chờ thanh toán trực tuyến), **When** đơn được tạo thành công, **Then** hệ thống phát sinh 1 thông báo thuộc nhóm **Đặt phòng** với mã đặt phòng, tên khách sạn, ngày nhận–trả phòng và trạng thái tương ứng.
2. **Given** khách hàng thanh toán trực tuyến thành công (hoặc Lễ tân xác nhận đã thu tiền tại quầy), **When** giao dịch thanh toán được ghi nhận, **Then** hệ thống phát sinh thông báo thuộc nhóm **Thanh toán** nêu rõ số tiền đã thanh toán và trạng thái đơn/công nợ cập nhật.
3. **Given** Lễ tân thực hiện một thao tác làm thay đổi kỳ lưu trú của đơn có tài khoản khách hàng (Check-in / Early Check-in, Gia hạn lưu trú, Đặt thêm phòng trong thời gian ở, Phê duyệt/Hủy Late Check-out, Early Check-out hoặc Hoàn tất Check-out, Cập nhật hoàn tiền, Hủy đơn), **When** thao tác hoàn tất tại máy chủ, **Then** hệ thống tự động phát sinh thông báo tương ứng tới đúng chủ đơn với số liệu đã cập nhật (ngày trả mới, chi phí/công nợ phát sinh, số tiền hoàn) và ẩn tuyệt đối ghi chú nội bộ hay tên nhân viên.
4. **Given** khách hàng bấm vào một thông báo chưa đọc trong hộp xem nhanh hoặc trang Trung tâm Thông báo, **When** thao tác chọn hoàn tất, **Then** hệ thống đánh dấu thông báo đó là `Đã đọc`, giảm bộ đếm chưa đọc đi 1 và điều hướng trực tiếp tới trang chi tiết đơn đặt phòng liên quan.

---

### User Story 3 — Nhắc lịch Chủ động theo Thời gian thực của Cơ sở Khách sạn (Priority: P2)

Hệ thống chủ động phát sinh các thông báo nhắc lịch đúng thời điểm cho các mốc quan trọng sắp diễn ra trên đơn đặt phòng đang hoạt động của khách hàng (đơn chờ thanh toán sắp hết hạn giữ chỗ, sắp đến ngày/giờ nhận phòng, sắp đến giờ trả phòng tiêu chuẩn hoặc giờ trả phòng muộn đã duyệt), giúp khách chủ động sắp xếp lịch trình và tránh bị hủy đơn hoặc phát sinh phụ thu ngoài ý muốn.

**Why this priority:** Nhắc lịch chủ động giảm tỷ lệ khách quên thanh toán giữ chỗ, quên giờ nhận phòng (No-Show) hoặc quá giờ trả phòng, đồng thời nâng cao trải nghiệm chăm sóc khách hàng chuyên nghiệp.

**Independent Test:** Chuẩn bị 3 đơn đặt phòng của cùng 1 khách hàng: (a) đơn `PendingPayment` còn dưới 30 phút trước thời hạn thanh toán, (b) đơn `Confirmed` sắp đến giờ nhận phòng trong vòng 24 giờ theo múi giờ khách sạn, (c) đơn `CheckedIn` còn dưới 2 giờ trước giờ trả phòng tiêu chuẩn (hoặc giờ trả phòng muộn đã duyệt) → tải thông báo của khách → xác nhận hệ thống sinh đúng 3 thông báo nhắc lịch tương ứng; tải lại nhiều lần không tạo thêm bản sao trùng lặp.

**Acceptance Scenarios:**

1. **Given** khách hàng có đơn ở trạng thái `Chờ thanh toán` và thời gian giữ chỗ còn lại nhỏ hơn hoặc bằng ngưỡng cảnh báo (mặc định `30 phút`), **When** hệ thống đồng bộ thông báo cho khách, **Then** phát sinh đúng 1 thông báo nhắc nhở ưu tiên cao kèm mã đơn và lời kêu gọi hoàn tất thanh toán để tránh đơn bị hủy.
2. **Given** khách hàng có đơn ở trạng thái `Đã xác nhận` sắp đến mốc giờ nhận phòng tiêu chuẩn trong vòng `24 giờ` tới (tính theo múi giờ khách sạn), **When** hệ thống đồng bộ thông báo cho khách, **Then** phát sinh đúng 1 thông báo nhắc lịch nhận phòng kèm tên khách sạn, ngày và giờ nhận phòng tiêu chuẩn.
3. **Given** khách hàng có đơn đang ở trạng thái `Đang lưu trú` và thời gian còn lại tới giờ trả phòng dự kiến (giờ trả phòng tiêu chuẩn hoặc giờ trả phòng muộn đã duyệt) nhỏ hơn hoặc bằng `2 giờ` (tính theo múi giờ khách sạn), **When** hệ thống đồng bộ thông báo cho khách, **Then** phát sinh đúng 1 thông báo nhắc lịch chuẩn bị trả phòng kèm mốc giờ cụ thể.
4. **Given** một đơn đặt phòng đã phát sinh nhắc lịch nhận phòng, sau đó khách tải lại trang nhiều lần hoặc đơn chuyển sang trạng thái `Đã hủy`, **When** hệ thống đồng bộ lại, **Then** không phát sinh thêm bất kỳ thông báo nhắc lịch trùng lặp nào cho cùng mốc sự kiện đó.

---

### User Story 4 — Trang Trung tâm Thông báo với Bộ lọc, Phân trang & Quản lý Trạng thái Đã đọc (Priority: P2)

Khách hàng có thể mở trang **Trung tâm Thông báo** từ nút "Xem tất cả" trong hộp chuông (hoặc từ menu tài khoản khách hàng) để xem toàn bộ lịch sử thông báo, lọc theo trạng thái chưa đọc hoặc theo từng nhóm sự kiện (Đặt phòng, Thanh toán, Lưu trú & Nhắc lịch), đánh dấu đã đọc từng mục hoặc đánh dấu tất cả đã đọc chỉ với một thao tác.

**Why this priority:** Hộp thả xuống trên thanh điều hướng chỉ hiển thị gọn các thông báo mới nhất; trang Trung tâm Thông báo giúp khách hàng thường xuyên đặt phòng dễ dàng tra cứu lại lịch sử và quản lý danh sách thông báo dài một cách khoa học.

**Independent Test:** Truy cập trang Trung tâm Thông báo với tài khoản có 25 thông báo thuộc đủ 3 nhóm (Đặt phòng, Thanh toán, Lưu trú & Nhắc lịch) gồm cả đã đọc và chưa đọc → kiểm tra phân trang hiển thị đúng số lượng mỗi trang → lọc theo "Chưa đọc" và lọc theo nhóm "Thanh toán" → bấm "Đánh dấu tất cả đã đọc" → xác nhận bộ đếm trên thanh điều hướng về `0` và danh sách "Chưa đọc" hiển thị trạng thái rỗng chuẩn mực.

**Acceptance Scenarios:**

1. **Given** khách hàng bấm nút "Xem tất cả thông báo" trong hộp chuông, **When** trang Trung tâm Thông báo tải xong, **Then** hiển thị danh sách thông báo theo thứ tự mới nhất trước kèm thanh phân trang, bộ lọc trạng thái (`Tất cả` / `Chưa đọc`) và bộ lọc nhóm (`Tất cả` / `Đặt phòng` / `Thanh toán` / `Lưu trú & Nhắc lịch`).
2. **Given** khách hàng đang có `8` thông báo chưa đọc trên nhiều trang khác nhau, **When** bấm nút **Đánh dấu tất cả đã đọc**, **Then** toàn bộ `8` thông báo chuyển sang trạng thái `Đã đọc`, số đếm chưa đọc trên thanh điều hướng cập nhật về `0` ngay lập tức và duy trì nhất quán khi tải lại trang.
3. **Given** khách hàng chọn bộ lọc "Chưa đọc" khi không còn thông báo nào chưa đọc, **When** danh sách cập nhật, **Then** hiển thị trạng thái rỗng chuẩn mực với thông điệp rõ ràng theo ngôn ngữ đang chọn.

---

### Edge Cases (Các tình huống biên)

- **EC-01 (Số lượng thông báo chưa đọc vượt quá 99):** Khi khách hàng có từ `100` thông báo chưa đọc trở lên, huy hiệu trên biểu tượng chuông hiển thị gọn là `99+` để không phá vỡ bố cục thanh điều hướng, trong khi trang Trung tâm Thông báo vẫn hiển thị đầy đủ dữ liệu phân trang chính xác.
- **EC-02 (Khách đổi ngôn ngữ sau khi thông báo đã được tạo):** Thông báo tạo lúc khách đang dùng Tiếng Việt; sau đó khách chuyển giao diện sang Tiếng Anh → toàn bộ tiêu đề, nội dung, nhãn nhóm và thời gian tương đối của thông báo đó lập tức hiển thị chuẩn xác bằng Tiếng Anh mà không bị trộn ngôn ngữ.
- **EC-03 (Đơn đặt phòng bị thay đổi trạng thái trước khi khách bấm vào thông báo cũ):** Khách bấm vào thông báo "Nhắc thanh toán đơn #BK001" nhưng đơn đó đã được thanh toán hoặc đã bị hủy từ trước → hệ thống vẫn đánh dấu thông báo là `Đã đọc` và điều hướng tới đúng chi tiết đơn `#BK001` trên trang Đơn đặt phòng của tôi để khách xem trạng thái mới nhất (không báo lỗi trang).
- **EC-04 (Khách mở nhiều tab trình duyệt cùng lúc):** Khách đánh dấu đã đọc ở Tab A; khi Tab B thực hiện đồng bộ định kỳ hoặc người dùng quay lại Tab B mở chuông, trạng thái đã đọc và số đếm chưa đọc được cập nhật đồng bộ từ máy chủ.
- **EC-05 (Sự cố gián đoạn kết nối tạm thời khi đồng bộ định kỳ):** Nếu một lượt kiểm tra thông báo tự động nền gặp lỗi mạng tạm thời, hệ thống xử lý êm ái (không bật thông báo lỗi làm phiền khách hàng đang duyệt tìm khách sạn) và tự thử lại ở chu kỳ tiếp theo.
- **EC-06 (Thao tác đặt phòng cho khách vãng lai không có tài khoản):** Lễ tân tạo đơn trực tiếp hoặc cập nhật lưu trú cho khách vãng lai không gắn tài khoản người dùng → hệ thống bỏ qua bước phát sinh thông báo trong ứng dụng mà không phát sinh lỗi.
- **EC-07 (Lễ tân vừa gia hạn hoặc duyệt trả phòng muộn sau khi đã gửi nhắc trả phòng chuẩn):** Nếu đơn đã được gia hạn ngày trả phòng mới hoặc phê duyệt giờ trả phòng muộn mới, khóa chống trùng lặp gắn theo mốc ngày/giờ trả phòng dự kiến mới cho phép phát sinh nhắc lịch đúng với mốc mới mà không lặp lại mốc cũ.

---

## 3. Yêu cầu chi tiết (Requirements)

### 3.1. Functional Requirements

- **FR-001 (Hiển thị Chuông Thông báo theo Vai trò trên Thanh Điều hướng Khách hàng):** Hệ thống PHẢI điều phối hiển thị chuông thông báo trên thanh điều hướng Trang Khách hàng dựa theo trạng thái đăng nhập và vai trò:
  - **Khách hàng (`Customer`):** Hiển thị **Chuông Thông báo Khách hàng** kèm bộ đếm số lượng chưa đọc (ẩn bộ đếm khi bằng `0`, hiển thị `99+` khi lớn hơn `99`), tuân thủ Concept màu Khách hàng (`#990000` & `#000000`).
  - **Nhân viên (Lễ tân / Quản lý khách sạn / Quản trị chuỗi / Quản trị hệ thống):** Ẩn hoàn toàn Chuông Thông báo Khách hàng; thay vào đó hiển thị chuông thông báo theo vai trò nhân viên hiện có (cụ thể: tài khoản mang vai trò Lễ tân hiển thị **Chuông Cảnh báo Lưu trú Quầy Lễ tân** sẵn có từ `RM-020`; các vai trò chưa có chuông riêng sẽ ẩn chuông).
  - **Khách vãng lai chưa đăng nhập:** Ẩn hoàn toàn chuông thông báo.
- **FR-002 (Hộp Xem nhanh Thông báo):** Khi khách hàng bấm vào biểu tượng chuông, hệ thống PHẢI tải và hiển thị danh sách tối đa `10` thông báo mới nhất của chính tài khoản đó, thể hiện rõ: biểu tượng/nhãn phân loại, mức độ ưu tiên, tiêu đề, nội dung tóm tắt, thời gian tương đối, trạng thái chưa đọc/đã đọc, nút đánh dấu tất cả đã đọc và liên kết mở trang Trung tâm Thông báo.
- **FR-003 (Tự động Phát sinh Thông báo Sự kiện Vòng đời Đặt phòng & Thanh toán):** Hệ thống PHẢI tự động tạo thông báo bền vững cho chủ sở hữu tài khoản khách hàng khi các sự kiện sau hoàn tất thành công tại máy chủ:
  - Tạo đơn đặt phòng mới thành công (`Đã xác nhận` hoặc `Chờ thanh toán`).
  - Khách sạn/Lễ tân xác nhận đơn đặt phòng (`Đã xác nhận`).
  - Đơn đặt phòng bị hủy tự động do quá hạn giữ chỗ thanh toán.
  - Khách hàng tự hủy đơn đặt phòng thành công (kèm thông tin trạng thái hoàn tiền dự kiến nếu có).
  - Khách sạn/Lễ tân hủy đơn hoặc từ chối đơn đặt phòng (bao gồm sự cố đóng phòng khẩn cấp).
  - Đơn đặt phòng bị đánh dấu Không đến nhận phòng (`No-Show`).
  - Thanh toán trực tuyến thành công hoặc thất bại / bị hủy giao dịch.
  - Lễ tân xác nhận đã thu tiền tại quầy (thu đủ hoặc thu bổ sung phần công nợ phát sinh).
  - Ghi nhận khoản chờ hoàn tiền (`Chờ hoàn tiền`) và xác nhận đã hoàn tiền (`Đã hoàn tiền`) đối với cả đơn hủy lẫn đơn trả phòng sớm.
- **FR-004 (Tự động Phát sinh Thông báo Biến động Lưu trú):** Hệ thống PHẢI tự động tạo thông báo bền vững cho chủ sở hữu tài khoản khách hàng khi Lễ tân/Khách sạn hoàn tất các thao tác ảnh hưởng trực tiếp tới kỳ lưu trú:
  - Nhận phòng thành công (tiêu chuẩn hoặc nhận phòng sớm kèm phụ thu nếu có).
  - Đổi phòng vật lý trong thời gian đang lưu trú (hiển thị số phòng cũ → số phòng mới, ẩn lý do nội bộ).
  - Gia hạn lưu trú (kèm ngày trả phòng mới, số đêm gia hạn và chi phí/công nợ phát sinh).
  - Đặt thêm phòng trong thời gian đang lưu trú (phân biệt rõ trường hợp gộp vào đơn hiện tại và trường hợp tạo đơn liên kết mới cùng nhóm lưu trú).
  - Phê duyệt hoặc hủy đăng ký trả phòng muộn (kèm mốc giờ trả phòng mới và điều chỉnh chi phí nếu có).
  - Hoàn tất trả phòng (tiêu chuẩn, trả phòng sớm hoặc trả phòng muộn kèm tổng kết công nợ/khoản chờ hoàn tiền nếu có).
- **FR-005 (Phát sinh Nhắc lịch Chủ động có Chống trùng lặp):** Hệ thống PHẢI tự động đánh giá và phát sinh tối đa 01 thông báo nhắc lịch cho mỗi mốc thời gian đối với các đơn đang hoạt động thuộc tài khoản khách hàng (tính theo múi giờ cơ sở khách sạn):
  - Đơn `Chờ thanh toán` sắp hết hạn giữ chỗ (còn dưới hoặc bằng `30 phút`).
  - Đơn `Đã xác nhận` sắp đến giờ nhận phòng tiêu chuẩn (trong vòng `24 giờ` tới).
  - Đơn `Đang lưu trú` sắp đến giờ trả phòng dự kiến — tiêu chuẩn hoặc giờ trả phòng muộn đã duyệt (trong vòng `2 giờ` tới).
- **FR-006 (Trang Trung tâm Thông báo với Bộ lọc & Phân trang):** Hệ thống PHẢI cung cấp trang Trung tâm Thông báo dành riêng cho khách hàng đã đăng nhập (chuyển hướng về Đăng nhập nếu chưa xác thực), hỗ trợ phân trang, lọc theo trạng thái (`Tất cả` / `Chưa đọc`) và lọc theo nhóm (`Tất cả` / `Đặt phòng` / `Thanh toán` / `Lưu trú & Nhắc lịch`), kèm trạng thái rỗng chuẩn mực.
- **FR-007 (Quản lý Trạng thái Đã đọc & Điều hướng sâu):**
  - Khách hàng PHẢI có thể đánh dấu `Đã đọc` cho từng thông báo riêng lẻ hoặc đánh dấu `Đã đọc` toàn bộ thông báo chưa đọc chỉ bằng một thao tác; hệ thống KHÔNG cho phép xóa thông báo nhằm bảo toàn lịch sử đối soát giao dịch và lưu trú.
  - Khi khách hàng bấm vào một thông báo gắn với đơn đặt phòng (ở mọi trạng thái), hệ thống PHẢI tự động đánh dấu thông báo đó là `Đã đọc` (nếu đang chưa đọc), cập nhật ngay bộ đếm chưa đọc và luôn điều hướng tới trang **Đơn đặt phòng của tôi (`/my-bookings`)** đồng thời tự động mở chi tiết đúng đơn đặt phòng liên quan (hiển thị trạng thái mới nhất và nút thanh toán nếu còn công nợ/chờ thanh toán).
- **FR-008 (Đồng bộ Định kỳ & Làm mới Tức thời):** Hệ thống PHẢI tự động cập nhật số lượng thông báo chưa đọc định kỳ (mặc định mỗi `60 giây` khi cửa sổ trình duyệt đang hoạt động) và làm mới ngay lập tức sau khi khách hàng hoàn tất các thao tác tạo đơn, thanh toán hoặc hủy đơn trên Trang Khách hàng.
- **FR-009 (Bảo mật Cách ly, Ẩn dữ liệu Nội bộ & Không chặn Nghiệp vụ Chính):**
  - Toàn bộ truy vấn và thao tác đánh dấu đã đọc PHẢI kiểm tra nghiêm ngặt quyền sở hữu của tài khoản đang đăng nhập; từ chối truy cập chéo tài khoản.
  - Nội dung thông báo tuyệt đối KHÔNG chứa ghi chú nội bộ, tên nhân viên, thông tin phiếu duyệt ngoại lệ hay dữ liệu khách hàng khác.
  - Lỗi phát sinh khi ghi nhận thông báo tuyệt đối KHÔNG được làm gián đoạn hoặc hoàn tác giao dịch đặt phòng, thanh toán hay tác nghiệp Lễ tân.
- **FR-010 (Đa ngôn ngữ Song ngữ Động & Không Dữ liệu Ảo):** 100% nhãn giao diện, bộ lọc, nút thao tác, tiêu đề và nội dung thông báo PHẢI hỗ trợ song ngữ Việt – Anh động theo ngôn ngữ đang chọn (không có văn bản cứng) và sử dụng 100% dữ liệu thực từ hệ thống.

### 3.2. Key Entities (Thực thể dữ liệu chính)

- **Thông báo Khách hàng (Customer Notification):**
  - Đại diện cho một bản ghi thông báo bền vững gửi tới một tài khoản khách hàng cụ thể.
  - Thuộc tính chính: định danh thông báo, mã tài khoản khách hàng sở hữu, mã đơn đặt phòng liên quan (tùy chọn), mã cơ sở khách sạn/doanh nghiệp liên quan (tùy chọn), nhóm thông báo (`Đặt phòng` / `Thanh toán` / `Lưu trú & Nhắc lịch`), loại sự kiện cụ thể, mức độ ưu tiên (`Thông tin` / `Cảnh báo` / `Quan trọng`), khóa tiêu đề & khóa nội dung kèm bộ tham số động để hiển thị song ngữ, khóa chống trùng lặp (`DeduplicationKey`), đường dẫn điều hướng mục tiêu, trạng thái đã đọc (`IsRead`), thời điểm đọc (`ReadAt`) và thời điểm tạo (`CreationTime`).
- **Nhóm Thông báo (Notification Category):**
  - Phân loại nghiệp vụ phục vụ hiển thị biểu tượng và lọc tại Trung tâm Thông báo: `Đặt phòng (Booking)`, `Thanh toán (Payment)`, `Lưu trú & Nhắc lịch (Stay)`.
- **Loại Sự kiện Thông báo (Notification Event Type):**
  - Danh mục chuẩn hóa gồm 24 sự kiện vòng đời chia theo 3 nhóm (`Đặt phòng`, `Thanh toán`, `Lưu trú & Nhắc lịch`) được quy định chi tiết tại Mục 3.3.

### 3.3. Danh mục đầy đủ 24 Trường hợp Thông báo (Notification Event Matrix)

#### Nhóm 1: Đặt phòng & Xác nhận (`Đặt phòng`)

| # | Sự kiện | Điều kiện kích hoạt | Mức độ | Thông tin chính hiển thị | Đích điều hướng |
| --- | --- | --- | --- | --- | --- |
| 1 | Đặt phòng thành công (Đã xác nhận) | Tạo đơn trả tại khách sạn thành công | Thông tin | Mã đơn, tên khách sạn, hạng phòng, ngày nhận–trả | Chi tiết đơn |
| 2 | Đặt phòng thành công (Chờ thanh toán) | Tạo đơn gói thanh toán trước/đặt cọc thành công | Cảnh báo | Mã đơn, tên khách sạn, số tiền cần thanh toán, hạn giữ chỗ | Chi tiết đơn / Thanh toán |
| 3 | Khách sạn xác nhận đơn | Lễ tân hoặc Quản lý xác nhận đơn chờ duyệt | Thông tin | Mã đơn, tên khách sạn, ngày nhận phòng | Chi tiết đơn |
| 4 | Đơn tự hủy do quá hạn thanh toán | Quá thời hạn giữ chỗ mà chưa thanh toán | Quan trọng | Mã đơn, tên khách sạn, lý do hết hạn thanh toán | Chi tiết đơn |
| 5 | Khách tự hủy đơn thành công | Khách hàng chủ động hủy đơn trên trang Đơn của tôi | Thông tin | Mã đơn, tên khách sạn, trạng thái hoàn tiền dự kiến (nếu có) | Chi tiết đơn |
| 6 | Khách sạn / Lễ tân hủy hoặc từ chối đơn | Lễ tân hủy đơn, Quản lý từ chối đơn, hoặc sự cố đóng phòng khẩn cấp | Quan trọng | Mã đơn, tên khách sạn, lý do hủy công khai & thông tin hoàn tiền (nếu có) | Chi tiết đơn |
| 7 | Đơn bị đánh dấu Không đến nhận phòng | Lễ tân hoặc Quản lý đánh dấu `No-Show` sau khi quá hạn nhận phòng | Quan trọng | Mã đơn, tên khách sạn, trạng thái `No-Show` | Chi tiết đơn |

#### Nhóm 2: Thanh toán, Công nợ & Hoàn tiền (`Thanh toán`)

| # | Sự kiện | Điều kiện kích hoạt | Mức độ | Thông tin chính hiển thị | Đích điều hướng |
| --- | --- | --- | --- | --- | --- |
| 8 | Thanh toán trực tuyến thành công | Giao dịch cổng thanh toán thành công | Thông tin | Mã đơn, số tiền đã thanh toán, trạng thái thanh toán & công nợ còn lại | Chi tiết đơn |
| 9 | Thanh toán trực tuyến thất bại / bị hủy | Giao dịch cổng thanh toán thất bại hoặc bị hủy | Cảnh báo | Mã đơn, số tiền giao dịch không thành công, nhắc thử lại trong hạn giữ chỗ | Chi tiết đơn / Thanh toán lại |
| 10 | Lễ tân xác nhận đã thu tiền tại quầy | Lễ tân xác nhận thu tiền (thu đủ hoặc thu bổ sung công nợ) | Thông tin | Mã đơn, số tiền vừa ghi nhận, công nợ còn lại | Chi tiết đơn |
| 11 | Ghi nhận khoản chờ hoàn tiền | Phát sinh tiền thừa cần hoàn sau khi hủy đơn hoặc trả phòng sớm | Thông tin | Mã đơn, số tiền dự kiến hoàn và trạng thái đang xử lý hoàn tiền | Chi tiết đơn |
| 12 | Xác nhận đã hoàn tiền | Lễ tân xác nhận hoàn tiền xong cho đơn hủy hoặc đơn trả phòng sớm | Thông tin | Mã đơn, số tiền đã hoàn trả thành công | Chi tiết đơn |

#### Nhóm 3: Biến động Lưu trú (`Lưu trú & Nhắc lịch`)

| # | Sự kiện | Điều kiện kích hoạt | Mức độ | Thông tin chính hiển thị | Đích điều hướng |
| --- | --- | --- | --- | --- | --- |
| 13 | Đã nhận phòng (Tiêu chuẩn) | Lễ tân hoàn tất thủ tục nhận phòng tiêu chuẩn | Thông tin | Mã đơn, tên khách sạn, số phòng, ngày/giờ trả phòng dự kiến | Chi tiết đơn |
| 14 | Đã nhận phòng sớm | Lễ tân hoàn tất nhận phòng sớm trước giờ tiêu chuẩn | Thông tin | Mã đơn, số phòng, mốc nhận sớm, phụ thu nhận sớm (nếu có) & công nợ | Chi tiết đơn |
| 15 | Đổi phòng trong kỳ lưu trú | Lễ tân chuyển phòng vật lý cho đơn đang lưu trú | Thông tin | Mã đơn, số phòng cũ → số phòng mới (ẩn lý do nội bộ) | Chi tiết đơn |
| 16 | Gia hạn lưu trú thành công | Lễ tân xác nhận gia hạn thêm đêm cho đơn đang lưu trú | Thông tin | Mã đơn, ngày trả mới, số đêm gia hạn, chi phí phát sinh & công nợ còn lại | Chi tiết đơn |
| 17 | Đặt thêm phòng — Gộp vào đơn hiện tại | Lễ tân đặt thêm phòng cùng hạng/cùng ngày gộp vào đơn gốc | Thông tin | Mã đơn, số phòng mới thêm, tổng số phòng, chi phí phát sinh & công nợ | Chi tiết đơn |
| 18 | Đặt thêm phòng — Tạo đơn liên kết mới | Lễ tân đặt thêm phòng khác hạng/khác ngày tạo đơn liên kết cùng nhóm | Thông tin | Mã đơn liên kết mới, mã đơn gốc, hạng phòng, khoảng ngày, chi phí phát sinh | Chi tiết đơn liên kết |
| 19 | Phê duyệt trả phòng muộn | Lễ tân duyệt yêu cầu trả phòng muộn | Thông tin | Mã đơn, giờ trả phòng muộn đã duyệt, phụ thu phát sinh (nếu có) & công nợ | Chi tiết đơn |
| 20 | Hủy đăng ký trả phòng muộn | Lễ tân hủy đăng ký trả phòng muộn trước giờ trả chuẩn | Cảnh báo | Mã đơn, giờ trả phòng quay về mốc tiêu chuẩn & điều chỉnh chi phí | Chi tiết đơn |
| 21 | Hoàn tất trả phòng (Tiêu chuẩn / Sớm / Muộn) | Lễ tân hoàn tất thủ tục trả phòng | Thông tin | Mã đơn, tên khách sạn, tổng kết lưu trú (công nợ còn lại hoặc khoản chờ hoàn nếu có) | Chi tiết đơn |

#### Nhóm 4: Nhắc lịch Chủ động theo Thời gian thực (`Lưu trú & Nhắc lịch`)

| # | Sự kiện | Điều kiện kích hoạt | Mức độ | Thông tin chính hiển thị | Đích điều hướng |
| --- | --- | --- | --- | --- | --- |
| 22 | Nhắc đơn chờ thanh toán sắp hết hạn | Đơn `Chờ thanh toán` còn `≤ 30 phút` trước hạn giữ chỗ | Quan trọng | Mã đơn, thời hạn còn lại, nhắc hoàn tất thanh toán | Chi tiết đơn / Thanh toán |
| 23 | Nhắc lịch sắp đến giờ nhận phòng | Đơn `Đã xác nhận` còn `≤ 24 giờ` tới giờ nhận phòng tiêu chuẩn (theo múi giờ khách sạn) | Thông tin | Mã đơn, tên khách sạn, địa chỉ, ngày & giờ nhận phòng tiêu chuẩn | Chi tiết đơn |
| 24 | Nhắc lịch sắp đến giờ trả phòng | Đơn `Đang lưu trú` còn `≤ 2 giờ` tới giờ trả phòng tiêu chuẩn hoặc giờ trả phòng muộn đã duyệt (theo múi giờ khách sạn) | Cảnh báo | Mã đơn, số phòng, mốc giờ trả phòng dự kiến hiện hành | Chi tiết đơn |

#### Các trường hợp KHÔNG phát sinh thông báo
- Đơn đặt phòng của khách vãng lai không gắn tài khoản người dùng trên hệ thống.
- Các thao tác nội bộ khách sạn không tác động trực tiếp tới khách hàng: gửi/duyệt phiếu ngoại lệ nội bộ, cập nhật trạng thái dọn phòng buồng phòng, chỉnh sửa ghi chú nội bộ nhân viên, hoặc gán trước phòng vật lý trước khi nhận phòng.
- Các nhắc lịch trùng lặp cho đơn đã bị hủy, đã thanh toán đủ hoặc đã hoàn tất trả phòng.

---

## 4. Tiêu chí thành công (Success Criteria)

### Measurable Outcomes

- **SC-001 (Độ kịp thời của thông báo sự kiện):** 100% sự kiện đặt phòng, thanh toán và biến động lưu trú hợp lệ phát sinh thông báo sẵn sàng hiển thị cho chủ đơn trong vòng dưới `5 giây` sau khi giao dịch hoàn tất (và tự động cập nhật trên thanh điều hướng trong tối đa `60 giây` mà không cần tải lại trang).
- **SC-002 (Độ chính xác chống trùng lặp):** 0% thông báo bị nhân bản trùng lặp đối với cùng một giao dịch hoặc cùng một mốc nhắc lịch khi người dùng tải lại trang nhiều lần hoặc khi hệ thống đồng bộ định kỳ.
- **SC-003 (An toàn dữ liệu & Quyền riêng tư tuyệt đối):** 100% yêu cầu đọc hoặc cập nhật thông báo thuộc tài khoản khách hàng khác bị từ chối; 0% thông tin nội bộ nhân viên (ghi chú nội bộ, phiếu duyệt ngoại lệ, tên nhân viên) xuất hiện trong nội dung thông báo gửi khách.
- **SC-004 (Trải nghiệm tra cứu & Điều hướng nhanh):** Khách hàng có thể mở chuông, nhận diện thông báo mới nhất và đi tới đúng chi tiết đơn đặt phòng liên quan trong vòng dưới `10 giây` (tối đa `2` lần bấm chuột).
- **SC-005 (Toàn vẹn nghiệp vụ lõi):** 0% giao dịch đặt phòng, thanh toán hoặc tác nghiệp Lễ tân bị lỗi hay chậm trễ đáng kể do tác vụ tạo thông báo.
- **SC-006 (Chất lượng song ngữ & Trải nghiệm nhất quán):** 100% nội dung thông báo (kể cả thông báo đã tạo trước đó) chuyển đổi ngôn ngữ Việt – Anh chuẩn xác khi khách đổi ngôn ngữ, không chứa văn bản cứng hay dữ liệu giả lập.

---

## 5. Giả định & Phụ thuộc (Assumptions & Dependencies)

### 5.1. Giả định mặc định (Assumptions)

- **Cơ chế đồng bộ phía khách hàng:** Phiên bản đầu tiên sử dụng đồng bộ định kỳ nhẹ từ máy chủ (mặc định mỗi `60 giây` khi tab đang hoạt động, kèm làm mới tức thời ngay sau hành động đặt phòng/thanh toán của khách) — nhất quán với cơ chế chuông cảnh báo Lễ tân ở `RM-020` và đảm bảo hoạt động ổn định không cần hạ tầng kết nối thời gian thực bổ sung.
- **Các ngưỡng thời gian nhắc lịch mặc định:**
  - Nhắc sắp hết hạn thanh toán giữ chỗ: khi còn `≤ 30 phút` trước thời điểm hết hạn phiên/giữ chỗ thanh toán.
  - Nhắc sắp nhận phòng: trong vòng `24 giờ` trước mốc giờ nhận phòng tiêu chuẩn của ngày nhận phòng (theo múi giờ khách sạn).
  - Nhắc sắp trả phòng: trong vòng `2 giờ` trước mốc giờ trả phòng dự kiến (giờ trả phòng tiêu chuẩn hoặc giờ trả phòng muộn đã duyệt, theo múi giờ khách sạn).
- **Lưu giữ lịch sử thông báo:** Thông báo của khách hàng được lưu giữ bền vững trong hệ thống (tối thiểu `90 ngày` hoặc toàn bộ lịch sử đơn) để khách hàng đối soát bất cứ lúc nào tại Trung tâm Thông báo.
- **Cấu hình bật/tắt thông báo:** Toàn bộ thông báo giao dịch đặt phòng, thanh toán và lưu trú là thông báo thiết yếu nên được kích hoạt mặc định cho mọi tài khoản khách hàng đã đăng nhập.

### 5.2. Phụ thuộc liên phân hệ (Dependencies)

- **RM-004 & RM-013 (Shared UI & Giao diện Khách hàng):** Cung cấp thanh điều hướng Trang Khách hàng (`CustomerLayout`) và hệ màu Đỏ sẫm (`#990000`) & Đen (`#000000`) chuẩn Hiến pháp.
- **RM-015 (Đặt phòng & Đơn đặt phòng của tôi):** Cung cấp vòng đời tạo đơn đặt phòng và màn hình đích `/my-bookings` / chi tiết đơn để điều hướng sâu từ thông báo.
- **RM-016 (Thanh toán Trực tuyến & Thu tiền Quầy):** Cung cấp các sự kiện thanh toán trực tuyến thành công/thất bại, xác nhận thu tiền tại quầy và hủy đơn chờ thanh toán.
- **RM-017, RM-019, RM-020, RM-021 (Vận hành Lưu trú Nâng cao):** Cung cấp các sự kiện gia hạn lưu trú, nhận phòng sớm, trả phòng sớm/muộn, hoàn tiền, đặt thêm phòng trong kỳ lưu trú và chuẩn múi giờ khách sạn (`StandardCheckInTime`, `StandardCheckOutTime`, `TimeZoneId`).

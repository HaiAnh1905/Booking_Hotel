# ĐẶC TẢ TÍNH NĂNG: HỆ THỐNG THÔNG BÁO KHÁCH HÀNG QUA EMAIL (RM-023)

**Feature Branch:** `023-customer-email-notifications`  
**Ngày tạo:** 2026-12-08  
**Trạng thái:** Clarified — Ready for Planning  
**Mã Roadmap:** `RM-023`  
**Wave:** Wave 1 — Vận hành nâng cao (All-in-One OTA + Integrated PMS)  
**Module:** Customer Portal / Customer Email Notifications  
**Priority:** P1  
**Input:** `/speckit.specify RM-023` (dựa trên `docs/roadmap.md#RM-023`, mở rộng trực tiếp từ Hệ thống Thông báo Trong ứng dụng `RM-022` và mẫu Email Xác nhận Đặt phòng `RM-015`)

---

## 1. Tổng quan (Overview)

### 1.1. Mục tiêu

Mở rộng hệ thống thông báo khách hàng (`RM-022`) sang **kênh Email giao dịch & nhắc lịch tự động (Transactional & Proactive Reminder Emails)** để khách hàng nhận được thông tin chính xác, minh bạch và kịp thời ngay trong hộp thư cá nhân — kể cả khi họ không mở trình duyệt hoặc không đăng nhập vào trang web:

- **Bao phủ các sự kiện trọng yếu của vòng đời Đặt phòng – Thanh toán – Lưu trú:** Tự động gửi email thông báo cho **22 sự kiện trọng yếu** phát sinh trên đơn đặt phòng (19 sự kiện vòng đời trọng yếu: tạo đơn, xác nhận, thanh toán thành công/thu tiền quầy, hủy/No-Show/hoàn tiền, nhận phòng sớm, đổi phòng, gia hạn, đặt thêm phòng, trả phòng muộn/sớm, hoàn tất trả phòng; và 3 mốc nhắc lịch tự động nền: sắp hết hạn thanh toán giữ chỗ, sắp đến giờ nhận phòng, sắp đến giờ trả phòng). Bỏ qua gửi email cho 2 sự kiện ít cần thiết qua hộp thư (`Thanh toán trực tuyến thất bại` và `Nhận phòng tiêu chuẩn` — chỉ hiển thị trong ứng dụng `RM-022`) để tránh gây nhiễu hộp thư khách hàng.
- **Trải nghiệm Email chuyên nghiệp chuẩn thương hiệu `Booking Hotel`:** Hợp nhất và nâng cấp mẫu email xác nhận sẵn có (`RM-015`) thành bộ mẫu Email HTML đồng bộ chuẩn nhận diện Khách hàng (Đỏ sẫm `#990000` & Đen `#000000`, tên thương hiệu tách rời `Booking Hotel`), hỗ trợ song ngữ Việt – Anh và tích hợp nút điều hướng trực tiếp tới đúng chi tiết đơn trên trang **Đơn đặt phòng của tôi (`/my-bookings?bookingId=...`)**.
- **Tin cậy, Bất đồng bộ & Không chặn nghiệp vụ chính:** Mọi email được đưa vào hàng đợi xử lý nền có cơ chế thử lại tự động khi máy chủ gửi thư gặp gián đoạn tạm thời, chống gửi lặp bằng khóa duy nhất và lưu nhật ký gửi email phục vụ đối soát. Sự cố kết nối máy chủ thư tuyệt đối không bao giờ làm thất bại hay chậm giao dịch đặt phòng, thanh toán hay tác nghiệp tại quầy Lễ tân.
- **Bảo mật & Ẩn tuyệt đối dữ liệu nội bộ:** Email chỉ chứa thông tin công khai dành cho khách hàng, tuyệt đối không tiết lộ ghi chú nội bộ Lễ tân, tên nhân viên thao tác, phiếu duyệt ngoại lệ hay thông tin khách khác.

### 1.2. Phạm vi rõ ràng (Scope Boundaries)

- **Trong phạm vi (In-Scope):**
  - Tự động tạo và gửi email cho **22 trường hợp sự kiện trọng yếu** (19 sự kiện vòng đời trọng yếu + 3 mốc nhắc lịch chủ động, lọc từ danh mục 24 sự kiện `RM-022`; không gửi email cho `Thanh toán trực tuyến thất bại` và `Nhận phòng tiêu chuẩn`).
  - Gửi email tới địa chỉ email hợp lệ gắn trên đơn đặt phòng (ưu tiên email người đặt đơn; bao gồm cả khách có tài khoản lẫn khách vãng lai nếu đơn có lưu email hợp lệ).
  - Hợp nhất cơ chế gửi email xác nhận đặt phòng hiện tại (`RM-015`) vào hệ thống mới để đảm bảo mỗi lần đặt phòng chỉ gửi đúng 01 email, không bị gửi trùng 2 thư.
  - Bộ mẫu Email HTML chuẩn thương hiệu `Booking Hotel` (responsive tốt trên máy tính & điện thoại), hỗ trợ song ngữ Việt – Anh, chứa tóm tắt đơn và nút xem chi tiết đơn (`/my-bookings?bookingId=...`).
  - Hàng đợi gửi email bất đồng bộ có cơ chế thử lại tự động (tối đa `3` lần thử giãn cách khi lỗi tạm thời), khóa chống gửi trùng lặp và lưu **Nhật ký Gửi Email** (`Chờ gửi` / `Đã gửi` / `Thất bại`, số lần thử, thời điểm gửi, thông tin lỗi tóm tắt).
  - Tiến trình nhắc lịch tự động nền định kỳ quét các đơn đang hoạt động theo múi giờ địa phương của cơ sở khách sạn để gửi email nhắc nhở đúng thời điểm ngay cả khi khách ngoại tuyến.
- **Ngoài phạm vi (Out-of-Scope):**
  - Gửi email quảng cáo, bản tin khuyến mãi (Newsletter / Marketing Campaigns) hoặc công cụ kéo–thả soạn thảo mẫu email tự do cho Quản trị viên.
  - Kênh tin nhắn SMS, Zalo OA, hoặc Push Notification trên ứng dụng di động.
  - Theo dõi tỷ lệ mở thư (tracking pixel) hay theo dõi lượt bấm liên kết nâng cao.
  - Trang quản trị cấu hình máy chủ SMTP riêng (tái sử dụng cấu hình gửi email chuẩn sẵn có của hệ thống) và màn hình giao diện quản lý Nhật ký Gửi Email riêng (chỉ lưu trong CSDL kèm API tra cứu/gửi lại nội bộ cho Quản trị ở phiên bản này).

### 1.3. Đối tượng sử dụng

- **Khách hàng đặt phòng (Customer & Guest có email hợp lệ trên đơn):**
  - Nhận email thông báo tự động tại hộp thư cá nhân ngay khi đơn đặt phòng có thay đổi trạng thái, phát sinh thanh toán/hoàn tiền, thay đổi kỳ lưu trú hoặc đến mốc nhắc lịch.
  - Bấm vào nút CTA trong email để mở thẳng trang Đơn đặt phòng của tôi tại đúng đơn tương ứng (yêu cầu đăng nhập nếu chưa xác thực).
- **Vận hành / Quản trị hệ thống (System Admin / Support):**
  - Tra cứu nhật ký gửi email khi cần đối soát hoặc kiểm tra nguyên nhân khách báo chưa nhận được thư (trạng thái gửi, số lần thử lại, lý do lỗi từ máy chủ thư).

### 1.4. Nguyên tắc nghiệp vụ cốt lõi (Business Rules)

- **BR-001 (Xác định người nhận & Bỏ qua email không hợp lệ):**
  - Địa chỉ nhận email được lấy từ email người đặt ghi nhận trên đơn đặt phòng (hoặc email tài khoản khách hàng nếu trường email trên đơn để trống).
  - Nếu đơn không có địa chỉ email hoặc định dạng email không hợp lệ, hệ thống bỏ qua việc gửi email mà không phát sinh lỗi cho giao dịch chính.
- **BR-002 (Chống gửi trùng lặp tuyệt đối — Deduplication):**
  - Mỗi sự kiện nghiệp vụ hoặc mỗi mốc nhắc lịch của cùng một đơn đặt phòng chỉ được xếp hàng gửi tối đa **01** email nhờ khóa chống trùng lặp duy nhất.
  - Hợp nhất luồng gửi email xác nhận đặt phòng cũ (`RM-015`) vào hệ thống này để tránh gửi 2 email xác nhận cho cùng một đơn mới tạo.
- **BR-003 (Xử lý Bất đồng bộ, Thử lại & Không chặn Giao dịch lõi):**
  - Việc xếp hàng gửi email và gửi qua máy chủ thư PHẢI chạy tách biệt, bất đồng bộ; lỗi máy chủ thư (mất kết nối, timeout, sai cấu hình) tuyệt đối KHÔNG được làm thất bại, chậm trễ hay hoàn tác giao dịch đặt phòng, thanh toán hay tác nghiệp quầy Lễ tân.
  - Khi gửi thất bại do lỗi tạm thời, hệ thống tự động thử lại tối đa `3` lần theo chu kỳ giãn cách (ví dụ sau `1 phút`, `5 phút`, `15 phút`); nếu vẫn thất bại sau `3` lần mới chuyển trạng thái cuối là `Thất bại` và ghi nhận lý do lỗi để đối soát.
- **BR-004 (Ẩn tuyệt đối dữ liệu nội bộ khách sạn):** Nội dung email CHỈ sử dụng các tham số công khai đã được kiểm duyệt (tái sử dụng quy tắc lọc dữ liệu công khai từ `RM-022`); tuyệt đối không đưa ghi chú nội bộ, tên nhân viên thao tác, lý do miễn phụ thu nội bộ hay thông tin khách khác vào tiêu đề hoặc nội dung email.
- **BR-005 (Ngôn ngữ Email & Định dạng chuẩn thương hiệu `Booking Hotel`):**
  - Email được biên soạn theo ngôn ngữ ưu tiên của khách hàng tại thời điểm phát sinh sự kiện (Tiếng Việt hoặc Tiếng Anh; mặc định Tiếng Việt nếu không xác định được ngôn ngữ từ ngữ cảnh nền), không chứa văn bản cứng thiếu bản dịch.
  - Tiêu đề, phần đầu và phần chân trang email luôn hiển thị chuẩn tên thương hiệu tách rời **`Booking Hotel`** và hệ màu nhận diện Khách hàng (`#990000` & `#000000`).
- **BR-006 (Nhắc lịch Nền chính xác theo Múi giờ Cơ sở Khách sạn):** Tiến trình nhắc lịch tự động nền đánh giá 3 mốc thời gian (sắp hết hạn thanh toán `≤ 30 phút`, sắp nhận phòng `≤ 24 giờ`, sắp trả phòng `≤ 2 giờ`) theo múi giờ địa phương của từng cơ sở khách sạn; tự động nhận mốc mới nếu đơn đã gia hạn hoặc duyệt trả phòng muộn, và bỏ qua các đơn đã hủy, đã hoàn tất hoặc `No-Show`.

---

## Clarifications

### Session 2026-12-08

- Q: Khi phát sinh sự kiện trên đơn đặt phòng, hệ thống nên gửi email cho toàn bộ 24 trường hợp sự kiện hay chỉ gửi cho một nhóm sự kiện trọng yếu để tránh gửi quá nhiều thư vào hộp thư khách? → A: **Option B** — Chỉ gửi email cho **22 sự kiện trọng yếu** (19 sự kiện vòng đời trọng yếu + 3 mốc nhắc lịch nền); bỏ qua gửi email cho `Thanh toán trực tuyến thất bại` và `Nhận phòng tiêu chuẩn` (chỉ thông báo trong ứng dụng `RM-022`) để tránh gây nhiễu hộp thư.
- Q: Đối với email Xác nhận Đặt phòng mới (hiện đã có mẫu chi tiết bảng giá từng đêm, danh sách khách lưu trú và chính sách hủy từ `RM-015`), hệ thống nên xử lý nội dung mẫu email này như thế nào khi hợp nhất vào `RM-023`? → A: **Option A** — Giữ nguyên nội dung chi tiết đầy đủ cho email Đặt phòng mới (đưa qua hàng đợi bất đồng bộ có retry & nhật ký của `RM-023`) và dùng mẫu Email HTML thống nhất chuẩn thương hiệu `Booking Hotel` cho 20 sự kiện còn lại.
- Q: Đối với Nhật ký Gửi Email (`CustomerEmailLog`), phạm vi `RM-023` có cần xây dựng thêm màn hình giao diện quản trị để tra cứu/gửi lại email thất bại hay chỉ cần lưu trong CSDL kèm API tra cứu nội bộ cho Quản trị? → A: **Option A** — Lưu Nhật ký Gửi Email trong CSDL kèm API tra cứu/gửi lại nội bộ cho Quản trị hệ thống (chưa dựng màn hình UI quản lý Email Log riêng ở phiên bản này).

---

## 2. Kịch bản người dùng & Kiểm thử (User Scenarios & Testing)

### User Story 1 — Nhận Email HTML Chuẩn Thương hiệu cho các Sự kiện Đặt phòng & Thanh toán (Priority: P1)

Khi khách hàng tạo đơn đặt phòng mới, hoàn tất hoặc gặp lỗi thanh toán trực tuyến, được Lễ tân xác nhận thu tiền, tự hủy đơn, đơn tự hủy do quá hạn thanh toán, bị khách sạn hủy/từ chối, bị đánh dấu `No-Show`, hoặc có cập nhật hoàn tiền, hệ thống tự động xếp hàng và gửi một email HTML trình bày rõ ràng, chuyên nghiệp tới hộp thư của khách kèm nút bấm mở thẳng chi tiết đơn.

**Why this priority:** Đặt phòng, thanh toán và hủy/hoàn tiền là các sự kiện tài chính quan trọng nhất mà khách hàng luôn kỳ vọng có biên nhận/thông báo qua email để lưu trữ và đối soát.

**Independent Test:** Thực hiện lần lượt: (a) khách tạo đơn `PendingPayment`, (b) thanh toán trực tuyến thành công, (c) khách hủy đơn có hoàn tiền và Lễ tân xác nhận đã hoàn tiền → kiểm tra hệ thống tạo đúng 4 bản ghi nhật ký gửi email tương ứng (không bị gửi trùng email xác nhận cũ của `RM-015`), mỗi email chứa đầy đủ mã đơn, tên khách sạn, số tiền/trạng thái, đúng tên thương hiệu `Booking Hotel` và liên kết `/my-bookings?bookingId=...`.

**Acceptance Scenarios:**

1. **Given** khách hàng hoàn tất đặt phòng mới có email hợp lệ, **When** đơn được tạo thành công (`Đã xác nhận` hoặc `Chờ thanh toán`), **Then** hệ thống xếp hàng và gửi đúng **01** email xác nhận (không gửi trùng với luồng email cũ), hiển thị mã đặt phòng, tên khách sạn, hạng phòng, ngày nhận–trả, tổng tiền (hoặc hạn thanh toán) và nút xem chi tiết đơn.
2. **Given** giao dịch thanh toán trực tuyến thành công (hoặc Lễ tân xác nhận thu tiền tại quầy), **When** trạng thái thanh toán được ghi nhận, **Then** khách hàng nhận được email thông báo thanh toán nêu rõ số tiền đã thanh toán và công nợ còn lại.
3. **Given** đơn bị hủy (khách tự hủy, quá hạn giữ chỗ, khách sạn hủy/từ chối, đóng phòng khẩn cấp) hoặc được cập nhật trạng thái hoàn tiền (`Chờ hoàn tiền` / `Đã hoàn tiền`), **When** thao tác hoàn tất, **Then** khách hàng nhận email thông báo tương ứng với lý do công khai và số tiền hoàn (nếu có), không lộ bất kỳ ghi chú nội bộ nào.

---

### User Story 2 — Nhận Email Cập nhật Biến động Lưu trú do Lễ tân Thực hiện (Priority: P1)

Trong suốt thời gian khách đang lưu trú, mỗi khi Lễ tân thực hiện thao tác ảnh hưởng trực tiếp đến phòng ở, thời gian lưu trú hoặc chi phí của khách (nhận phòng / nhận phòng sớm, đổi phòng, gia hạn lưu trú, đặt thêm phòng gộp đơn hoặc tạo đơn liên kết, phê duyệt/hủy trả phòng muộn, trả phòng sớm hoặc hoàn tất trả phòng), hệ thống tự động gửi email tóm tắt minh bạch tới hộp thư khách hàng.

**Why this priority:** Khi đang đi du lịch hoặc công tác, khách hàng thường không mở trang web khách sạn liên tục; email tóm tắt giúp họ có ngay chứng từ cập nhật (số phòng mới, ngày trả phòng mới, phụ thu/công nợ phát sinh) để kiểm tra bất cứ lúc nào.

**Independent Test:** Với một đơn `CheckedIn` có email khách hàng, Lễ tân thực hiện Check-in sớm, Đổi phòng, Gia hạn lưu trú thêm 1 đêm, Đặt thêm phòng và Hoàn tất trả phòng → kiểm tra phát sinh đủ email tương ứng chứa đúng số phòng/ngày mới/chi phí phát sinh/công nợ, tuyệt đối không chứa tên nhân viên hay lý do miễn phí nội bộ.

**Acceptance Scenarios:**

1. **Given** Lễ tân hoàn tất gia hạn lưu trú hoặc đặt thêm phòng cho đơn đang ở, **When** giao dịch hoàn tất tại máy chủ, **Then** khách hàng nhận được email nêu rõ ngày trả phòng mới / số phòng mới thêm, chi phí phát sinh và công nợ còn lại kèm nút mở đơn để thanh toán trực tuyến nếu cần.
2. **Given** Lễ tân duyệt hoặc hủy trả phòng muộn, đổi phòng, nhận phòng sớm hoặc hoàn tất trả phòng, **When** thao tác hoàn tất, **Then** khách hàng nhận được email thông báo chính xác mốc giờ/số phòng mới và tổng kết tài chính công khai.

---

### User Story 3 — Nhận Email Nhắc lịch Tự động Nền dù Không Mở Trình duyệt (Priority: P2)

Một tiến trình tự động chạy nền định kỳ quét các đơn đặt phòng đang hoạt động (tính theo múi giờ từng cơ sở khách sạn) và chủ động gửi email nhắc nhở khách hàng tại 3 mốc quan trọng: đơn chờ thanh toán sắp hết hạn giữ chỗ (`≤ 30 phút`), sắp đến giờ nhận phòng (`≤ 24 giờ`), và sắp đến giờ trả phòng tiêu chuẩn hoặc trả phòng muộn đã duyệt (`≤ 2 giờ`), đảm bảo khách không bị lỡ lịch dù không mở trang web.

**Why this priority:** Nhắc lịch qua thông báo trong ứng dụng (`RM-022`) chỉ hiệu quả khi khách mở trang web; email nhắc lịch tự động nền giúp chủ động tiếp cận khách ngay trên điện thoại/hộp thư, giảm đáng kể tỷ lệ quá hạn thanh toán và `No-Show`.

**Independent Test:** Chuẩn bị 3 đơn thỏa 3 mốc thời gian (đơn `PendingPayment` còn 20 phút, đơn `Confirmed` sắp Check-in sau 12 giờ, đơn `CheckedIn` sắp Check-out sau 1 giờ) và chạy chu kỳ quét nhắc lịch nền 2 lần liên tiếp → xác nhận lần 1 gửi đúng 3 email nhắc lịch, lần 2 gửi `0` email trùng lặp.

**Acceptance Scenarios:**

1. **Given** đơn `Chờ thanh toán` còn `≤ 30 phút` trước hạn giữ chỗ và chưa từng gửi email nhắc hết hạn cho phiên đó, **When** tiến trình nhắc lịch nền chạy, **Then** gửi đúng 01 email nhắc thanh toán gấp kèm nút đi thẳng tới chi tiết đơn để thanh toán.
2. **Given** đơn `Đã xác nhận` còn `≤ 24 giờ` tới giờ nhận phòng tiêu chuẩn theo múi giờ khách sạn, **When** tiến trình nhắc lịch nền chạy, **Then** gửi đúng 01 email nhắc lịch nhận phòng kèm tên khách sạn, ngày và giờ nhận phòng tiêu chuẩn.
3. **Given** đơn `Đang lưu trú` còn `≤ 2 giờ` tới giờ trả phòng dự kiến (giờ chuẩn hoặc giờ trả muộn đã duyệt), **When** tiến trình nhắc lịch nền chạy, **Then** gửi đúng 01 email nhắc trả phòng; nếu sau đó đơn được gia hạn hoặc duyệt trả muộn sang mốc mới thì mốc mới vẫn được nhắc đúng 01 lần.

---

### User Story 4 — Hàng đợi Gửi Email An toàn, Tự động Thử lại & Nhật ký Đối soát (Priority: P2)

Mọi email gửi đi đều được ghi nhận trong Nhật ký Gửi Email với trạng thái rõ ràng (`Chờ gửi` / `Đã gửi` / `Thất bại`). Nếu máy chủ gửi thư gặp sự cố tạm thời, hệ thống tự động thử lại theo lịch giãn cách mà không ảnh hưởng tới trải nghiệm đặt phòng của khách hay công việc của Lễ tân.

**Why this priority:** Máy chủ SMTP ngoài thực tế có thể chậm hoặc lỗi tạm thời; tách biệt gửi bất đồng bộ kèm retry và nhật ký đảm bảo độ tin cậy vận hành cao và dễ dàng truy vết khi khách phản hồi chưa nhận được email.

**Independent Test:** Mô phỏng máy chủ gửi thư trả lỗi ở lần thử 1 và thành công ở lần thử 2 → xác nhận thao tác đặt phòng ban đầu vẫn trả thành công ngay lập tức không bị chậm/lỗi, bản ghi nhật ký ghi nhận `RetryCount = 1` rồi chuyển `Sent` sau khi thử lại thành công; nếu lỗi liên tục 3 lần thì chuyển trạng thái `Failed` kèm thông báo lỗi tóm tắt và dừng thử lại.

**Acceptance Scenarios:**

1. **Given** máy chủ gửi thư đang ngừng hoạt động tạm thời, **When** khách tạo đơn đặt phòng mới, **Then** đơn đặt phòng vẫn tạo thành công bình thường; email được lưu ở trạng thái chờ thử lại và tự động gửi thành công ngay khi máy chủ gửi thư hoạt động lại trong vòng 3 lần thử.
2. **Given** máy chủ gửi thư từ chối vĩnh viễn sau `3` lần thử, **When** hết số lần thử tối đa, **Then** bản ghi nhật ký chuyển sang trạng thái `Thất bại`, lưu thông báo lỗi tóm tắt và không tiếp tục gửi lặp vô hạn.

---

### Edge Cases (Các tình huống biên)

- **EC-01 (Đơn của khách vãng lai không có email hoặc email sai định dạng):** Lễ tân tạo đơn trực tiếp cho khách walk-in không nhập email → hệ thống bỏ qua gửi email an toàn, không tạo bản ghi lỗi giả.
- **EC-02 (Khách đặt phòng nhận ngay trong vòng dưới 24 giờ trước giờ Check-in):** Đơn vừa tạo đã nhận email **Xác nhận đặt phòng thành công** trong cùng ngày nhận phòng → vẫn đảm bảo rõ ràng, tránh gửi ồ ạt 2 email trùng nội dung trong cùng 1 phút (chỉ gửi nhắc lịch Check-in nếu đơn được tạo trước mốc nhắc hoặc giãn cách hợp lý).
- **EC-03 (Chưa cấu hình máy chủ SMTP ở môi trường phát triển):** Khi môi trường dev chưa bật SMTP thực, giao dịch đặt phòng/thanh toán/Lễ tân vẫn hoạt động 100% bình thường, không văng lỗi ra giao diện người dùng và chỉ ghi nhận cảnh báo/nhật ký tương ứng.
- **EC-04 (Cùng một sự kiện thanh toán nhận đồng thời cả Return URL lẫn IPN Webhook):** Nhờ khóa chống trùng lặp theo giao dịch thanh toán, khách hàng chỉ nhận duy nhất **01** email xác nhận thanh toán thành công.
- **EC-05 (Đơn bị hủy trước khi email nhắc lịch trong hàng đợi kịp gửi):** Nếu một email nhắc lịch đang chờ thử lại nhưng đơn đã chuyển sang `Đã hủy` hoặc `Đã thanh toán đủ` (với nhắc sắp hết hạn thanh toán), hệ thống bỏ qua việc gửi nhắc lịch đã lỗi thời.
- **EC-06 (Tiêu đề/Nội dung chứa ký tự đặc biệt từ tên khách sạn hoặc lý do hủy):** Toàn bộ dữ liệu động khi ghép vào mẫu Email HTML PHẢI được mã hóa an toàn chống chèn mã độc HTML (HTML encoding / XSS prevention).

---

## 3. Yêu cầu chi tiết (Requirements)

### 3.1. Functional Requirements

- **FR-001 (Hợp nhất & Phủ đủ 22 Sự kiện Email Trọng yếu):** Hệ thống PHẢI hỗ trợ gửi email tự động cho **22 sự kiện trọng yếu** (19 sự kiện vòng đời: tạo đơn xác nhận/chờ thanh toán, khách sạn xác nhận, quá hạn thanh toán tự hủy, khách tự hủy, khách sạn hủy/từ chối, No-Show, thanh toán trực tuyến thành công, xác nhận thu tiền quầy, chờ hoàn tiền, đã hoàn tiền, nhận phòng sớm, đổi phòng, gia hạn lưu trú, đặt thêm phòng gộp đơn/đơn liên kết, duyệt/hủy trả phòng muộn, hoàn tất trả phòng; cùng 3 mốc nhắc lịch chủ động), bỏ qua gửi email cho `Thanh toán trực tuyến thất bại` và `Nhận phòng tiêu chuẩn`, đồng thời hợp nhất cơ chế gửi email xác nhận đặt phòng cũ của `RM-015` để không gửi trùng 2 email khi tạo đơn.
- **FR-002 (Xác định Người nhận & Kiểm tra Hợp lệ):** Hệ thống PHẢI tự động lấy email người đặt trên đơn (fallback về email tài khoản khách hàng nếu có), kiểm tra định dạng hợp lệ trước khi xếp hàng và bỏ qua êm ái nếu không có email hợp lệ.
- **FR-003 (Mẫu Email HTML Chuẩn Thương hiệu & Song ngữ):** Hệ thống PHẢI giữ nguyên nội dung biên nhận chi tiết đầy đủ (bảng giá từng đêm, khách lưu trú, chính sách hủy) cho email Đặt phòng mới (`RM-015`) được đưa qua hàng đợi bất đồng bộ `RM-023`, và dựng nội dung Email HTML responsive thống nhất cho 20 sự kiện còn lại theo hệ màu Khách hàng (`#990000` & `#000000`), hiển thị chuẩn tên thương hiệu tách rời `Booking Hotel`, hỗ trợ song ngữ Việt – Anh theo ngôn ngữ ưu tiên (mặc định Tiếng Việt cho tác vụ nền), mã hóa an toàn mọi tham số động (chống HTML injection) và cung cấp nút CTA dẫn tới `/my-bookings?bookingId=...`.
- **FR-004 (Hàng đợi Bất đồng bộ, Chống Trùng Lặp & Retry):**
  - Mọi yêu cầu gửi email PHẢI được ghi nhận vào hàng đợi bất đồng bộ với khóa chống trùng lặp (`DeduplicationKey`) đảm bảo mỗi sự kiện/mốc nhắc lịch chỉ tạo tối đa **01** email.
  - Tiến trình gửi nền PHẢI xử lý bất đồng bộ, tự động thử lại tối đa `3` lần với thời gian giãn cách tăng dần (`1 phút`, `5 phút`, `15 phút`) khi gặp lỗi tạm thời, và không bao giờ chặn hoặc hoàn tác giao dịch đặt phòng/thanh toán/Lễ tân.
- **FR-005 (Tiến trình Nhắc lịch Tự động Nền):** Hệ thống PHẢI có tiến trình định kỳ chạy nền đánh giá các đơn `PendingPayment` (còn `≤ 30 phút`), `Confirmed` (còn `≤ 24 giờ` tới giờ nhận phòng tiêu chuẩn) và `CheckedIn` (còn `≤ 2 giờ` tới giờ trả phòng tiêu chuẩn hoặc trả muộn đã duyệt) theo múi giờ cơ sở khách sạn (`TimeZoneId`) để xếp hàng gửi email nhắc lịch tự động.
- **FR-006 (Lưu Nhật ký Đối soát & API Tra cứu Nội bộ):** Hệ thống PHẢI lưu bền vững Nhật ký Gửi Email gồm: địa chỉ người nhận, mã đơn liên quan, loại sự kiện, ngôn ngữ, tiêu đề, trạng thái (`Chờ gửi` / `Đã gửi` / `Thất bại` / `Đã bỏ qua`), số lần thử, thời điểm thử kế tiếp, thời điểm gửi thành công và thông báo lỗi tóm tắt (nếu có), kèm API nội bộ phân quyền cho Quản trị hệ thống để tra cứu và kích hoạt gửi lại bản ghi thất bại khi cần (không cần màn hình UI riêng).
- **FR-007 (Bảo mật & Ẩn Dữ liệu Nội bộ):** Mọi nội dung email PHẢI đi qua bộ lọc tham số công khai (`RM-022`), tuyệt đối không chứa ghi chú nội bộ nhân viên, tên nhân viên, lý do miễn phụ thu nội bộ hay dữ liệu khách khác.

### 3.2. Key Entities (Thực thể dữ liệu chính)

- **Nhật ký & Hàng đợi Gửi Email Khách hàng (Customer Email Log / Outbox):**
  - Đại diện cho một bản ghi email cần gửi / đã gửi tới khách hàng.
  - Thuộc tính chính: định danh bản ghi, mã tài khoản khách hàng (tùy chọn), địa chỉ email người nhận, mã đơn đặt phòng liên quan (tùy chọn), mã đặt phòng công khai, mã cơ sở khách sạn/chuỗi liên quan, loại sự kiện (tái sử dụng 24 sự kiện `RM-022`), ngôn ngữ (`vi` / `en`), tiêu đề & nội dung HTML (hoặc khóa bản địa hóa + tham số công khai), khóa chống trùng lặp (`DeduplicationKey`), trạng thái gửi (`Pending` / `Sent` / `Failed` / `Skipped`), số lần đã thử (`RetryCount`), thời điểm thử kế tiếp (`NextAttemptAt`), thời điểm gửi thành công (`SentAt`), thông báo lỗi gần nhất (`LastError`) và thời điểm tạo (`CreationTime`).

---

## 4. Tiêu chí thành công (Success Criteria)

### Measurable Outcomes

- **SC-001 (Tốc độ gửi & Không ảnh hưởng giao dịch lõi):** 100% thao tác đặt phòng, thanh toán và tác nghiệp Lễ tân hoàn tất không bị tăng độ trễ bởi việc gửi SMTP và 0% giao dịch lõi bị lỗi khi máy chủ gửi thư gặp sự cố; trong điều kiện SMTP bình thường, email được gửi đi trong vòng dưới `60 giây` kể từ khi sự kiện phát sinh.
- **SC-002 (Chống gửi trùng lặp tuyệt đối):** 0% email bị gửi lặp cho cùng một sự kiện đặt phòng (bao gồm không trùng với luồng cũ `RM-015`), cùng một giao dịch thanh toán hoặc cùng một mốc nhắc lịch.
- **SC-003 (Độ bao phủ & Độ chính xác nhắc lịch nền):** 100% đơn đặt phòng hợp lệ thỏa 3 mốc nhắc lịch theo múi giờ khách sạn đều nhận đúng 01 email nhắc lịch ngay cả khi khách không mở trình duyệt.
- **SC-004 (Khả năng phục hồi & Đối soát):** 100% email lỗi tạm thời được tự động thử lại tối đa `3` lần và 100% trạng thái gửi (`Pending`/`Sent`/`Failed`) được ghi nhận đầy đủ trong Nhật ký Gửi Email.
- **SC-005 (Bảo mật & An toàn nội dung):** 0% thông tin nội bộ khách sạn bị lộ trong email và 100% dữ liệu động được mã hóa HTML an toàn.
- **SC-006 (Chuẩn thương hiệu & Song ngữ):** 100% mẫu email hiển thị đúng tên thương hiệu `Booking Hotel`, hệ màu Khách hàng và hỗ trợ song ngữ Việt – Anh (0 văn bản cứng thiếu bản dịch).

---

## 5. Giả định & Phụ thuộc (Assumptions & Dependencies)

### 5.1. Giả định mặc định (Assumptions)

- **Cấu hình gửi thư (SMTP):** Tái sử dụng cấu hình gửi email chuẩn của hệ thống (đã được dùng cho email xác nhận đặt phòng ở `RM-015` và đặt lại mật khẩu ở `RM-001`); có cờ cấu hình cho phép bật/tắt gửi thực tế ở môi trường kiểm thử/phát triển.
- **Chính sách thử lại mặc định:** Tối đa `3` lần thử lại với chu kỳ giãn cách `1 phút → 5 phút → 15 phút`; chu kỳ quét hàng đợi gửi email mặc định mỗi `30 giây` và chu kỳ quét nhắc lịch nền mặc định mỗi `5 phút`.
- **Ngôn ngữ mặc định cho tác vụ nền:** Khi sự kiện phát sinh trong phiên thao tác của khách hàng, dùng ngôn ngữ đang chọn của khách; khi sự kiện phát sinh từ Lễ tân hoặc tiến trình nhắc lịch nền, dùng Tiếng Việt (`vi`) mặc định (hoặc ngôn ngữ ưu tiên của tài khoản nếu có lưu).
- **Không yêu cầu giao diện quản trị cấu hình tắt/bật từng loại email ở phiên bản này:** Toàn bộ 24 loại email giao dịch & nhắc lịch thiết yếu đều bật mặc định.

### 5.2. Phụ thuộc liên phân hệ (Dependencies)

- **RM-015 (Đặt phòng & Email Xác nhận ban đầu):** Hợp nhất mẫu email xác nhận đặt phòng hiện hữu vào hệ thống mẫu email chung để tránh gửi trùng.
- **RM-016 (Thanh toán Trực tuyến & Thu tiền Quầy):** Cung cấp các sự kiện thanh toán online thành công/thất bại, hết hạn thanh toán và xác nhận thu tiền quầy.
- **RM-022 (Hệ thống Thông báo Trang Khách hàng):** Tái sử dụng danh mục 24 loại sự kiện, bộ khóa bản địa hóa song ngữ, Privacy Guard lọc tham số công khai, logic đánh giá 3 mốc nhắc lịch theo múi giờ khách sạn và điểm phát sinh sự kiện thống nhất.

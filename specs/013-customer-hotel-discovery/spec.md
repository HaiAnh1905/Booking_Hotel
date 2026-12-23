# Feature Specification: 3 Trang Cơ Bản Dành Cho Khách Hàng (Customer Discovery Portal)

**Feature Branch**: `013-customer-hotel-discovery`  
**Roadmap Item**: `RM-013`  
**Created**: 2026-11-25  
**Status**: Draft  
**Input**: User description: "RM-013: Thiết kế 3 trang cơ bản dành cho khách hàng bao gồm: trang chủ, trang danh sách khách sạn, trang xem chi tiết khách sạn và các phòng của nó."

## Phạm vi & Giới hạn (Scope & Out-of-Scope)

### Trong phạm vi (In-Scope)
- Trải nghiệm khám phá và tra cứu khách sạn công khai dành cho **Khách hàng / Khách vãng lai** (cả chưa đăng nhập và đã đăng nhập) trên nền tảng **Booking Hotel**, gồm 3 trang cơ bản:
  1. **Trang chủ (Home Page)**: Khu vực giới thiệu thương hiệu Booking Hotel, thanh tìm kiếm nhanh lưu trú (điểm đến/tên khách sạn, ngày nhận–trả phòng, số lượng khách), danh sách khách sạn nổi bật thực tế đang hoạt động và tiện ích nổi bật của nền tảng.
  2. **Trang danh sách khách sạn (Hotel Listing Page)**: Tìm kiếm, lọc đa tiêu chí (từ khóa, thành phố, hạng sao, khoảng giá mỗi đêm, ngày nhận–trả phòng, số khách), sắp xếp và phân trang toàn bộ các khách sạn đang hoạt động trên nền tảng.
  3. **Trang xem chi tiết khách sạn & danh sách phòng (Hotel Detail & Rooms Page)**: Xem đầy đủ hồ sơ khách sạn (hạng sao, địa chỉ, liên hệ, giờ nhận–trả phòng tiêu chuẩn, mô tả, tiện ích, nội quy lưu trú) và danh sách các hạng phòng/phòng khả dụng của khách sạn kèm diện tích, sức chứa, tiện nghi, số phòng trống thực tế và các gói giá đang mở bán theo khoảng ngày khách chọn.

### Ngoài phạm vi (Out-of-Scope)
- **Không bao gồm** luồng đặt phòng & thanh toán trực tuyến hoàn chỉnh (*Booking Checkout*, cổng thanh toán điện tử VNPay/MoMo/Stripe, phát hành mã xác nhận booking) — nút chọn phòng/đặt phòng trên trang chi tiết chỉ đóng vai trò điểm chuyển tiếp hoặc hiển thị tóm tắt lựa chọn cho hạng mục đặt phòng tiếp theo.
- **Không bao gồm** trang quản lý lịch sử đơn đặt phòng cá nhân (*My Bookings*), hủy đơn trực tuyến của khách, viết/xem đánh giá khách hàng sau kỳ nghỉ, ví voucher/khuyến mại cá nhân hay bản đồ tương tác nâng cao.
- **Không bao gồm** chức năng quản trị dữ liệu khách sạn, giá phòng hay buồng phòng (đã thuộc phạm vi các phân hệ Quản trị & Quản lý).

## Clarifications

### Session 2026-11-25

- Q: Trên Trang Chi Tiết Khách Sạn, khu vực danh sách phòng của khách sạn nên trình bày theo mô hình nào? → A: Hiển thị theo **Hạng phòng (Room Type)** kèm diện tích, sức chứa, tiện nghi, số phòng còn trống thực tế và bảng các **Gói giá đang mở bán** đi kèm; không để lộ số phòng vật lý nội bộ ra giao diện công khai.
- Q: Khi khách hàng nhấn nút Chọn phòng / Đặt phòng trên một gói giá khả dụng ở Trang Chi Tiết Khách Sạn, hệ thống nên xử lý như thế nào trong phạm vi RM-013? → A: Mở **Modal/Drawer Tóm tắt lựa chọn lưu trú** (khách sạn, hạng phòng, gói giá, ngày nhận–trả, số đêm, số khách, tổng tiền từ máy chủ; gợi ý Đăng nhập/Đăng ký nếu khách chưa đăng nhập và thông báo bước xác nhận đặt phòng/thanh toán sẽ mở ở hạng mục tiếp theo — không tạo đơn đặt phòng giả).
- Q: Nếu một khách sạn đang hoạt động đã có Hạng phòng (`BasePrice > 0`) nhưng Quản lý chưa bật mở bán Gói giá (`HotelRatePlan`) nào theo RM-011, Trang Danh sách và Trang Chi tiết nên hiển thị giá như thế nào? → A: Ưu tiên hiển thị các **Gói giá đang bật mở bán** theo RM-011; nếu hạng phòng chưa có gói giá mở bán nhưng đã có giá cơ bản (`BasePrice > 0`), tự động hiển thị một phương án **Giá tiêu chuẩn (Standard Base Rate)** tính theo giá cơ bản và vẫn kiểm tra tồn kho phòng trống thực tế; chỉ hiển thị `"Đang cập nhật giá"` khi khách sạn chưa có hạng phòng hoặc chưa có mức giá cơ bản hợp lệ.

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Trang Chủ & Tìm kiếm nhanh Khách sạn (Home Page) (Priority: P1)

Khách hàng truy cập vào trang chủ của nền tảng **Booking Hotel** để tìm kiếm nơi lưu trú phù hợp theo điểm đến (hoặc tên khách sạn), ngày nhận phòng, ngày trả phòng và số lượng khách, đồng thời tham khảo nhanh các khách sạn nổi bật đang hoạt động trên hệ thống trước khi chuyển sang danh sách chi tiết.

**Why this priority**: Trang chủ là điểm chạm đầu tiên của khách hàng với nền tảng, quyết định ấn tượng thương hiệu và dẫn lưu lượng trực tiếp vào hành trình tìm kiếm khách sạn.

**Independent Test**: Có thể kiểm thử độc lập bằng cách truy cập trang chủ ở chế độ khách vãng lai (chưa đăng nhập), nhập điểm đến và ngày nhận–trả phòng trên thanh tìm kiếm rồi nhấn tìm kiếm để xác nhận điều hướng kèm đúng bộ tiêu chí sang trang danh sách khách sạn; đồng thời kiểm tra danh sách khách sạn nổi bật hiển thị đúng dữ liệu thực từ hệ thống (hoặc trạng thái trống khi hệ thống chưa có cơ sở hoạt động).

**Acceptance Scenarios**:

1. **Given** khách hàng (đã đăng nhập hoặc chưa đăng nhập) truy cập trang chủ **Booking Hotel**, **When** trang tải hoàn tất, **Then** giao diện hiển thị đúng nhận diện thương hiệu Khách hàng (Đỏ sẫm `#990000`, Đen `#000000`, tên thương hiệu `Booking Hotel` viết tách rời có dấu cách), thanh tìm kiếm lưu trú với ngày nhận–trả phòng mặc định hợp lệ và khu vực giới thiệu tiện ích nền tảng.
2. **Given** hệ thống có các khách sạn đang ở trạng thái hoạt động, **When** khách hàng xem mục **Khách sạn nổi bật** trên trang chủ, **Then** mỗi thẻ khách sạn hiển thị tên khách sạn, thành phố, hạng sao, mức giá thấp nhất mỗi đêm (nếu có hạng phòng mở bán) và cho phép bấm vào để đi thẳng tới trang chi tiết khách sạn đó.
3. **Given** khách hàng nhập điểm đến/tên khách sạn, chọn ngày nhận phòng, ngày trả phòng và số lượng khách trên thanh tìm kiếm trang chủ, **When** nhấn nút **Tìm kiếm**, **Then** hệ thống chuyển sang trang **Danh sách khách sạn** và tự động áp dụng đúng toàn bộ tiêu chí khách vừa nhập.
4. **Given** hệ thống chưa có khách sạn nào đang hoạt động, **When** khách hàng mở trang chủ, **Then** mục khách sạn nổi bật hiển thị trạng thái trống chuẩn mực (tuyệt đối không hiển thị khách sạn hay phòng giả lập).

---

### User Story 2 - Trang Danh Sách Khách Sạn & Bộ lọc Đa tiêu chí (Hotel Listing Page) (Priority: P1)

Khách hàng muốn duyệt toàn bộ các khách sạn đang hoạt động trên nền tảng, thu hẹp kết quả theo địa điểm/từ khóa, hạng sao, khoảng giá mong muốn, ngày nhận–trả phòng và số lượng khách, sau đó sắp xếp theo giá hoặc hạng sao để dễ dàng so sánh và chọn ra khách sạn phù hợp nhất.

**Why this priority**: Đây là trang khám phá chính giúp khách hàng lọc và so sánh các lựa chọn khách sạn thực tế trên toàn hệ thống.

**Independent Test**: Có thể kiểm thử độc lập bằng cách mở trực tiếp trang danh sách khách sạn (có hoặc không có tham số tìm kiếm từ trang chủ), thử kết hợp các bộ lọc thành phố, hạng sao, khoảng giá, ngày lưu trú, số khách và sắp xếp giá tăng/giảm, xác nhận danh sách cập nhật chính xác và chỉ hiển thị khách sạn đang hoạt động.

**Acceptance Scenarios**:

1. **Given** hệ thống có nhiều khách sạn ở các trạng thái khác nhau (đang hoạt động, tạm ngưng, bảo trì, đã đóng), **When** khách hàng mở trang **Danh sách khách sạn**, **Then** hệ thống chỉ hiển thị các khách sạn đang ở trạng thái **Hoạt động**, kèm số lượng kết quả tìm thấy và điều khiển phân trang rõ ràng.
2. **Given** khách hàng đang xem danh sách khách sạn, **When** nhập từ khóa (tên khách sạn, địa chỉ hoặc thành phố), chọn lọc theo Thành phố, Hạng sao (1–5 sao), Khoảng giá mỗi đêm, Ngày nhận–trả phòng và Số lượng khách, **Then** danh sách cập nhật khớp chính xác mọi điều kiện lọc và giữ nguyên các bộ lọc đó trên đường dẫn để có thể chia sẻ hoặc tải lại trang không bị mất tiêu chí.
3. **Given** khách hàng đang xem kết quả tìm kiếm, **When** thay đổi tiêu chí sắp xếp (Mặc định, Giá thấp đến cao, Giá cao đến thấp, Hạng sao cao nhất), **Then** thứ tự thẻ khách sạn được cập nhật tương ứng chính xác.
4. **Given** mỗi thẻ khách sạn trong danh sách, **When** khách hàng quan sát thẻ, **Then** thẻ hiển thị rõ: tên khách sạn, hạng sao, thành phố & địa chỉ ngắn, tổng số hạng phòng/phòng khả dụng (khi đã chọn ngày), mức giá khởi điểm thấp nhất/đêm theo ngày chọn (hoặc giá cơ bản thấp nhất) và nút **Xem chi tiết & Phòng**.
5. **Given** khách hàng bấm vào một thẻ khách sạn khi đang có sẵn ngày nhận–trả phòng và số khách, **When** chuyển sang trang chi tiết khách sạn, **Then** ngày nhận–trả phòng và số khách đang chọn được truyền liền mạch sang trang chi tiết.
6. **Given** không có khách sạn nào khớp với bộ lọc hiện tại, **When** tìm kiếm hoàn tất, **Then** trang hiển thị trạng thái trống chuẩn mực kèm nút **Đặt lại bộ lọc**.

---

### User Story 3 - Trang Chi Tiết Khách Sạn & Danh Sách Hạng Phòng / Gói Giá (Hotel Detail & Rooms Page) (Priority: P1)

Khi khách hàng quan tâm đến một khách sạn cụ thể, họ mở trang chi tiết để đọc đầy đủ thông tin tổng quan về khách sạn (vị trí, hạng sao, giờ nhận/trả phòng, tiện ích, nội quy) và xem toàn bộ danh sách các hạng phòng của khách sạn đó, kèm số phòng còn trống thực tế, tiện nghi từng phòng và các gói giá đang mở bán tương ứng với ngày nhận–trả phòng khách lựa chọn.

**Why this priority**: Trang chi tiết khách sạn và danh sách phòng là bước quyết định trực tiếp việc khách hàng lựa chọn hạng phòng và gói giá phù hợp.

**Independent Test**: Có thể kiểm thử độc lập bằng cách mở trang chi tiết của một khách sạn đang hoạt động có nhiều hạng phòng và nhiều gói giá, thay đổi ngày nhận–trả phòng và số khách ngay trên trang, xác nhận thông tin khách sạn hiển thị đầy đủ, số phòng trống loại trừ đúng các phòng đang bận/bảo trì/ngưng khai thác, và giá từng gói phản ánh đúng giá hiệu lực theo ngày (bao gồm ghi đè giá và điều kiện hạn chế ngày nhận/trả nếu có).

**Acceptance Scenarios**:

1. **Given** khách hàng mở trang chi tiết của một khách sạn đang hoạt động, **When** trang tải xong, **Then** hệ thống hiển thị đầy đủ thông tin công khai của khách sạn: tên khách sạn, hạng sao, địa chỉ đầy đủ, thành phố, số điện thoại & email liên hệ, khung giờ nhận phòng – trả phòng tiêu chuẩn, mô tả giới thiệu, danh sách tiện ích và nội quy lưu trú (nếu khách sạn đã cấu hình).
2. **Given** khách hàng đang ở trang chi tiết khách sạn, **When** xem khu vực **Danh sách hạng phòng & Phòng**, **Then** mỗi hạng phòng hiển thị rõ: tên hạng phòng, mô tả, diện tích (`m²`), sức chứa tiêu chuẩn & tối đa (số khách), danh sách tiện nghi phòng, số lượng phòng trống khả dụng cho khoảng ngày đang chọn và danh sách các gói giá đang mở bán của hạng phòng đó.
3. **Given** một hạng phòng có nhiều gói giá đang mở bán (ví dụ: Tiêu chuẩn, Kèm ăn sáng, Không hoàn hủy), **When** khách hàng chọn khoảng ngày nhận–trả phòng và số lượng khách, **Then** từng gói giá hiển thị rõ tên gói, chính sách bữa sáng, chính sách hoàn hủy, đơn giá trung bình/đêm và tổng tiền dự kiến cho số đêm đã chọn tính chính xác từ bảng giá hiệu lực của máy chủ (đã áp dụng ghi đè giá theo ngày nếu có).
4. **Given** một hạng phòng đã hết phòng trống trong khoảng ngày khách chọn (tất cả phòng vật lý đã được đặt hoặc đang bảo trì/ngưng khai thác), hoặc gói giá bị khóa nhận phòng (`CTA`) / khóa trả phòng (`CTD`) đúng vào ngày khách chọn, **When** khách hàng xem danh sách phòng, **Then** hạng phòng/gói giá đó hiển thị rõ trạng thái **Hết phòng / Không khả dụng cho ngày đã chọn** kèm lý do dễ hiểu để khách điều chỉnh ngày hoặc chọn hạng phòng khác.
5. **Given** khách hàng nhấn nút **Chọn phòng** trên một gói giá khả dụng, **When** hộp thoại/ngăn kéo tóm tắt mở ra, **Then** hiển thị đầy đủ thông tin lựa chọn lưu trú (khách sạn, hạng phòng, gói giá, ngày nhận–trả, số đêm, số khách, tổng tiền từ máy chủ), nút gợi ý **Đăng nhập / Đăng ký** nếu khách chưa đăng nhập và thông báo rõ bước xác nhận đặt phòng sẽ mở ở hạng mục tiếp theo (không phát sinh đơn giả).
6. **Given** khách hàng thay đổi ngày nhận phòng, ngày trả phòng hoặc số khách ngay trên thanh chọn lưu trú của trang chi tiết, **When** nhấn cập nhật, **Then** danh sách hạng phòng, số phòng trống và giá các gói giá được tính toán lại tức thời theo kỳ lưu trú mới mà không phải quay lại trang danh sách.
7. **Given** khách hàng truy cập đường dẫn của một khách sạn không tồn tại hoặc đang tạm ngưng/đóng cửa, **When** trang tải, **Then** hệ thống hiển thị trạng thái không tìm thấy / khách sạn hiện không khả dụng kèm nút quay lại **Danh sách khách sạn**.

---

### Edge Cases

- **Khoảng ngày lưu trú không hợp lệ**: Khách chọn ngày nhận phòng trong quá khứ hoặc ngày trả phòng nhỏ hơn/bằng ngày nhận phòng → hệ thống chặn tìm kiếm, hiển thị thông báo lỗi song ngữ rõ ràng và giữ nguyên kết quả hợp lệ trước đó.
- **Số khách vượt quá sức chứa tối đa của hạng phòng**: Khi khách tìm kiếm cho nhóm đông người (ví dụ 5 khách), các hạng phòng có sức chứa tối đa nhỏ hơn số khách sẽ được đánh dấu rõ không đủ sức chứa (hoặc lọc bỏ tùy lựa chọn) để tránh gây nhầm lẫn.
- **Khách sạn đang hoạt động nhưng chưa thiết lập hạng phòng hoặc chưa bật gói giá riêng**: Nếu hạng phòng đã có giá cơ bản hợp lệ (`BasePrice > 0`) nhưng chưa bật gói giá mở bán nào theo RM-011, máy chủ tự động cung cấp phương án **Giá tiêu chuẩn (Standard Base Rate)** tính từ `BasePrice` kèm kiểm tra phòng trống thực tế. Chỉ khi khách sạn chưa có hạng phòng nào hoặc chưa có giá cơ bản hợp lệ thì trang danh sách mới hiển thị nhãn `"Đang cập nhật giá"` (tuyệt đối không hiện `0 ₫`), và trang chi tiết hiển thị trạng thái trống chuẩn mực ở khu vực danh sách phòng.
- **Phòng đang bảo trì / đóng phòng khẩn cấp / đã được đặt kín**: Khi tính số phòng trống khả dụng theo khoảng ngày $[T_{\text{nhận}}, T_{\text{trả}})$, hệ thống phải loại trừ các phòng ngừng kích hoạt, đang bảo trì/ngưng khai thác, có lịch đóng phòng trùng ngày và các phòng đã có đơn đặt phòng đang hiệu lực trùng ngày.
- **Khách sạn bị tạm ngưng trong lúc khách đang xem**: Nếu khách truy cập lại hoặc tải lại trang chi tiết của khách sạn vừa bị tạm ngưng/đóng cửa, hệ thống không hiển thị phòng mở bán và thông báo khách sạn tạm ngưng phục vụ.
- **Rò rỉ dữ liệu nội bộ (Public Security)**: Toàn bộ dữ liệu trả về cho 3 trang khách hàng chỉ gồm thông tin công khai phục vụ tra cứu; tuyệt đối không để lộ thông tin nội bộ như danh sách nhân sự, mã tài khoản quản lý, ghi chú nội bộ khách lưu trú, thông tin khách hàng khác hay nhật ký thay đổi giá.

---

## Requirements *(mandatory)*

### Functional Requirements

#### A. Chuẩn chung, Trải nghiệm Khách hàng & An toàn dữ liệu
- **FR-001**: Cả 3 trang dành cho khách hàng (Trang chủ, Danh sách khách sạn, Chi tiết khách sạn & Phòng) PHẢI cho phép truy cập công khai đối với cả **khách vãng lai (chưa đăng nhập)** và **người dùng đã đăng nhập**.
- **FR-002**: Giao diện cả 3 trang PHẢI tuân thủ Concept Khách hàng theo Hiến pháp dự án (màu chủ đạo Đỏ sẫm `#990000`, Đen `#000000`, nền sáng sạch sẽ, tên thương hiệu `Booking Hotel` luôn viết tách rời có dấu cách), hỗ trợ hiển thị responsive tốt trên desktop, tablet và thiết bị di động.
- **FR-003**: Toàn bộ nhãn, nút tác vụ, bộ lọc, chính sách phòng, trạng thái và thông báo trên cả 3 trang PHẢI đồng bộ song ngữ Việt – Anh (Zero Fixed Text) và hiển thị 100% dữ liệu thực từ hệ thống (Zero Mock Data), kèm trạng thái đang tải (*loading*) và trạng thái trống chuẩn mực (*empty state*).
- **FR-004**: Dữ liệu hiển thị trên 3 trang khách hàng PHẢI chỉ bao gồm các khách sạn đang ở trạng thái **Hoạt động** và tuyệt đối không làm lộ dữ liệu nội bộ (nhân sự, số phòng vật lý nội bộ, booking của người khác, ghi chú nội bộ hay nhật ký giá).

#### B. Trang Chủ (Home Page)
- **FR-005**: Trang chủ PHẢI cung cấp thanh tìm kiếm lưu trú gồm: Điểm đến / Tên khách sạn *(đã được chuẩn hóa thành trường **bắt buộc** khi nhấn Tìm kiếm theo `014 FR-004`)*, Ngày nhận phòng, Ngày trả phòng (mặc định hợp lệ từ hôm nay/ngày mai, bắt buộc ngày trả sau ngày nhận) và Số lượng khách; khi nhấn Tìm kiếm, hệ thống điều hướng sang trang Danh sách khách sạn kèm đầy đủ tiêu chí đã chọn.
- **FR-006**: Trang chủ PHẢI hiển thị khu vực **Khách sạn nổi bật** lấy từ các khách sạn đang hoạt động thực tế trong hệ thống (tối đa 6 cơ sở tiêu biểu), mỗi thẻ gồm tên khách sạn, thành phố, hạng sao, mức giá tham khảo thấp nhất/đêm (nếu có) và liên kết đi thẳng tới trang Chi tiết khách sạn; kèm nút **Xem tất cả khách sạn** đi tới trang Danh sách khách sạn.
- **FR-007**: Trang chủ PHẢI hiển thị khu vực giới thiệu giá trị & tiện ích nổi bật của nền tảng **Booking Hotel** với đầy đủ bản địa hóa song ngữ.

#### C. Trang Danh Sách Khách Sạn (Hotel Listing Page)
- **FR-008**: Trang danh sách khách sạn PHẢI hiển thị danh sách có phân trang tất cả khách sạn đang hoạt động trên toàn nền tảng. *(Lưu ý: Cơ chế đồng bộ tiêu chí tìm kiếm qua query URL ban đầu đã được **thay thế bởi Spec 014 (`FR-010`, `FR-011`, `FR-012`)** — tiêu chí tìm kiếm được bảo toàn trong phiên của Trang danh sách khách sạn khi `F5` và tự động xóa sạch khi rời trang, không giữ bám trên URL.)*
- **FR-009**: Trang danh sách khách sạn PHẢI hỗ trợ bộ lọc đa tiêu chí gồm: từ khóa tìm kiếm (tên khách sạn, địa chỉ, thành phố), lọc theo Thành phố (danh sách thành phố sinh động từ các khách sạn thực tế), lọc theo Hạng sao (1–5 sao), lọc theo khoảng giá mỗi đêm (tối thiểu – tối đa), ngày nhận–trả phòng và số lượng khách.
- **FR-010**: Trang danh sách khách sạn PHẢI hỗ trợ sắp xếp kết quả theo ít nhất 4 tiêu chí: Mặc định (nổi bật/mới nhất), Giá từ thấp đến cao, Giá từ cao đến thấp, và Hạng sao cao nhất; đồng thời có nút **Đặt lại bộ lọc**.
- **FR-011**: Mỗi thẻ khách sạn trên trang danh sách PHẢI hiển thị: tên khách sạn, hạng sao, thành phố và địa chỉ, mô tả tóm tắt (nếu có), số lượng hạng phòng / phòng khả dụng tương ứng tiêu chí tìm kiếm, mức giá thấp nhất/đêm được tính toán tại máy chủ (ưu tiên từ các gói giá đang mở bán theo RM-011; nếu chưa bật gói giá nào nhưng đã có hạng phòng với `BasePrice > 0` thì dùng mức giá cơ bản thấp nhất; chỉ hiển thị nhãn `"Đang cập nhật giá"` khi chưa có hạng phòng hoặc giá cơ bản hợp lệ) và nút đi tới trang **Chi tiết khách sạn** giữ nguyên ngày nhận–trả phòng và số khách.

#### D. Trang Xem Chi Tiết Khách Sạn & Danh Sách Phòng (Hotel Detail & Rooms Page)
- **FR-012**: Trang chi tiết khách sạn PHẢI hiển thị đầy đủ thông tin công khai của cơ sở: tên khách sạn, hạng sao, địa chỉ, thành phố, số điện thoại & email liên hệ, giờ nhận phòng & trả phòng tiêu chuẩn, mô tả chi tiết, danh sách tiện ích của khách sạn và nội quy lưu trú (nếu có), kèm đường dẫn điều hướng quay lại Trang chủ / Danh sách khách sạn.
- **FR-013**: Trang chi tiết khách sạn PHẢI tích hợp thanh chọn tiêu chí lưu trú (Ngày nhận phòng, Ngày trả phòng, Số lượng khách) ngay phía trên khu vực danh sách phòng để khách hàng có thể thay đổi ngày/số khách và cập nhật lại tình trạng phòng trống cùng bảng giá tức thời.
- **FR-014**: Khu vực danh sách phòng PHẢI trình bày theo mô hình **Hạng phòng (Room Types)** của khách sạn với đầy đủ thông số: tên hạng phòng, mô tả, diện tích (`m²`), sức chứa tiêu chuẩn & tối đa, danh sách tiện nghi phòng và tổng số lượng phòng trống khả dụng thực tế (ví dụ: "Còn 3 phòng") cho khoảng ngày đã chọn; tuyệt đối không hiển thị hoặc trả về danh sách số phòng vật lý nội bộ (như P.201, P.202) ra giao diện công khai.
- **FR-015**: Máy chủ PHẢI tính toán số lượng phòng trống thực tế của từng hạng phòng theo khoảng ngày $[T_{\text{nhận}}, T_{\text{trả}})$ bằng cách chỉ tính các phòng vật lý đang kích hoạt, đang ở trạng thái vận hành sẵn sàng, không bị chặn, không trùng lịch ngừng khai thác và trừ đi số phòng đã có đơn đặt phòng đang hiệu lực giao cắt khoảng ngày đó — **bao gồm cả các đơn `CheckedIn` đang quá hạn trả phòng (*overstay*, `CheckOutDate <= Today`) vẫn đang chiếm phòng ngày hôm nay cho tới khi hoàn tất Check-out thực tế** (đồng bộ `020`). Ngoài ra, mô hình bán phòng nối tiếp theo ngày dựa trên ràng buộc cấu hình khách sạn `StandardCheckInTime - StandardCheckOutTime >= TurnoverBufferMinutes` (đồng bộ `018`).
- **FR-015a (Múi giờ mốc "Hôm nay")**: Khi tìm kiếm đa khách sạn (`/hotels`), mốc `Today` dùng múi giờ mặc định nền tảng (`Asia/Ho_Chi_Minh`, UTC+7); khi xem chi tiết một khách sạn cụ thể (`/hotels/:id`) và đặt phòng (`015`), mốc `Today` PHẢI xác định theo múi giờ riêng của khách sạn đó (`Hotel.TimeZoneId`).
- **FR-016**: Bên dưới mỗi hạng phòng, hệ thống PHẢI ưu tiên hiển thị danh sách các **Gói giá đang bật mở bán** của khách sạn cho hạng phòng đó (chính sách ăn sáng, chính sách hoàn hủy, đơn giá trung bình/đêm và tổng tiền cho toàn kỳ lưu trú) được tính toán hoàn toàn tại máy chủ theo giá cơ bản và các ghi đè giá theo ngày đang có hiệu lực; trường hợp hạng phòng chưa bật gói giá nào theo RM-011 nhưng đã có `BasePrice > 0`, hệ thống PHẢI tự động trả về một phương án **Giá tiêu chuẩn (Standard Base Rate)** tính từ `BasePrice` (nhân với số đêm và vẫn kiểm tra tồn kho phòng trống thực tế).
- **FR-017**: Hệ thống PHẢI kiểm tra điều kiện hạn chế ngày nhận phòng (`CTA`) và ngày trả phòng (`CTD`) cho từng gói giá theo khoảng ngày khách chọn; nếu vi phạm hạn chế hoặc hạng phòng hết phòng trống hoặc sức chứa không đáp ứng số khách, giao diện PHẢI hiển thị rõ nhãn trạng thái không khả dụng kèm lý do tương ứng và vô hiệu hóa thao tác chọn phòng.
- **FR-018**: Mỗi gói giá khả dụng PHẢI hiển thị nút **Chọn phòng**; khi khách hàng nhấn nút này, hệ thống PHẢI mở **Modal hoặc Drawer Tóm tắt lựa chọn lưu trú** hiển thị rõ tên khách sạn, tên hạng phòng, tên gói giá (kèm chính sách ăn sáng & hoàn hủy), ngày nhận–trả phòng, số đêm, số lượng khách và tổng tiền dự kiến tính từ máy chủ; nếu khách chưa đăng nhập, hiển thị gợi ý nút **Đăng nhập / Đăng ký** kèm thông báo minh bạch rằng bước xác nhận đặt phòng & thanh toán sẽ được mở ở hạng mục tiếp theo (tuyệt đối không tạo đơn đặt phòng giả).
- **FR-019**: Nếu khách sạn không tồn tại hoặc không ở trạng thái **Hoạt động**, trang chi tiết PHẢI hiển thị thông báo rõ ràng và nút quay về Danh sách khách sạn thay vì hiển thị trang lỗi kỹ thuật.
- **FR-020**: Thanh điều hướng trên cùng của cổng Khách hàng PHẢI có liên kết rõ ràng tới **Trang chủ** và **Danh sách khách sạn** để khách hàng di chuyển thuận tiện giữa các trang.

### Key Entities *(include if feature involves data)*

- **Khách sạn công khai (Public Hotel)**: Thông tin công khai của cơ sở khách sạn đang hoạt động trên nền tảng; gồm mã định danh, tên, mã cơ sở, hạng sao, địa chỉ, thành phố, SĐT/email liên hệ, giờ nhận–trả phòng tiêu chuẩn, mô tả, tiện ích, nội quy lưu trú và mức giá khởi điểm thấp nhất/đêm.
- **Hạng phòng công khai (Public Room Type)**: Nhóm phòng thuộc một khách sạn; gồm tên hạng phòng, mô tả, diện tích (`m²`), sức chứa tiêu chuẩn & tối đa, danh sách tiện nghi, tổng số phòng vật lý hoạt động và số phòng trống thực tế trong khoảng ngày chọn.
- **Gói giá mở bán theo kỳ lưu trú (Public Rate Plan Quote)**: Phương án giá đang mở bán cho một hạng phòng trong khoảng ngày $[T_{\text{nhận}}, T_{\text{trả}})$; gồm tên gói, mã gói, chính sách bữa sáng, chính sách hoàn hủy, đơn giá trung bình/đêm, tổng tiền kỳ lưu trú, trạng thái khả dụng và cờ cảnh báo nếu vướng hạn chế `CTA`/`CTD`.
- **Tiêu chí tìm kiếm lưu trú (Stay Search Criteria)**: Bộ tham số tìm kiếm của khách gồm từ khóa/điểm đến, thành phố, hạng sao, khoảng giá, ngày nhận phòng, ngày trả phòng và số lượng khách.

---

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Khách hàng vãng lai có thể đi từ Trang chủ $\rightarrow$ tìm kiếm & lọc trên Danh sách khách sạn $\rightarrow$ mở Trang chi tiết xem đầy đủ hạng phòng và giá mở bán trong **dưới 60 giây** và tối đa **3 bước tương tác**.
- **SC-002**: **100%** khách sạn hiển thị trên Trang chủ và Danh sách khách sạn đều là cơ sở đang ở trạng thái **Hoạt động** trong CSDL thực (0% khách sạn tạm ngưng/đóng cửa bị hiển thị, 0% dữ liệu giả lập).
- **SC-003**: **100%** giá hiển thị theo đêm và tổng tiền kỳ lưu trú trên Trang danh sách và Trang chi tiết khớp tuyệt đối với bảng giá cơ bản, gói giá mở bán và ghi đè giá theo ngày đã cấu hình ở RM-011; **100%** điều kiện hết phòng và hạn chế `CTA`/`CTD` được phản ánh chính xác.
- **SC-004**: Khách hàng thay đổi ngày nhận–trả phòng hoặc bộ lọc trên Trang danh sách / Trang chi tiết nhìn thấy kết quả cập nhật trong vòng **2 giây** và giữ nguyên tiêu chí khi tải lại trang.
- **SC-005**: **100%** nhãn, tiện ích, chính sách hoàn hủy, trạng thái phòng và thông báo trên cả 3 trang hỗ trợ đầy đủ song ngữ Việt – Anh và tuân thủ hoàn toàn hệ màu Khách hàng (`#990000` / `#000000`) cùng tên thương hiệu `Booking Hotel` có dấu cách.
- **SC-006**: **0** trường hợp rò rỉ dữ liệu nội bộ (thông tin nhân viên, số phòng vật lý nội bộ, ghi chú nội bộ, thông tin khách hàng khác, nhật ký giá) trong toàn bộ dữ liệu trả về cho 3 trang công khai.

---

## Assumptions

- **Hiển thị xuyên chuỗi khách sạn (Marketplace / Multi-Tenant Public Discovery)**: Nền tảng Booking Hotel là sàn đặt phòng đa đối tác (multi-tenant), do đó 3 trang công khai dành cho khách hàng tổng hợp và hiển thị tất cả các khách sạn đang hoạt động từ mọi chuỗi khách sạn (Tenant) đang hoạt động trên nền tảng (tự động loại trừ các cơ sở tạm ngưng/đóng cửa hoặc thuộc Tenant không hoạt động).
- **Hình ảnh khách sạn & hạng phòng**: Cơ sở dữ liệu hiện tại của thực thể `Hotel` và `RoomType` chưa có bảng thư viện ảnh riêng; trong phạm vi RM-013, giao diện hiển thị khu vực hình ảnh đại diện bằng ảnh cấu hình (nếu có) hoặc khung trình bày kiến trúc/thương hiệu tinh tế theo concept Đỏ sẫm – Đen mà không bị vỡ ảnh hay dùng dữ liệu mô phỏng sai sự thật.
- **Tính giá mặc định khi khách chưa chọn ngày**: Nếu khách mở trực tiếp Danh sách khách sạn hoặc Chi tiết khách sạn mà chưa chọn ngày nhận–trả phòng, hệ thống tự động lấy mặc định **1 đêm (từ hôm nay đến ngày mai)** để tính toán tình trạng phòng trống và giá hiệu lực thực tế.
- **Điểm kết nối đặt phòng tiếp theo**: Khi khách bấm nút **Chọn phòng** trên một gói giá khả dụng ở trang chi tiết, hệ thống mở khung tóm tắt lựa chọn lưu trú (khách sạn, hạng phòng, gói giá, số đêm, tổng tiền dự kiến) và thông báo bước xác nhận đặt phòng sẽ được hoàn thiện ở hạng mục Checkout/Booking kế tiếp (không tạo booking giả).

# Feature Specification: Thiết Kế Lại Trang Chủ Khách Hàng (RM-044)

**Feature Branch**: `044-customer-homepage-redesign`

**Created**: 2026-12-23

**Status**: Implemented (Verified 2026-12-23 — `Q1: B`, `Q2: A`, `Q3: A`)

**Roadmap ID**: `RM-044`

**Input**: User description: "/speckit.specify RM-044 — Thiết kế lại trang chủ"

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Khách Truy Cập Tìm Kiếm Khách Sạn Nhanh Chóng Ngay Khi Mở Trang Chủ (Priority: P1)

Là **Khách hàng hoặc Khách vãng lai** truy cập trang chủ **Booking Hotel** trên máy tính hoặc điện thoại, tôi muốn ấn tượng đầu tiên thật sang trọng, rõ ràng và đáng tin cậy theo nhận diện thương hiệu **Booking Hotel** (Đỏ sẫm, Đen, Trắng), đồng thời thấy ngay thanh tìm kiếm khách sạn 3 ô liền mạch (Địa điểm, Khoảng ngày nhận – trả phòng, Khách & Phòng) cùng số liệu thật về hệ thống khách sạn đang hoạt động để bắt đầu tìm kiếm chỗ ở chỉ trong vài giây.

**Why this priority**: Khu vực đầu trang (Hero & Thanh tìm kiếm) là điểm chạm đầu tiên quyết định tỷ lệ giữ chân và chuyển đổi sang trang danh sách khách sạn.

**Independent Test**: Mở trang chủ trên cả màn hình máy tính và điện thoại → nhìn thấy ngay nhận diện **Booking Hotel**, tiêu đề rõ ràng, số liệu tổng quan thật từ hệ thống, và thực hiện tìm kiếm khách sạn chuyển thẳng sang trang Danh sách khách sạn với đầy đủ điều kiện đã chọn.

**Acceptance Scenarios**:

1. **Given** người dùng mở trang chủ trên máy tính hoặc điện thoại, **When** trang hoàn tất hiển thị, **Then** phần đầu trang hiển thị rõ ràng tên thương hiệu **Booking Hotel** (tách chữ), thông điệp chính, số liệu thực tế về khách sạn/điểm đến (nếu hệ thống có dữ liệu), và thanh tìm kiếm hợp nhất dễ thao tác không bị tràn khung.
2. **Given** người dùng chọn điểm đến, ngày nhận – trả phòng và số khách/phòng trên thanh tìm kiếm trang chủ, **When** người dùng nhấn Tìm khách sạn, **Then** hệ thống chuyển sang trang Danh sách khách sạn với đúng bộ tiêu chí vừa nhập và bảo toàn phiên tìm kiếm.
3. **Given** hệ thống chưa có khách sạn nào hoạt động, **When** người dùng mở trang chủ, **Then** khu vực thống kê không hiển thị số liệu giả lập và khối danh sách hiển thị trạng thái trống chuẩn mực, minh bạch.

---

### User Story 2 - Khám Phá Điểm Đến Phổ Biến & Khách Sạn Nổi Bật Với Dữ Liệu Thật (Priority: P1)

Là **Khách hàng** chưa có kế hoạch cụ thể hoặc đang tìm cảm hứng du lịch, tôi muốn xem nhanh các **điểm đến đang có khách sạn hoạt động thật** (kèm số lượng khách sạn thực tế) và **các khách sạn nổi bật** hiển thị đầy đủ thông tin thiết yếu (ảnh sắc nét, hạng sao, điểm đánh giá thật, số phòng còn trống, giá mở bán thấp nhất thực tế, nút lưu vào Danh sách yêu thích) để so sánh nhanh và mở ngay trang Chi tiết khách sạn hoặc lọc theo điểm đến chỉ với một lần chạm.

**Why this priority**: Rút ngắn hành trình khám phá từ trang chủ tới trang chi tiết khách sạn, đồng thời đảm bảo trải nghiệm thẻ khách sạn trên trang chủ đồng nhất với các màn hình đã nâng cấp của hệ thống.

**Independent Test**: Mở trang chủ khi hệ thống có sẵn khách sạn ở nhiều tỉnh/thành → nhấn vào một điểm đến để sang trang Danh sách khách sạn đã lọc sẵn thành phố đó; nhấn vào biểu tượng trái tim trên một thẻ khách sạn để lưu/bỏ lưu Yêu thích; nhấn vào thẻ khách sạn để mở Chi tiết khách sạn kèm đúng giá mở bán thực tế.

**Acceptance Scenarios**:

1. **Given** hệ thống có các khách sạn đang hoạt động tại nhiều thành phố khác nhau, **When** người dùng xem khối Điểm đến phổ biến trên trang chủ, **Then** mỗi điểm đến hiển thị đúng tên thành phố và số lượng khách sạn thực tế đang mở bán; bấm vào điểm đến chuyển sang trang Danh sách khách sạn đã lọc đúng thành phố đó.
2. **Given** khách sạn nổi bật có ảnh, đánh giá đã xác thực và gói giá đang mở bán, **When** người dùng xem thẻ khách sạn trên trang chủ, **Then** thẻ hiển thị rõ ảnh đại diện, tên khách sạn, địa điểm, hạng sao, điểm đánh giá trung bình & số lượt đánh giá thật (nếu có), tình trạng còn phòng, giá mở bán thấp nhất thực tế (hoặc nhãn đang cập nhật giá nếu chưa có gói giá mở bán) và nút lưu Yêu thích hoạt động tức thì.
3. **Given** người dùng nhấn lưu/bỏ lưu Yêu thích ngay trên thẻ khách sạn ở trang chủ, **When** thao tác hoàn tất, **Then** trạng thái trái tim và số lượng trên lối tắt Yêu thích ở thanh tiêu đề cập nhật đồng bộ mà không vô tình mở trang chi tiết khách sạn.
4. **Given** khối Khách sạn nổi bật hiển thị thanh tab lọc nhanh ("Tất cả" và các thành phố đang có khách sạn hoạt động), **When** người dùng chọn một thành phố ngay trên trang chủ, **Then** danh sách khách sạn nổi bật cập nhật ngay sang các khách sạn thực tế của thành phố đó (ưu tiên điểm đánh giá cao & còn phòng); trên điện thoại các thẻ hiển thị dạng dải trượt ngang mượt giúp duyệt nhanh mà không phải kéo dọc quá dài.

---

### User Story 3 - Săn & Nhận Ưu Đãi Nền Tảng Trực Tiếp Từ Trang Chủ (Priority: P2)

Là **Khách hàng**, tôi muốn nhìn thấy ngay các chương trình ưu đãi toàn nền tảng đang mở trên trang chủ với thiết kế trực quan, dễ đọc mức giảm và thời hạn áp dụng, đồng thời bấm **Nhận ưu đãi** ngay tại trang chủ (hoặc xem toàn bộ trang Ưu đãi) để lưu vào Ví ưu đãi cá nhân và sử dụng khi đặt phòng.

**Why this priority**: Tăng động lực đăng nhập và đặt phòng trực tiếp nhờ các ưu đãi nền tảng nổi bật ngay trên màn hình chính.

**Independent Test**: Khi nền tảng có ưu đãi công khai đang hiệu lực, mở trang chủ → thấy khối Ưu đãi nền tảng hiển thị đúng mức giảm, mã và thời hạn; khách đã đăng nhập bấm "Nhận ưu đãi" thấy trạng thái đổi sang "Đã nhận" ngay lập tức; khách chưa đăng nhập được dẫn tới Đăng nhập và quay lại trang Ưu đãi.

**Acceptance Scenarios**:

1. **Given** nền tảng có ít nhất một ưu đãi toàn nền tảng đang hoạt động, **When** người dùng xem trang chủ, **Then** khối Ưu đãi nổi bật hiển thị rõ mức giảm giá, mã ưu đãi, mức giảm tối đa (nếu có), thời gian hiệu lực và nút "Nhận ưu đãi" hoặc nhãn "Đã nhận".
2. **Given** nền tảng hiện không có ưu đãi nào đang hoạt động, **When** người dùng mở trang chủ, **Then** khối Ưu đãi nền tảng tự động ẩn gọn gàng, không hiển thị thẻ mẫu hay nội dung giả lập.
3. **Given** người dùng đang xem trên điện thoại, **When** có nhiều ưu đãi nổi bật, **Then** các thẻ ưu đãi hiển thị gọn mắt, dễ đọc và dễ cuộn/chạm mà không bị vỡ chữ hay kéo dài trang quá mức.

---

### User Story 4 - Trải Nghiệm Tối Ưu Trên Điện Thoại, Trạng Thái Tải Mượt Mà & Song Ngữ Hoàn Chỉnh (Priority: P2)

Là **Người dùng trên điện thoại và máy tính** sử dụng tiếng Việt hoặc tiếng Anh, tôi muốn toàn bộ trang chủ tải mượt mà với khung chờ nội dung (skeleton) tự nhiên, không bị giật bố cục, không dính màu chữ lệch chủ đề (như chữ tím khó đọc), chữ và nút dễ chạm trên màn hình nhỏ, và chuyển đổi ngôn ngữ Việt – Anh tức thì 100% không sót chữ cứng.

**Why this priority**: Đảm bảo chuẩn thẩm mỹ đồng nhất trên toàn cổng khách hàng và khắc phục hoàn toàn các lỗi hiển thị trên thiết bị di động.

**Independent Test**: Mở trang chủ ở cả kích thước máy tính và điện thoại (`360px`–`430px`), thử tốc độ mạng chậm để quan sát trạng thái tải và chuyển đổi ngôn ngữ VI ↔ EN → không tràn ngang, không lệch màu chữ, không sót văn bản chưa dịch, và không xuất hiện dữ liệu giả.

**Acceptance Scenarios**:

1. **Given** trang chủ đang tải dữ liệu khách sạn từ hệ thống, **When** dữ liệu chưa trả về xong, **Then** giao diện hiển thị khung chờ mô phỏng bố cục thẻ (skeleton loading) mượt mà thay vì khoảng trắng trống hoặc vòng xoay đơn điệu.
2. **Given** quá trình tải dữ liệu trang chủ gặp sự cố kết nối, **When** lỗi xảy ra, **Then** giao diện hiển thị thông báo lỗi thân thiện kèm nút "Thử lại" cho phép người dùng tải lại dữ liệu ngay.
3. **Given** người dùng chuyển ngôn ngữ giữa Tiếng Việt và Tiếng Anh, **When** ngôn ngữ thay đổi, **Then** toàn bộ tiêu đề, nhãn, nút hành động, định dạng ngày và thông báo trên trang chủ cập nhật đúng theo ngôn ngữ đã chọn.

---

### Edge Cases

- **Hệ thống có ít khách sạn hoặc chỉ có 1 thành phố**: Khối Điểm đến phổ biến chỉ hiển thị các thành phố thực sự có khách sạn hoạt động; nếu không có điểm đến nào thì ẩn gọn khối điểm đến thay vì hiển thị danh sách thành phố giả.
- **Khách sạn chưa có ảnh đại diện hoặc chưa có đánh giá hoặc chưa cấu hình giá mở bán**: Thẻ khách sạn hiển thị ảnh thay thế theo chuẩn thương hiệu, ẩn khối điểm đánh giá nếu chưa có lượt đánh giá nào (không hiện `0.0/5` gây hiểu nhầm), và hiển thị trạng thái *"Đang cập nhật giá"* rõ ràng.
- **Người dùng bấm nhận ưu đãi khi là tài khoản nhân sự/quản trị**: Hệ thống từ chối nhẹ nhàng bằng thông báo rõ ràng theo đúng phân quyền khách hàng, không làm lỗi trang.
- **Màn hình điện thoại nhỏ (`320px`–`390px`)**: Không xuất hiện thanh cuộn ngang toàn trang; hình ảnh, badge trạng thái, giá tiền và nút bấm không bị chồng đè hay ngắt dòng kỳ cục.
- **Khách sạn hết phòng cho khoảng ngày mặc định**: Thẻ vẫn hiển thị minh bạch nhãn trạng thái hết phòng thay vì ẩn bất thường hoặc hiển thị số âm.

---

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Trang chủ PHẢI áp dụng phong cách **Compact Conversion-First OTA (`Q1: B`)** theo bảng màu thương hiệu **Booking Hotel** (Đỏ sẫm `#990000`, Đen `#000000`, Trắng `#FFFFFF`): phần đầu trang (Hero) gọn gàng, rút ngắn chiều cao dư thừa để trên cả máy tính và điện thoại người dùng thấy ngay thanh tìm kiếm hợp nhất và bắt đầu nhìn thấy khối nội dung kế tiếp ngay trong vùng hiển thị đầu tiên.
- **FR-002**: Trang chủ PHẢI tổ chức theo cấu trúc **5 khối chuẩn trọn vẹn (`Q2: A`)** theo thứ tự từ trên xuống dưới (100% dữ liệu thực, tự ẩn khối phụ nếu chưa có dữ liệu):
  1. **Hero gọn + Thanh tìm kiếm hợp nhất** (kèm chỉ số tổng quan thật về số khách sạn & điểm đến nếu có).
  2. **Khối Ưu đãi nền tảng nổi bật** (`RM-041`, tự ẩn khi không có ưu đãi đang mở).
  3. **Khối Điểm đến phổ biến** (chỉ hiển thị các thành phố có khách sạn hoạt động thật kèm số lượng khách sạn thực tế tại từng thành phố; tự ẩn khi chưa có thành phố nào).
  4. **Khối Khách sạn nổi bật** (đồng bộ chuẩn thẻ khách sạn thật kèm giá mở bán, đánh giá, phòng trống và Yêu thích).
  5. **Dải Cam kết dịch vụ / Lý do chọn Booking Hotel** (tạo niềm tin thương hiệu trước chân trang).
- **FR-003**: Khối Khách sạn nổi bật PHẢI hỗ trợ **thanh tab lọc nhanh theo Thành phố / Tất cả (`Q3: A`)** ngay phía trên danh sách (hiển thị tối đa `6–8` khách sạn ưu tiên điểm đánh giá cao và đang còn phòng); hiển thị dạng **lưới 3 cột cân đối trên máy tính** và **dải thẻ trượt ngang mượt (horizontal snap)** trên điện thoại kèm liên kết *"Xem tất cả khách sạn"* điều hướng sang trang Danh sách khách sạn.
- **FR-004**: Thanh tìm kiếm hợp nhất 3 ô (Địa điểm, Khoảng ngày nhận – trả phòng, Khách & Phòng) PHẢI được tích hợp nổi bật ngay khu vực đầu trang, bảo toàn đầy đủ khả năng gợi ý điểm đến thật, kiểm tra hợp lệ và truyền tiêu chí sang trang Danh sách khách sạn trên cả máy tính lẫn điện thoại.
- **FR-005**: Mọi số liệu, danh sách điểm đến, danh sách khách sạn nổi bật, giá mở bán thấp nhất, số phòng khả dụng, điểm/số lượt đánh giá và danh sách ưu đãi nền tảng hiển thị trên trang chủ PHẢI là **100% dữ liệu thực từ hệ thống**, tuyệt đối không dựng dữ liệu giả lập hay dữ liệu mẫu cứng.
- **FR-006**: Mỗi thẻ khách sạn nổi bật trên trang chủ PHẢI đồng bộ trải nghiệm với trang Danh sách khách sạn, bao gồm: ảnh đại diện sắc nét, tên khách sạn, địa điểm, hạng sao, điểm & số lượt đánh giá thật (chỉ hiện khi có đánh giá), trạng thái phòng trống, giá mở bán thấp nhất thực tế (hoặc trạng thái đang cập nhật giá), và nút lưu/bỏ lưu vào Danh sách yêu thích hoạt động độc lập không gây chuyển trang ngoài ý muốn.
- **FR-007**: Khối Ưu đãi nền tảng trên trang chủ PHẢI hiển thị các ưu đãi đang hoạt động kèm thao tác **Nhận ưu đãi** trực tiếp vào Ví (đối với khách hàng đã đăng nhập), điều hướng đăng nhập giữ ngữ cảnh (đối với khách vãng lai), liên kết xem toàn bộ trang Ưu đãi, và tự động ẩn khi không có ưu đãi nào đang mở.
- **FR-008**: Khối Điểm đến phổ biến PHẢI chỉ liệt kê các thành phố thực sự có khách sạn đang hoạt động kèm số lượng khách sạn thực tế tại từng thành phố; khi người dùng chọn một điểm đến, hệ thống điều hướng sang trang Danh sách khách sạn đã lọc sẵn đúng điểm đến đó.
- **FR-009**: Toàn bộ giao diện trang chủ PHẢI tuân thủ bảng màu Cổng Khách hàng (**Đỏ sẫm `#990000`**, **Đen `#000000`**, **Trắng `#FFFFFF`** cùng tông xám trung tính có độ tương phản cao), loại bỏ hoàn toàn các chữ màu tím lệch tông, đảm bảo tên thương hiệu luôn tách rời **`Booking Hotel`**, hỗ trợ song ngữ Việt – Anh đầy đủ (không có chuỗi văn bản cứng), và hiển thị trạng thái tải Skeleton / Trống / Lỗi kèm nút Thử lại chuẩn mực.
- **FR-010**: Toàn bộ trang chủ PHẢI tương thích responsive mượt mà trên máy tính, máy tính bảng và điện thoại (`>= 320px`) với không gian chạm thoải mái và không phát sinh tràn ngang.

---

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Trên cả máy tính và điện thoại (`360px`–`430px`), người dùng nhìn thấy rõ thông điệp thương hiệu và có thể bắt đầu tìm kiếm khách sạn ngay trong màn hình đầu tiên mà không gặp hiện tượng tràn ngang (`0px` tràn ngang).
- **SC-002**: **100%** dữ liệu hiển thị trên trang chủ (số liệu tổng quan, điểm đến, khách sạn nổi bật, giá mở bán, điểm đánh giá, ưu đãi nền tảng) khớp hoàn toàn với dữ liệu thực trong hệ thống và không có bất kỳ dữ liệu giả lập nào.
- **SC-003**: **100%** văn bản hiển thị trên trang chủ chuyển đổi chính xác giữa Tiếng Việt và Tiếng Anh (0 chuỗi văn bản cứng, 0 khóa dịch bị lộ thô).
- **SC-004**: Người dùng có thể thực hiện trọn vẹn 4 luồng tương tác chính từ trang chủ (Tìm kiếm khách sạn, Lọc nhanh theo điểm đến, Lưu/Bỏ lưu khách sạn Yêu thích, Nhận ưu đãi nền tảng vào Ví) trong tối đa `2 thao tác chạm/nhấn` với phản hồi trực quan tức thì.

---

## Assumptions

- Trang chủ tái sử dụng toàn bộ cơ chế thanh tìm kiếm hợp nhất (`RM-014`), đồng bộ giá mở bán thật (`RM-031`), điểm đánh giá khách hàng (`RM-033`), Danh sách yêu thích (`RM-037`), Ví ưu đãi nền tảng (`RM-041`) và cuộn lên đầu trang khi chuyển trang (`RM-043`).
- Thiết kế lại tập trung vào Trang chủ công khai (`/`); thanh điều hướng trên cùng (Header) và chân trang (Footer) vừa được tối ưu cho mobile sẽ tiếp tục được giữ đồng bộ hài hòa với trang chủ mới.
- Không thay đổi cấu trúc cơ sở dữ liệu hay quy tắc tính giá/khuyến mãi cốt lõi; nếu cần thêm thông tin tổng hợp chỉ đọc (như số khách sạn theo từng thành phố hoặc đánh giá nổi bật) thì truy xuất trực tiếp từ dữ liệu thật sẵn có trong hệ thống.

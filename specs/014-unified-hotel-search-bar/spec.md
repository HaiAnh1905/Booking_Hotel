# Feature Specification: Thanh Tìm Kiếm Khách Sạn Hợp Nhất 3 Ô & Bảo Toàn Phiên Tìm Kiếm

**Feature Branch**: `014-unified-hotel-search-bar`  
**Created**: 2026-11-25  
**Status**: Draft  
**Input**: User description: "Tôi muốn chỉnh lại phần tìm kiếm như sau, như trong ảnh 2, tôi sẽ có 3 ô để chọn, ô đầu tiên là dùng để nhập địa điểm muốn đến (thường là thành phố hoặc đất nước), ô thứ hai là nhập ngày nhận phòng và ngày trả phòng luôn, còn ô thứ 3 là sẽ nhập lượng người nhận phòng, sau khi điền đầy đủ thông tin và nhấn tìm kiếm, người dùng sẽ được đưa tới trang danh sách khách sạn. Tuy nhiên, thông tin tìm kiếm người dùng nhập sẽ không bị mất đi khi reset trang mà vẫn ở trang danh sách khách sạn, chỉ mất đi khi rời khỏi trang hoặc đóng trang. Người dùng vẫn có thể cập nhập thông tin tìm kiếm."

## Phạm vi & Giới hạn (Scope & Out-of-Scope)

### Trong phạm vi (In-Scope)
- Nâng cấp thanh tìm kiếm khách sạn trên **Trang chủ** và **Trang danh sách khách sạn** theo bố cục **hợp nhất 3 ô liền mạch** (tham chiếu bố cục ảnh 2 & ảnh 3, giữ nguyên nhận diện màu Khách hàng Đỏ sẫm `#990000` & Đen `#000000` cùng thương hiệu `Booking Hotel`):
  1. **Ô 1 — Địa điểm muốn đến** (*Thành phố, địa điểm hoặc tên khách sạn*): Nhập thành phố, đất nước, khu vực hoặc tên khách sạn kèm gợi ý điểm đến thực tế đang hoạt động.
  2. **Ô 2 — Ngày nhận phòng và trả phòng** (gộp chung 1 ô): Hiển thị gọn ngày nhận – ngày trả kèm số đêm; mở bộ chọn khoảng ngày cho phép chọn cả ngày nhận và ngày trả phòng trong cùng một giao diện.
  3. **Ô 3 — Lượng người nhận phòng & Phòng** (*Khách và Phòng*, gộp chung 1 ô): Hiển thị tóm tắt số người lớn, số trẻ em và số phòng; mở bảng tăng/giảm trực quan.
  4. **Nút Tìm kiếm** đặt liền kề bên phải (nút biểu tượng kính lúp ở Trang chủ; nút `Tìm khách sạn` kèm biểu tượng ở Trang danh sách khách sạn).
- Chuẩn hóa **vòng đời bảo toàn thông tin tìm kiếm** tại Trang danh sách khách sạn:
  - Giữ nguyên toàn bộ thông tin người dùng đã nhập khi tải lại / làm mới trang (*reload / reset trang*) trong lúc vẫn đang ở Trang danh sách khách sạn.
  - Tự động xóa sạch thông tin tìm kiếm đã lưu ngay khi người dùng rời khỏi Trang danh sách khách sạn hoặc đóng tab/cửa sổ trình duyệt.
  - Cho phép người dùng chỉnh sửa, cập nhật lại cả 3 ô tìm kiếm ngay trên Trang danh sách khách sạn và đồng bộ ngay kết quả hiển thị.
- Đảm bảo toàn bộ biểu tượng (địa điểm, lịch, khách & phòng, kính lúp) hiển thị sắc nét, không xuất hiện ô vuông lỗi ký tự như giao diện cũ.

### Ngoài phạm vi (Out-of-Scope)
- Không thay đổi cấu trúc trang chi tiết khách sạn, bảng giá phòng, quy trình đặt phòng/thanh toán hay các phân hệ quản trị nội bộ.
- Không bổ sung tính năng bản đồ tương tác (*Khám phá trên bản đồ*) hay chọn đơn vị tiền tệ.
- Không lưu vĩnh viễn lịch sử tìm kiếm vào tài khoản người dùng sau khi đóng trình duyệt.

## Clarifications

### Session 2026-11-25

- Q: Khi người dùng nhấn nút Tìm kiếm nhưng để trống Ô 1 (Địa điểm muốn đến), hệ thống nên xử lý như thế nào? → A: **Bắt buộc nhập** — gắn dấu sao đỏ `*` (chữ nhãn bình thường không in đậm theo Hiến pháp XI) cho Ô 1; nếu người dùng để trống (hoặc chỉ nhập khoảng trắng) và nhấn Tìm kiếm thì hiển thị thông báo yêu cầu nhập địa điểm, đưa tiêu điểm về Ô 1 và không chuyển trang / không gửi truy vấn tìm kiếm.
- Q: Khi người dùng đang ở Trang danh sách khách sạn rồi bấm vào một khách sạn để mở Trang chi tiết khách sạn, thông tin tìm kiếm của Trang danh sách nên được xử lý như thế nào? → A: **Mở Trang chi tiết khách sạn trong một tab trình duyệt mới** (kèm ngày nhận–trả phòng và tổng số khách) để khách giữ nguyên tab Trang danh sách khách sạn cùng toàn bộ thông tin tìm kiếm và kết quả so sánh; khi người dùng rời khỏi Trang danh sách trên tab đó (về Trang chủ / trang khác) hoặc đóng tab thì thông tin tìm kiếm mới bị xóa sạch.
- Q: Trên Ô 3 (Khách và Phòng), số lượng Phòng mà khách chọn nên ảnh hưởng tới kết quả tìm kiếm trên Trang danh sách khách sạn như thế nào? → A: **Kiểm tra đủ cả số phòng trống thực tế lẫn sức chứa** tại máy chủ — khách sạn chỉ được đánh dấu còn phòng khả dụng khi tổng số phòng trống phù hợp đạt tối thiểu số `Phòng` khách chọn và tổng sức chứa đáp ứng đủ tổng số khách (`Người lớn + Trẻ em`, với sức chứa tối thiểu mỗi phòng tương ứng phân bổ đều `ceil(TotalGuests / Rooms)`).

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Tìm kiếm khách sạn bằng thanh tìm kiếm hợp nhất 3 ô trên Trang Chủ (Priority: P1)

Khách hàng truy cập Trang chủ **Booking Hotel** muốn thao tác nhanh trên một thanh tìm kiếm gọn gàng gồm đúng 3 ô trực quan (Địa điểm muốn đến, Ngày nhận & trả phòng trong cùng một ô, và Lượng người & phòng trong cùng một ô), sau đó nhấn nút Tìm kiếm để chuyển sang Trang danh sách khách sạn với kết quả khớp đúng nhu cầu.

**Why this priority**: Đây là điểm khởi đầu cốt lõi của hành trình tìm kiếm khách sạn, trực tiếp khắc phục trải nghiệm rời rạc của thanh tìm kiếm 4 ô cũ và lỗi hiển thị biểu tượng.

**Independent Test**: Có thể kiểm thử độc lập trên Trang chủ bằng cách nhập một địa điểm (ví dụ thành phố đang có khách sạn hoặc tên quốc gia/khu vực), mở ô ngày để chọn một khoảng ngày nhận–trả phòng hợp lệ, mở ô khách để chỉnh số người lớn/trẻ em/phòng, rồi nhấn nút Tìm kiếm và xác nhận hệ thống chuyển sang Trang danh sách khách sạn với đúng toàn bộ 3 nhóm thông tin vừa chọn.

**Acceptance Scenarios**:

1. **Given** khách hàng truy cập Trang chủ **Booking Hotel**, **When** thanh tìm kiếm hiển thị, **Then** giao diện hiển thị đúng **3 ô nhập liệu nối liền** (Ô 1: Địa điểm muốn đến; Ô 2: Ngày nhận phòng và trả phòng; Ô 3: Khách và Phòng) cùng nút **Tìm kiếm** bên phải, tất cả biểu tượng hiển thị rõ nét không bị lỗi ô vuông và tuân thủ hệ màu Khách hàng (`#990000` / `#000000`) song ngữ Việt – Anh.
2. **Given** khách hàng đang ở Ô 1 (**Địa điểm muốn đến**), **When** gõ tên thành phố, đất nước hoặc tên khách sạn (hoặc nhấn vào ô), **Then** hệ thống hiển thị danh sách gợi ý các điểm đến/thành phố thực tế đang có khách sạn hoạt động khớp từ khóa để chọn nhanh, đồng thời vẫn cho phép nhập tự do bất kỳ từ khóa địa điểm nào.
3. **Given** khách hàng nhấn vào Ô 2 (**Ngày nhận phòng và trả phòng**), **When** bộ chọn khoảng ngày mở ra, **Then** khách hàng có thể chọn ngày nhận phòng và ngày trả phòng liền mạch trên cùng một giao diện lịch (không cho chọn ngày trong quá khứ), tự động tính số đêm và hiển thị tóm tắt dễ đọc ngay trong Ô 2 (ví dụ: `Thứ 4, 25 thg 11 - Thứ 5, 26 thg 11 (1 đêm)`).
4. **Given** khách hàng nhấn vào Ô 3 (**Khách và Phòng**), **When** bảng chọn lượng người mở ra, **Then** khách hàng có thể tăng/giảm số **Người lớn**, **Trẻ em** và **Phòng** trong giới hạn hợp lệ và thấy tóm tắt cập nhật ngay trên Ô 3 (ví dụ: `2 người lớn, 0 trẻ em, 1 phòng`).
5. **Given** khách hàng đã điền đầy đủ thông tin hợp lệ trên cả 3 ô, **When** nhấn nút **Tìm kiếm**, **Then** hệ thống chuyển sang **Trang danh sách khách sạn**, áp dụng ngay tiêu chí tìm kiếm để lọc danh sách khách sạn và hiển thị lại đúng 3 thông tin vừa nhập trên thanh tìm kiếm đầu trang.

---

### User Story 2 - Bảo toàn thông tin tìm kiếm khi làm mới trang và tự xóa khi rời hoặc đóng trang (Priority: P1)

Khi khách hàng đã chuyển sang Trang danh sách khách sạn sau khi tìm kiếm, họ có thể vô tình hoặc chủ động bấm làm mới / tải lại trang (`F5` / Reload) mà không bị mất các thông tin địa điểm, ngày lưu trú và lượng khách đã nhập. Ngược lại, khi họ rời khỏi Trang danh sách khách sạn sang trang khác hoặc đóng tab/trình duyệt, thông tin tìm kiếm tạm thời đó phải tự động được xóa bỏ để không lưu vết sang phiên sử dụng sau.

**Why this priority**: Đây là yêu cầu nghiệp vụ trọng tâm được người dùng nhấn mạnh nhằm đảm bảo trải nghiệm liền mạch khi làm mới trang nhưng vẫn sạch sẽ, riêng tư và không gây nhầm lẫn khi quay lại sau khi rời trang hoặc đóng trang.

**Independent Test**: Có thể kiểm thử độc lập bằng 3 bước kiểm chứng rõ ràng: (1) Tìm kiếm từ Trang chủ sang Trang danh sách → nhấn `F5` làm mới trang → xác nhận cả 3 ô và danh sách kết quả giữ nguyên 100%; (2) Điều hướng từ Trang danh sách về Trang chủ rồi mở lại Trang danh sách → xác nhận thông tin tìm kiếm cũ đã bị xóa và quay về mặc định; (3) Đóng tab trình duyệt rồi mở lại Trang danh sách ở tab mới → xác nhận thông tin tìm kiếm cũ đã biến mất hoàn toàn.

**Acceptance Scenarios**:

1. **Given** khách hàng vừa tìm kiếm với tiêu chí cụ thể (ví dụ: Địa điểm `"Quy Nhơn"`, ngày nhận–trả 2 đêm, `3 người lớn, 1 trẻ em, 1 phòng`) và đang ở **Trang danh sách khách sạn**, **When** khách hàng nhấn tải lại / làm mới trang (`F5` / nút Reload của trình duyệt), **Then** toàn bộ thông tin trong 3 ô tìm kiếm và danh sách kết quả tương ứng vẫn được giữ nguyên chính xác, không bị reset về rỗng hoặc giá trị mặc định.
2. **Given** khách hàng đang ở **Trang danh sách khách sạn** có chứa thông tin tìm kiếm đã nhập, **When** khách hàng rời khỏi trang này để đi tới một trang khác (ví dụ nhấn về **Trang chủ**, sang trang **Đăng nhập/Đăng ký** hoặc chuyển phân hệ khác), **Then** toàn bộ thông tin tìm kiếm đã lưu của trang danh sách bị xóa sạch; nếu sau đó khách hàng mở lại Trang danh sách khách sạn từ thanh điều hướng thì thanh tìm kiếm trở về trạng thái mặc định ban đầu.
3. **Given** khách hàng đang ở **Trang danh sách khách sạn** có chứa thông tin tìm kiếm đã nhập, **When** khách hàng đóng tab hoặc đóng cửa sổ trình duyệt rồi mở lại đường dẫn Trang danh sách khách sạn ở một tab mới, **Then** thông tin tìm kiếm từ phiên trước không còn tồn tại và thanh tìm kiếm hiển thị trạng thái mặc định sạch sẽ.

---

### User Story 3 - Cập nhật lại thông tin tìm kiếm trực tiếp trên Trang Danh Sách Khách Sạn (Priority: P2)

Trong lúc duyệt danh sách khách sạn, khách hàng muốn thay đổi địa điểm sang thành phố khác, dời ngày nhận–trả phòng hoặc thay đổi số lượng khách ngay trên thanh tìm kiếm 3 ô đầu trang mà không phải quay về Trang chủ.

**Why this priority**: Giúp khách hàng tinh chỉnh nhu cầu liên tục ngay tại màn hình kết quả, tối ưu tốc độ so sánh khách sạn.

**Independent Test**: Có thể kiểm thử độc lập trên Trang danh sách khách sạn bằng cách sửa bất kỳ ô nào trong 3 ô (địa điểm, ngày nhận–trả, khách & phòng), nhấn nút `Tìm khách sạn`, xác nhận kết quả cập nhật ngay theo tiêu chí mới, sau đó nhấn `F5` làm mới trang và xác nhận tiêu chí **mới cập nhật** được giữ nguyên.

**Acceptance Scenarios**:

1. **Given** khách hàng đang xem kết quả trên **Trang danh sách khách sạn**, **When** khách hàng chỉnh sửa một hoặc nhiều ô trong thanh tìm kiếm 3 ô (ví dụ đổi thành phố, đổi khoảng ngày thành 3 đêm, tăng số người lớn) và nhấn **Tìm khách sạn**, **Then** danh sách khách sạn, số đêm hiển thị, tình trạng phòng trống và mức giá mỗi đêm được tải lại tương ứng ngay lập tức.
2. **Given** khách hàng vừa cập nhật tiêu chí tìm kiếm mới trên Trang danh sách khách sạn, **When** khách hàng tải lại trang (`F5`), **Then** hệ thống giữ nguyên **tiêu chí mới nhất** vừa cập nhật (không quay về tiêu chí tìm kiếm cũ trước đó).
3. **Given** khách hàng muốn xóa nhanh địa điểm đang tìm trên thanh tìm kiếm, **When** nhấn nút xóa trên Ô 1 hoặc nhấn **Đặt lại bộ lọc**, **Then** tiêu chí tìm kiếm được làm mới sạch sẽ và kết quả cập nhật tương ứng.

---

### Edge Cases

- **Người dùng bỏ trống Địa điểm khi nhấn Tìm kiếm**: Ô 1 là trường bắt buộc khi nhấn nút **Tìm kiếm** (có đánh dấu `*` đỏ chuẩn Hiến pháp XI). Nếu người dùng để trống hoặc chỉ nhập khoảng trắng rồi nhấn **Tìm kiếm** (trên Trang chủ hoặc Trang danh sách), hệ thống hiển thị thông báo lỗi song ngữ yêu cầu nhập địa điểm muốn đến, tự động đưa tiêu điểm nhập vào Ô 1 và không điều hướng / không thay đổi kết quả hiện tại. *(Lưu ý: khi truy cập trực tiếp Trang danh sách khách sạn qua menu điều hướng mà không bấm nút Tìm kiếm, trang vẫn hiển thị toàn bộ khách sạn đang hoạt động kèm Ô 1 trống sẵn sàng để người dùng nhập.)*
- **Chọn ngày trả phòng trùng hoặc trước ngày nhận phòng**: Trên bộ chọn khoảng ngày của Ô 2, nếu người dùng chọn ngày thứ hai nhỏ hơn ngày đầu tiên thì hệ thống tự động coi ngày vừa chọn là ngày nhận phòng mới và chờ chọn ngày trả phòng sau đó; nếu chọn cùng một ngày thì giữ tối thiểu 1 đêm hoặc yêu cầu chọn ngày trả phòng sau ngày nhận phòng.
- **Chọn số khách lớn hơn sức chứa phổ biến hoặc số phòng lớn hơn số người lớn**: Hệ thống giới hạn hợp lệ số người lớn tối thiểu `1` (tối đa `20`), trẻ em từ `0` đến `10`, số phòng từ `1` đến `10`, và đảm bảo số phòng không vượt quá số người lớn (nếu giảm người lớn xuống nhỏ hơn số phòng thì tự động điều chỉnh số phòng bằng số người lớn; tổng số khách gửi truy vấn không vượt giới hạn tối đa `20` khách).
- **Truy cập trực tiếp Trang danh sách khách sạn từ thanh menu khi chưa tìm kiếm từ Trang chủ**: Thanh tìm kiếm 3 ô hiển thị giá trị mặc định hợp lệ (Địa điểm trống, 1 đêm từ hôm nay đến ngày mai, `2 người lớn, 0 trẻ em, 1 phòng`) và hiển thị toàn bộ khách sạn đang hoạt động.
- **Chuyển đổi ngôn ngữ Việt – Anh trong lúc đang giữ tiêu chí tìm kiếm**: Toàn bộ nhãn, thứ/tháng trong Ô 2 và đơn vị `người lớn / trẻ em / phòng` trong Ô 3 chuyển ngôn ngữ tức thời mà không làm mất dữ liệu người dùng đang nhập.
- **Đóng bảng lịch hoặc bảng chọn khách khi bấm ra ngoài**: Nhấn ra ngoài khung nổi hoặc nhấn phím `Esc` đóng bảng chọn gọn gàng mà không làm mất giá trị đang chọn.

---

## Requirements *(mandatory)*

### Functional Requirements

#### A. Bố cục & Trải nghiệm Thanh Tìm Kiếm Hợp Nhất 3 Ô
- **FR-001**: Thanh tìm kiếm khách sạn trên cả **Trang chủ** và **Trang danh sách khách sạn** PHẢI được thiết kế theo bố cục **3 ô hợp nhất** kèm nút **Tìm kiếm** đặt bên phải, tuân thủ hệ màu Khách hàng của **Booking Hotel** (`#990000` Đỏ sẫm, `#000000` Đen, nền sáng sạch sẽ) và hiển thị responsive tốt trên desktop, tablet và thiết bị di động.
- **FR-002**: Toàn bộ biểu tượng trên thanh tìm kiếm 3 ô (địa điểm, lịch, khách & phòng, kính lúp, nút xóa nhanh) PHẢI hiển thị đúng ký hiệu trực quan, tuyệt đối không xuất hiện ký tự lỗi/ô vuông trống.
- **FR-003**: Toàn bộ nhãn, gợi ý nhập liệu, định dạng ngày/thứ/tháng, đơn vị khách/phòng, nút tác vụ và thông báo lỗi trên thanh tìm kiếm 3 ô PHẢI hỗ trợ đầy đủ song ngữ Việt – Anh (Zero Fixed Text) và sử dụng đúng tên thương hiệu cách rời `Booking Hotel`.

#### B. Chi tiết 3 Ô Nhập Liệu
- **FR-004**: **Ô 1 — Địa điểm muốn đến** (*Thành phố, địa điểm hoặc tên khách sạn*) PHẢI được đánh dấu bắt buộc bằng dấu sao đỏ `*` (nhãn chữ tối bình thường, không in đậm theo Hiến pháp XI), cho phép người dùng nhập tự do tên thành phố, đất nước, địa điểm hoặc tên khách sạn; đồng thời cung cấp danh sách gợi ý các điểm đến thực tế từ các khách sạn đang hoạt động trên hệ thống (Zero Mock Data) và nút xóa nhanh khi có nội dung. Nếu người dùng để trống Ô 1 và nhấn Tìm kiếm, hệ thống PHẢI chặn gửi tìm kiếm, hiển thị thông báo song ngữ yêu cầu nhập địa điểm và đưa tiêu điểm về Ô 1.
- **FR-005**: **Ô 2 — Ngày nhận phòng và trả phòng** PHẢI gộp việc xem và chọn cả ngày nhận phòng lẫn ngày trả phòng vào **một ô duy nhất**; hiển thị tóm tắt rõ ràng gồm ngày nhận, ngày trả và tổng số đêm (ví dụ: `Thứ 4, 25 thg 11 - Thứ 5, 26 thg 11 (1 đêm)`).
- **FR-006**: Khi nhấn vào Ô 2, hệ thống PHẢI mở bộ chọn khoảng ngày trực quan cho phép chọn ngày nhận phòng và ngày trả phòng trong cùng một khung tương tác, vô hiệu hóa các ngày trong quá khứ, tô nổi khoảng ngày đang chọn, đảm bảo ngày trả phòng luôn sau ngày nhận phòng ít nhất 1 đêm và tối đa 60 đêm.
- **FR-007**: **Ô 3 — Lượng người nhận phòng & Phòng** (*Khách và Phòng*) PHẢI gộp việc xem và chọn lượng người và số phòng vào **một ô duy nhất**; hiển thị tóm tắt gồm số người lớn, số trẻ em và số phòng (ví dụ: `2 người lớn, 0 trẻ em, 1 phòng`).
- **FR-008**: Khi nhấn vào Ô 3, hệ thống PHẢI mở bảng tăng/giảm cho phép điều chỉnh: **Người lớn** (mặc định `2`, tối thiểu `1`, tối đa `20`), **Trẻ em** (mặc định `0`, tối thiểu `0`, tối đa `10`, tổng người lớn + trẻ em tối đa `20`) và **Phòng** (mặc định `1`, tối thiểu `1`, tối đa `10` và không vượt quá số người lớn), kèm nút hoàn tất.

#### C. Điều hướng, Cập nhật & Vòng Đời Lưu Giữ Trạng Thái Tìm Kiếm
- **FR-009**: Khi người dùng hoàn tất nhập đầy đủ thông tin trên cả 3 ô ở **Trang chủ** và nhấn **Tìm kiếm**, hệ thống PHẢI kiểm tra tính hợp lệ của cả 3 ô (Ô 1 Địa điểm không được để trống, khoảng ngày nhận–trả hợp lệ, lượng khách & phòng hợp lệ); nếu hợp lệ thì điều hướng người dùng sang **Trang danh sách khách sạn**, hiển thị sẵn đúng 3 nhóm thông tin vừa nhập trên thanh tìm kiếm đầu trang và tải danh sách khách sạn khớp tiêu chí; máy chủ PHẢI kiểm tra đồng thời cả **số lượng phòng trống thực tế `>=` số phòng khách chọn** lẫn **sức chứa đáp ứng tổng số khách (`Người lớn + Trẻ em`)** để xác định trạng thái khả dụng của từng khách sạn và hạng phòng.
- **FR-010**: Trên **Trang danh sách khách sạn**, khi người dùng làm mới / tải lại trang (`F5` / Reload) mà vẫn đang ở Trang danh sách khách sạn, hệ thống PHẢI **giữ nguyên toàn bộ thông tin tìm kiếm** (địa điểm, ngày nhận phòng, ngày trả phòng, số người lớn, số trẻ em, số phòng) và hiển thị lại đúng kết quả tìm kiếm tương ứng.
- **FR-011**: Khi người dùng **rời khỏi Trang danh sách khách sạn** (điều hướng sang bất kỳ trang nào khác không phải Trang danh sách khách sạn, ví dụ Trang chủ, Đăng nhập, Đăng ký...) **hoặc đóng tab/cửa sổ trình duyệt**, hệ thống PHẢI **xóa sạch hoàn toàn thông tin tìm kiếm đã lưu** của phiên trang danh sách; lần truy cập kế tiếp từ đường dẫn sạch sẽ khởi tạo lại trạng thái mặc định.
- **FR-012**: Đường dẫn trình duyệt của Trang danh sách khách sạn không được tự làm lộ hoặc giữ bám vĩnh viễn tiêu chí cũ sau khi người dùng đã rời trang hoặc mở lại ở tab mới; việc bảo toàn khi làm mới trang chỉ có hiệu lực trong phạm vi phiên đang mở tại Trang danh sách khách sạn.
- **FR-013**: Ngay trên **Trang danh sách khách sạn**, người dùng PHẢI có thể chỉnh sửa trực tiếp bất kỳ ô nào trong 3 ô (địa điểm, khoảng ngày nhận–trả phòng, khách & phòng) và nhấn **Tìm khách sạn** để cập nhật lại danh sách kết quả tức thời; thông tin mới cập nhật PHẢI thay thế ngay trạng thái đang lưu để tiếp tục được bảo toàn nếu người dùng làm mới trang.
- **FR-014**: Khi người dùng chọn một khách sạn từ **Trang danh sách khách sạn**, hệ thống PHẢI mở **Trang chi tiết khách sạn** đó trong **một tab trình duyệt mới** (tự động truyền kèm ngày nhận–trả phòng, tổng số khách và số phòng đang tìm kiếm để báo đúng phòng trống và giá mở bán), giúp tab Trang danh sách khách sạn giữ nguyên vị trí và thông tin tìm kiếm mà không bị rời trang.

### Key Entities *(include if feature involves data)*

- **Tiêu chí tìm kiếm lưu trú hợp nhất (Unified Stay Search Criteria)**: Gói dữ liệu biểu diễn trạng thái của 3 ô tìm kiếm:
  - `Địa điểm (Destination)`: Chuỗi từ khóa địa điểm / thành phố / đất nước / tên khách sạn (tối đa 100 ký tự).
  - `Ngày nhận phòng (CheckInDate)` & `Ngày trả phòng (CheckOutDate)`: Cặp ngày lưu trú hợp lệ (`CheckInDate >= Hôm nay`, `CheckOutDate > CheckInDate`, `1 <= Số đêm <= 60`). Mốc `Hôm nay` khi tìm kiếm toàn nền tảng dùng múi giờ chuẩn hệ thống (`Asia/Ho_Chi_Minh`, UTC+7), và khi mở chi tiết 1 khách sạn cụ thể đối chiếu theo `Hotel.TimeZoneId` (đồng bộ `013 FR-015a`).
  - `Người lớn (Adults)`: Số nguyên `1..20` (mặc định `2`).
  - `Trẻ em (Children)`: Số nguyên `0..10` (mặc định `0`), thỏa `Adults + Children <= 20`.
  - `Số phòng (Rooms)`: Số nguyên `1..10` (mặc định `1`), thỏa `Rooms <= Adults`.
  - `Tổng số khách (TotalGuests)`: `Adults + Children` (dùng để kiểm tra sức chứa phòng).
- **Trạng thái phiên tìm kiếm trang danh sách (Listing Search Session State)**: Phiên tạm lưu giữ `Unified Stay Search Criteria` gắn chặt với phiên duyệt hiện tại của Trang danh sách khách sạn — tồn tại xuyên qua thao tác làm mới trang (`F5`) và tự hủy khi rời khỏi Trang danh sách khách sạn hoặc khi đóng trang.

---

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Khách hàng có thể điền đủ cả 3 ô (Địa điểm, Ngày nhận–trả phòng, Khách & Phòng) trên Trang chủ và chuyển sang Trang danh sách khách sạn trong **dưới 20 giây** với tối đa **4 lần chạm/nhấn**.
- **SC-002**: **100%** thao tác làm mới / tải lại trang (`F5` / Reload) khi đang ở Trang danh sách khách sạn bảo toàn nguyên vẹn 100% giá trị cả 3 ô tìm kiếm (địa điểm, ngày nhận–trả, người lớn, trẻ em, phòng) và danh sách kết quả tương ứng.
- **SC-003**: **100%** trường hợp người dùng rời khỏi Trang danh sách khách sạn (về Trang chủ / sang trang khác) hoặc đóng tab rồi mở lại đều xóa sạch hoàn toàn dữ liệu tìm kiếm cũ, không còn dấu vết tiêu chí phiên trước.
- **SC-004**: Khách hàng cập nhật thông tin ở bất kỳ ô nào trên thanh tìm kiếm 3 ô của Trang danh sách khách sạn thấy danh sách kết quả và bảng giá cập nhật trong vòng **2 giây**, và tiêu chí mới tiếp tục được bảo toàn khi làm mới trang.
- **SC-005**: **0** biểu tượng bị lỗi hiển thị (ô vuông/ký tự rỗng), **0** văn bản cố định chưa dịch (100% song ngữ Việt – Anh), **0** dữ liệu gợi ý địa điểm giả lập trên cả Trang chủ và Trang danh sách khách sạn.

---

## Assumptions

- **Màu sắc thương hiệu**: Mặc dù ảnh 2 & ảnh 3 dùng làm tham chiếu **bố cục 3 ô và hành vi tương tác**, giao diện triển khai trên hệ thống vẫn tuân thủ Hiến pháp dự án (Concept Khách hàng Đỏ sẫm `#990000` kết hợp Đen `#000000` trên nền sáng sạch sẽ thay vì màu xanh dương của trang mẫu).
- **Độ bắt buộc của Ô 1 (Địa điểm)**: Ô 1 là trường bắt buộc mỗi khi người dùng chủ động nhấn nút **Tìm kiếm** (trên cả Trang chủ và Trang danh sách khách sạn) và được gắn dấu `*` đỏ theo Hiến pháp XI. Khi người dùng mở trực tiếp Trang danh sách khách sạn từ thanh điều hướng (hoặc nhấn **Đặt lại bộ lọc**), danh sách vẫn hiển thị toàn bộ khách sạn đang hoạt động với Ô 1 trống để khách dễ duyệt tổng quan.
- **Khách sạn có nhiều phòng & kiểm tra khả dụng theo `Rooms` + `TotalGuests`**: Máy chủ đánh giá khả dụng của hạng phòng và khách sạn theo cả hai điều kiện: (1) sức chứa tối đa của hạng phòng đáp ứng mức khách trung bình mỗi phòng $\lceil (\text{Người lớn} + \text{Trẻ em}) / \text{Phòng} \rceil$ và tổng sức chứa của các phòng trống đủ cho toàn bộ số khách, (2) tổng số phòng trống thực tế đạt ít nhất số `Phòng` khách chọn. Nếu không đủ số phòng yêu cầu, hệ thống đánh dấu rõ trạng thái không đủ phòng khả dụng.
- **Hành vi khi bấm xem Chi tiết một khách sạn từ Trang danh sách**: Mở Trang chi tiết khách sạn ở **tab mới** (kèm ngày nhận–trả phòng và tổng số khách), giúp tab Trang danh sách khách sạn không bị rời đi và giữ nguyên 100% thông tin tìm kiếm cùng danh sách kết quả để khách dễ so sánh nhiều cơ sở. Thông tin tìm kiếm của Trang danh sách chỉ bị xóa khi người dùng rời khỏi Trang danh sách trên chính tab đó hoặc đóng tab.

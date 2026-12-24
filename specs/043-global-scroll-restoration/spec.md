# Feature Specification: Tự Động Cuộn Lên Đầu Trang Khi Chuyển Trang Toàn Hệ Thống (RM-043)

**Feature Branch**: `043-global-scroll-restoration`

**Created**: 2026-12-23

**Status**: Implemented (Verified 2026-12-23 — `Q1: B`, `Q2: A`)

**Roadmap ID**: `RM-043`

**Input**: User description: "/speckit.specify RM-43 — Chỉnh cho việc khi di chuyển qua các trang khác luôn mặc định đưa lên đầu trang, sao cứ ở giữa trang thế"

---

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Khách Hàng Chuyển Giữa Các Trang Đặt Phòng Luôn Bắt Đầu Từ Đầu Trang (Priority: P1)

Là **Khách hàng hoặc Khách vãng lai** sử dụng cổng đặt phòng **Booking Hotel** (trên máy tính và điện thoại), khi tôi đang cuộn ở giữa hoặc cuối một trang (ví dụ: xem danh sách hạng phòng ở cuối trang Chi tiết khách sạn, xem danh sách khách sạn, hoặc xem danh sách đơn của tôi) rồi bấm chuyển sang trang khác (như Trang thông tin đặt phòng, Chi tiết khách sạn khác, Ví ưu đãi, Danh sách yêu thích, Hồ sơ cá nhân, Thông báo), tôi muốn trang đích luôn hiển thị ngay từ đầu trang để thấy lập tức tiêu đề, thanh tiến trình đặt phòng và các thông tin quan trọng nhất mà không phải tự kéo lên thủ công.

**Why this priority**: Đây là hành trình tạo doanh thu trực tiếp và phổ biến nhất (từ trang Chi tiết khách sạn ở giữa/cuối trang bấm "Chọn phòng" chuyển sang trang Đặt phòng). Việc trang đích bị đứng giữa trang khiến người dùng dễ bỏ sót thông tin đơn đặt phòng, đồng hồ giữ phòng, cảnh báo hết chỗ hoặc thanh bước thao tác.

**Independent Test**: Mở một trang dài bất kỳ trên cổng Khách hàng (Trang chủ, Danh sách khách sạn, Chi tiết khách sạn), cuộn xuống quá nửa trang, sau đó điều hướng sang một trang khác (Đặt phòng, Đơn của tôi, Hồ sơ, Yêu thích) → màn hình đích lập tức hiển thị từ vị trí đầu trang trên cả giao diện máy tính lẫn điện thoại.

**Acceptance Scenarios**:

1. **Given** khách hàng đang ở cuối trang Chi tiết khách sạn (đã cuộn qua phần ảnh và tiện ích xuống danh sách hạng phòng), **When** khách bấm chọn một hạng phòng để chuyển sang trang Thông tin đặt phòng, **Then** trang Thông tin đặt phòng hiển thị ngay từ đầu trang (thấy rõ thanh điều hướng, thanh tiến trình 3 bước và phần đầu biểu mẫu).
2. **Given** khách hàng đang ở giữa trang Danh sách khách sạn trên điện thoại, **When** khách bấm chọn một khách sạn để mở trang Chi tiết khách sạn, **Then** trang Chi tiết khách sạn mở ra ở đúng vị trí đầu trang (thấy rõ ảnh đại diện và thông tin tổng quan khách sạn).
3. **Given** khách hàng đang cuộn ở cuối trang Đơn đặt phòng của tôi, **When** khách chuyển sang trang Trung tâm Thông báo, Ví ưu đãi hoặc Hồ sơ cá nhân, **Then** trang đích luôn bắt đầu từ đầu trang.

---

### User Story 2 - Nhân Sự Quản Trị & Lễ Tân Chuyển Giữa Các Màn Hình Vận Hành Luôn Bắt Đầu Từ Đầu Trang (Priority: P1)

Là **Quản trị viên Hệ thống, Quản trị Chuỗi (Tenant Admin), Quản lý Khách sạn (Hotel Manager) hoặc Nhân viên Lễ tân (Receptionist)** làm việc trong các phân hệ quản trị có thanh điều hướng bên và vùng nội dung cuộn độc lập, khi tôi đang cuộn sâu xuống danh sách hoặc báo cáo ở màn hình hiện tại rồi bấm chuyển sang màn hình chức năng khác trên thanh điều hướng (hoặc bấm vào thông báo / liên kết chi tiết), tôi muốn vùng nội dung chính của màn hình mới luôn tự động đưa về đầu trang để quan sát ngay thanh tiêu đề, chỉ số tổng quan và bộ lọc.

**Why this priority**: Toàn bộ 4 phân hệ quản trị và Lễ tân sử dụng vùng hiển thị nội dung cuộn riêng biệt. Nếu chỉ đặt lại vị trí cuộn của cửa sổ trình duyệt tổng thể thì nhân viên vẫn bị mắc kẹt ở giữa hoặc cuối trang khi chuyển mục công việc, làm chậm thao tác trong ca trực.

**Independent Test**: Đăng nhập vào bất kỳ phân hệ quản trị/Lễ tân nào, cuộn vùng nội dung chính xuống cuối danh sách (ví dụ: Danh sách đặt phòng, Sơ đồ phòng, Lịch giá, Danh sách khuyến mãi), sau đó bấm chuyển sang một màn hình quản trị khác → vùng nội dung chính của màn hình mới hiển thị ngay tại đầu trang.

**Acceptance Scenarios**:

1. **Given** nhân viên Lễ tân đang cuộn xuống cuối danh sách Đơn đặt phòng, **When** nhân viên bấm sang màn hình Sơ đồ phòng, Quản lý Folio hoặc Danh sách thông báo, **Then** vùng nội dung chính của màn hình mới lập tức trở về đầu trang.
2. **Given** Quản lý Khách sạn đang cuộn sâu ở màn hình Báo cáo hoặc Lịch giá phòng, **When** quản lý chuyển sang màn hình Quản lý khuyến mãi, Phê duyệt ngoại lệ hoặc Đánh giá khách hàng, **Then** màn hình đích hiển thị ngay từ đầu trang.
3. **Given** Quản trị viên Hệ thống hoặc Quản trị Chuỗi đang cuộn ở cuối bảng danh sách, **When** quản trị viên chuyển sang bất kỳ mục quản trị nào khác trên thanh điều hướng, **Then** nội dung trang mới bắt đầu từ đầu trang.

---

### User Story 3 - Điều Hướng Tới Mục Neo Cụ Thể Trong Trang Vẫn Đến Đúng Mục Đích (Priority: P2)

Là **người dùng** bấm vào một liên kết điều hướng có chỉ định mục cụ thể trong trang đích (ví dụ: nút "Xem danh sách phòng" hoặc liên kết nhảy tới khu vực đánh giá), tôi muốn hệ thống đưa màn hình đến đúng khu vực mục tiêu đó thay vì bị kéo ngược trở lại đầu trang.

**Why this priority**: Bảo toàn khả năng nhảy nhanh đến đúng phần nội dung người dùng chủ động yêu cầu mà không tạo xung đột với quy tắc mặc định đưa lên đầu trang.

**Independent Test**: Từ một trang bất kỳ, kích hoạt liên kết có mục neo cụ thể trên trang đích → màn hình dừng đúng tại khu vực neo đó và không bị đặt lại về đầu trang.

**Acceptance Scenarios**:

1. **Given** người dùng bấm vào liên kết có chỉ định khu vực neo trên trang đích, **When** trang đích hoàn tất hiển thị, **Then** màn hình cuộn đến đúng khu vực neo được yêu cầu thay vì bị đưa về đầu trang.
2. **Given** người dùng bấm lại vào một liên kết chuyển trang thông thường (không có mục neo), **When** chuyển sang trang mới, **Then** màn hình trở lại hành vi mặc định là hiển thị từ đầu trang.

---

### User Story 4 - Quay Lại Trang Trước Bằng Nút Trình Duyệt & Chuyển Trang Phân Trang Tiện Lợi (Priority: P2)

Là **Khách hàng hoặc Nhân sự vận hành**, khi tôi đi từ giữa một danh sách dài (như Danh sách khách sạn hoặc Danh sách đặt phòng) sang trang chi tiết rồi bấm nút **Quay lại (Back)** của trình duyệt, tôi muốn màn hình khôi phục đúng vị trí cuộn trước đó để tiếp tục duyệt mà không phải cuộn lại từ đầu; ngược lại, khi tôi bấm chuyển sang **trang phân trang kế tiếp (Trang 2, 3...)** ở cuối danh sách, màn hình phải tự động đưa lên đầu trang/đầu danh sách mới để tôi xem ngay kết quả đầu tiên của trang đó, trong khi các thao tác tích chọn bộ lọc hoặc tìm kiếm nội trang vẫn giữ nguyên vị trí cuộn để tránh giật màn hình.

**Why this priority**: Hoàn thiện trải nghiệm duyệt danh sách dài theo chuẩn OTA và hệ thống quản trị hiện đại, cân bằng giữa việc đưa lên đầu trang khi mở nội dung mới và giữ ngữ cảnh đọc khi quay lại hoặc thao tác lọc.

**Independent Test**:
1. Cuộn xuống giữa Danh sách khách sạn → mở Chi tiết khách sạn (trang đích mở ở đầu trang) → bấm nút Quay lại của trình duyệt → Danh sách khách sạn khôi phục đúng vị trí cuộn trước đó.
2. Ở Danh sách khách sạn hoặc màn hình quản trị có phân trang, cuộn xuống cuối danh sách rồi bấm sang Trang 2 → màn hình tự động đưa lên đầu trang/đầu danh sách; trong khi tích chọn một bộ lọc ở thanh bên không gây nhảy cuộn ngoài ý muốn.

**Acceptance Scenarios**:

1. **Given** người dùng đã cuộn xuống vị trí giữa trang Danh sách khách sạn rồi mở trang Chi tiết khách sạn, **When** người dùng bấm nút Quay lại (Back) của trình duyệt, **Then** trang Danh sách khách sạn khôi phục lại gần đúng vị trí cuộn trước khi rời đi (sau khi danh sách hiển thị đầy đủ).
2. **Given** người dùng đang cuộn ở cuối trang Danh sách (Cổng Khách hàng hoặc Phân hệ Quản trị/Lễ tân), **When** người dùng bấm chuyển sang trang phân trang kế tiếp hoặc trước đó (ví dụ Trang 1 → Trang 2), **Then** khung nhìn hoặc vùng nội dung chính tự động đưa lên đầu trang/đầu danh sách mới.
3. **Given** người dùng đang cuộn ở khu vực bộ lọc bên trái trên Danh sách khách sạn hoặc thanh lọc trên bảng quản trị, **When** người dùng tích/bỏ tích một tiêu chí lọc nội trang mà không đổi trang, **Then** vị trí cuộn hiện tại được giữ nguyên, không bị kéo giật lên đầu trang.

---

### Edge Cases

- **Điều hướng qua nút Quay lại / Đi tiếp của trình duyệt (`Q1: B`)**: Khi người dùng bấm nút Quay lại (Back) hoặc Đi tiếp (Forward), hệ thống khôi phục vị trí cuộn đã lưu của trang đó (kể cả trên các phân hệ quản trị sử dụng vùng cuộn nội bộ). Nếu trang quay lại chưa kịp dựng đủ chiều cao do đang tải dữ liệu bất đồng bộ, hệ thống phải chờ hoặc thử khôi phục lại ngay khi dữ liệu hiển thị xong để tránh bị rơi về đầu trang hoặc lệch vị trí quá xa; nếu vị trí cũ vượt quá chiều cao mới thì dừng an toàn ở cuối trang.
- **Thao tác lọc, sắp xếp hoặc phân trang trên cùng một trang (`Q2: A`)**: Chỉ tự động đưa lên đầu trang khi chuyển sang trang khác (đổi đường dẫn) hoặc khi người dùng chủ động chuyển trang phân trang (Pagination); các thao tác lọc, sắp xếp, tìm kiếm nội trang giữ nguyên vị trí cuộn hiện tại để không làm gián đoạn thao tác.
- **Nội dung trang đích tải dữ liệu bất đồng bộ (Chiều cao trang thay đổi sau khi mở)**: Khi trang đích ban đầu ngắn (đang hiển thị trạng thái tải) rồi mới mở rộng chiều cao sau khi dữ liệu thực từ hệ thống trả về, vị trí hiển thị vẫn phải giữ ở đầu trang, không bị trượt xuống giữa trang sau khi dữ liệu hiển thị xong.
- **Chuyển hướng tự động (Redirect) hoặc chuyển trang sau khi đăng nhập / đăng xuất**: Khi hệ thống tự động chuyển hướng người dùng (ví dụ: từ trang yêu cầu đăng nhập sang trang Đăng nhập, hoặc từ trang Đăng nhập về trang đích sau khi xác thực thành công), trang đích cuối cùng vẫn phải hiển thị từ đầu trang.
- **Thao tác trên thiết bị di động có thanh địa chỉ co giãn**: Trên trình duyệt di động (iOS Safari, Android Chrome), khi thanh địa chỉ thu gọn do người dùng đã cuộn sâu ở trang trước, việc chuyển trang vẫn phải đưa đúng phần đầu trang hiển thị rõ ràng mà không bị che khuất nội dung mở đầu.

---

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Hệ thống PHẢI tự động đưa khung nhìn về đúng đầu trang mỗi khi người dùng di chuyển sang một trang khác (đường dẫn trang thay đổi) trên toàn bộ cổng Khách hàng (bao gồm Trang chủ, Danh sách khách sạn, Chi tiết khách sạn, Đặt phòng, Xác nhận, Đơn của tôi, Ví ưu đãi, Danh sách yêu thích, Hồ sơ cá nhân, Trung tâm thông báo và các trang Xác thực).
- **FR-002**: Hệ thống PHẢI tự động đưa vùng nội dung chính về đúng đầu trang mỗi khi nhân sự di chuyển giữa các màn hình trong cả 4 phân hệ quản trị và vận hành (Quản trị Hệ thống, Quản trị Chuỗi, Quản lý Khách sạn, Lễ tân), bất kể giao diện sử dụng cuộn toàn cửa sổ hay vùng cuộn nội bộ.
- **FR-003**: Hệ thống PHẢI giữ nguyên khả năng điều hướng tới đúng vị trí mục tiêu khi liên kết có chỉ định mục neo cụ thể trong trang đích, không được ghi đè kéo ngược về đầu trang trong trường hợp này.
- **FR-004**: Khi người dùng sử dụng nút Quay lại (Back) hoặc Đi tiếp (Forward) của trình duyệt (`Q1: B`), hệ thống PHẢI khôi phục lại vị trí cuộn trước đó của trang tương ứng (áp dụng cho cả khung nhìn toàn trang ở cổng Khách hàng lẫn vùng nội dung cuộn độc lập ở 4 phân hệ Quản trị/Lễ tân); chỉ cuộn lên đầu trang đối với lượt điều hướng đi tới trang mới.
- **FR-005**: Khi người dùng thao tác trên cùng một trang (`Q2: A`), hệ thống PHẢI tự động đưa lên đầu trang (hoặc đầu vùng nội dung chính) khi người dùng chuyển trang phân trang (Pagination), đồng thời PHẢI giữ nguyên vị trí cuộn hiện tại khi người dùng thay đổi bộ lọc, tiêu chí sắp xếp hoặc tìm kiếm nội trang.
- **FR-006**: Việc đưa về đầu trang khi chuyển trang PHẢI diễn ra tức thì (không có độ trễ trượt chậm gây cảm giác giật hoặc làm lộ phần giữa/cuối trang đích trước khi kéo lên).
- **FR-007**: Khi trang đích thực hiện chuyển hướng tự động (như chuyển sang trang đăng nhập hoặc điều hướng sau đăng nhập/đăng xuất) hoặc tải dữ liệu bất đồng bộ làm thay đổi chiều cao trang, người dùng vẫn PHẢI được giữ ở vị trí đầu trang sau khi chuyển trang hoàn tất.
- **FR-008**: Cơ chế cuộn lên đầu trang PHẢI hoạt động đồng nhất trên cả thiết bị máy tính và thiết bị di động, đồng thời không làm ảnh hưởng đến các tính năng hiện có (như hộp thoại xác nhận, thông báo nổi, giữ phiên tìm kiếm hay dữ liệu biểu mẫu).

---

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: **100%** lượt điều hướng đi tới trang mới trên cổng Khách hàng và cả 4 phân hệ Quản trị/Lễ tân bắt đầu hiển thị ngay tại đầu trang (vị trí cuộn bằng `0`) trong vòng dưới `100 mili-giây` kể từ khi trang đích xuất hiện.
- **SC-002**: **0 trường hợp** người dùng chuyển từ giữa/cuối trang Chi tiết khách sạn sang trang Thông tin đặt phòng (trên cả máy tính và điện thoại) bị kẹt ở giữa hoặc cuối biểu mẫu đặt phòng.
- **SC-003**: **100%** lượt bấm nút Quay lại (Back) từ trang chi tiết về trang danh sách trước đó khôi phục lại vị trí cuộn cũ (sai lệch không quá chiều cao 1 thẻ mục khi dữ liệu không đổi), và **100%** thao tác chuyển trang phân trang đưa người dùng về đầu danh sách/đầu trang mới.
- **SC-004**: **100%** liên kết có mục neo cụ thể vẫn đưa người dùng tới đúng khu vực mục tiêu mà không bị kéo ngược lên đầu trang, và **0 lỗi hồi quy** đối với các luồng điều hướng hiện hành (đăng nhập/đăng xuất, bảo toàn tìm kiếm, điều hướng sâu từ chuông thông báo, lọc nội trang và mở hộp thoại chi tiết).

---

## Assumptions

- Tính năng áp dụng thống nhất trên toàn bộ giao diện web của **Booking Hotel** (cả cổng Khách hàng công khai lẫn 4 phân hệ Quản trị và Lễ tân), không yêu cầu thay đổi cơ sở dữ liệu hay quy trình nghiệp vụ phía máy chủ.
- Không sinh thêm văn bản hiển thị mới trên giao diện người dùng (nếu có thông báo hay kiểm thử liên quan thì vẫn tuân thủ tuyệt đối quy chuẩn song ngữ Việt – Anh và không sử dụng chữ cứng theo Hiến pháp dự án).
- Hành vi đưa lên đầu trang áp dụng khi chuyển trang trong cùng tab trình duyệt; các liên kết mở sang tab mới (như mở trang Chi tiết khách sạn ở tab mới theo `RM-014`) vốn đã tự mở ở đầu trang theo chuẩn trình duyệt.
- Trải nghiệm ưu tiên chuyển vị trí cuộn tức thì thay vì hoạt ảnh cuộn chậm để tối ưu tốc độ thao tác và tránh gây khó chịu thị giác cho người dùng trên cả máy tính và điện thoại.

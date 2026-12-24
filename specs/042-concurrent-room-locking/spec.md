# Đặc Tả Chức Năng: Xử Lý Khóa Phòng Đồng Thời & Chống Đặt Trùng (RM-042)

**Nhánh / Thư mục tính năng:** `042-concurrent-room-locking`  
**Ngày tạo:** 2026-12-23  
**Trạng thái:** Implemented (Verified 2026-12-23 — `Q1: A`, `Q2: A`, `Q3: A`)  
**Mã Roadmap:** `RM-042`  
**Wave:** Wave 1 — Vận hành nâng cao (All-in-One OTA + Integrated PMS)  
**Priority:** P1  
**Nguồn yêu cầu:** `/speckit.specify RM-042` — Thiết kế cơ chế **Xử lý khóa phòng đồng thời & chống đặt trùng (Concurrent Room Locking & Anti-Overbooking)** trên **Booking Hotel**.

---

## 1. Tổng Quan (Overview)

### 1.1. Bối Cảnh & Vấn Đề Nghiệp Vụ

Trên nền tảng **Booking Hotel**, nhiều tác nhân có thể cùng truy cập và thay đổi tồn kho của cùng một hạng phòng hoặc cùng một phòng vật lý tại cùng một thời điểm:
- **Nhiều khách hàng cùng đặt những phòng cuối cùng** của cùng một hạng phòng trong cùng khoảng ngày lưu trú.
- **Khách hàng đang điền thông tin đặt phòng** trong khi khách khác hoặc Lễ tân/Quản lý thực hiện đặt phòng, gia hạn lưu trú, thêm phòng hoặc đóng bảo trì phòng.
- **Hai nhân viên Lễ tân cùng thao tác gán hoặc Check-in chung một phòng vật lý** cho hai đơn đặt phòng khác nhau trên sơ đồ phòng.

Hiện tại, cơ chế bảo vệ đồng thời mới chỉ dừng ở mức khóa tạm trong bộ nhớ của một tiến trình đơn lẻ và chưa có cơ chế **giữ phòng tạm thời có thời hạn (Soft Hold)** trong lúc khách đang hoàn tất thông tin đặt phòng. Điều này dẫn tới:
1. Nguy cơ **đặt vượt số lượng phòng thực tế (overbooking)** khi hệ thống chạy nhiều tiến trình hoặc có nhiều yêu cầu chạm tồn kho song song.
2. Trải nghiệm gián đoạn khi khách đã điền toàn bộ thông tin, áp mã ưu đãi xong nhưng bấm xác nhận mới phát hiện người khác vừa lấy mất phòng cuối cùng.
3. Rủi ro xung đột khi hai Lễ tân cùng gán chung một phòng vật lý hoặc thao tác chồng chéo với tác vụ tự động nền (hết hạn thanh toán, Auto No-Show).

### 1.2. Mục Tiêu & Phạm Vi Đã Chốt

1. **Chống đặt trùng tuyệt đối vượt phạm vi một tiến trình (`Q3: A`):** Nâng cấp cơ chế khóa tồn kho sang **khóa độc quyền mức CSDL (`SQL Server sp_getapplock`)** kết hợp **kiểm soát đồng thời lạc quan (Optimistic Concurrency)** trên CSDL sẵn có (không cần Redis), có ngưỡng chờ tối đa (`10 giây`), tự nhả khóa an toàn nếu transaction rollback hoặc tiến trình gặp sự cố, bao phủ toàn bộ điểm ghi tồn kho (đặt phòng, giữ/nhả phòng, gia hạn, thêm phòng, gán phòng vật lý, đóng bảo trì, Auto No-Show).
2. **Giữ phòng tạm thời 10 phút khi đặt phòng + nối tiếp 15 phút thanh toán (`Q1: A`):** Ngay khi khách bước vào trang Đặt phòng (`/booking`), hệ thống tự động cấp **phiên giữ phòng tạm thời (Soft Hold) với thời hạn 10 phút** kèm đồng hồ đếm ngược theo giờ máy chủ. Khi khách bấm Xác nhận đặt phòng thành công, giữ phòng được chuyển đổi nguyên tử sang đơn `Booking` chính thức (nếu là đơn trả trước `PendingPayment` thì nối tiếp liền mạch sang **15 phút Payment Hold** hiện hành mà không tạo khe hở hoặc trừ trùng tồn kho).
3. **Giới hạn tối đa 1 phiên giữ phòng / khách hàng chống giữ chỗ ảo (`Q2: A`):** Mỗi tài khoản khách hàng chỉ được giữ **tối đa 1 phiên giữ phòng đang hoạt động tại một thời điểm** — tải lại (F5) cùng trang đặt phòng sẽ tái sử dụng phiên hiện tại (giữ nguyên mốc hết hạn), còn khi mở đặt một khách sạn / hạng phòng / khoảng ngày khác thì hệ thống **tự động nhả phiên cũ** và cấp phiên mới.
4. **Bảo vệ khóa phòng vật lý đồng thời phía Lễ tân:** Chặn triệt để trường hợp 2 nhân viên Lễ tân cùng gán hoặc Check-in 1 phòng vật lý cho 2 đơn có lịch giao nhau, kèm thông báo xung đột rõ ràng và tự động cập nhật sơ đồ phòng.
5. **Đồng bộ thời gian thực & Kiểm chứng đồng thời:** Cập nhật số phòng trống tức thì qua kênh thời gian thực hiện có (`RM-029`) khi phòng được giữ/nhả/đặt và kiểm chứng bằng bộ kịch bản kiểm thử song song mô phỏng nhiều yêu cầu chạm phòng cuối cùng.

---

## 2. Kịch Bản Người Dùng & Kiểm Thử (User Scenarios & Testing)

### User Story 1 — Nhiều Khách Hàng Cùng Đặt Phòng Cuối Cùng Không Bao Giờ Bị Đặt Trùng (Priority: P1)

Là **Khách sạn và Khách hàng** trên **Booking Hotel**, khi một hạng phòng chỉ còn đúng **1 phòng trống** cho khoảng ngày `01/01 – 03/01` và có **nhiều khách hàng bấm đặt đồng thời**, tôi muốn hệ thống chỉ cho phép **duy nhất 1 khách hàng** giữ/đặt thành công và thông báo rõ ràng, lịch sự cho những khách hàng còn lại để tuyệt đối không xảy ra tình trạng bán quá số phòng thực có (overbooking).

**Why this priority:** Đảm bảo tính toàn vẹn cốt lõi của tồn kho đặt phòng; một lỗi overbooking gây thiệt hại trực tiếp về uy tín, tài chính và vận hành tại quầy Lễ tân.

**Independent Test:** Chuẩn bị một hạng phòng chỉ còn đúng `1` phòng khả dụng cho khoảng ngày chọn; gửi đồng thời nhiều yêu cầu giữ phòng / tạo đơn đặt phòng song song cho cùng hạng phòng và khoảng ngày đó → kết quả luôn có **đúng 1 yêu cầu thành công**, toàn bộ yêu cầu còn lại nhận thông báo hết phòng rõ ràng, tổng số phòng đã đặt + đang giữ không bao giờ vượt quá tổng số phòng khả dụng.

**Acceptance Scenarios:**

1. **Given** hạng phòng Deluxe chỉ còn đúng `1` phòng trống trong khoảng `01/01 – 03/01`, **When** Khách A và Khách B cùng gửi yêu cầu chốt đơn tại cùng một thời điểm (cách nhau vài mili-giây), **Then** chỉ duy nhất 1 người tạo đơn thành công; người còn lại nhận thông báo phòng không còn trống (song ngữ VI/EN) và tuyệt đối không phát sinh đơn thứ 2.
2. **Given** hạng phòng Deluxe chỉ còn đúng `2` phòng trống, **When** Khách A đặt `2` phòng đồng thời với Khách B đặt `1` phòng cho cùng khoảng ngày, **Then** chỉ 1 trong 2 yêu cầu được chấp nhận; nếu Khách A thành công thì số phòng còn lại bằng `0` và yêu cầu của Khách B bị từ chối.
3. **Given** Khách A đang đặt phòng ở khoảng `01/01 – 03/01` và Khách C đặt cùng hạng phòng ở khoảng `03/01 – 05/01` (không trùng đêm lưu trú), **When** cả hai thao tác đồng thời, **Then** cả hai đều thành công vì không xung đột đêm ở.
4. **Given** hệ thống gặp tải tranh chấp cao khiến một yêu cầu chờ khóa quá ngưỡng thời gian quy định, **When** hết thời gian chờ khóa, **Then** hệ thống trả thông báo hệ thống đang bận / phòng đang được xử lý bởi giao dịch khác để người dùng thử lại, không treo vô hạn và không làm hỏng dữ liệu.

---

### User Story 2 — Giữ Phòng Tạm Thời Có Đếm Ngược Khi Khách Đang Điền Thông Tin Đặt Phòng (Priority: P1)

Là **Khách hàng** đang điền thông tin và chọn ưu đãi trên trang Đặt phòng, tôi muốn phòng tôi đã chọn được giữ tạm trong thời gian quy định kèm bộ đếm ngược trực quan để tôi yên tâm hoàn tất thông tin mà không lo bị người khác lấy mất giữa chừng; đồng thời nếu tôi thoát ra hoặc hết giờ thì phòng phải tự động trả lại cho khách khác.

**Why this priority:** Trực tiếp bảo vệ trải nghiệm chuyển đổi ở bước cuối cùng của phễu đặt phòng, đồng thời đảm bảo tồn kho không bị kẹt vĩnh viễn khi khách bỏ dở.

**Independent Test:** Với hạng phòng còn đúng `1` phòng trống: Khách A bước vào trang Đặt phòng → nhìn thấy thanh đếm ngược giữ phòng; Khách B tải lại trang chi tiết khách sạn cho cùng khoảng ngày → thấy `0` phòng trống; khi Khách A hoàn tất chốt đơn → giữ phòng chuyển sang đơn đặt phòng chính thức mà không bị tính trùng thành 2 phòng; hoặc khi phiên giữ phòng của Khách A hết giờ / bị hủy → số phòng trống tự động khôi phục lại `1` cho Khách B.

**Acceptance Scenarios:**

1. **Given** hạng phòng còn `1` phòng trống và Khách A bấm chọn đặt phòng để vào bước nhập thông tin, **When** hệ thống khởi tạo phiên đặt phòng, **Then** hệ thống tạo 1 bản ghi giữ phòng tạm thời có thời hạn xác định, hiển thị thanh đếm ngược thời gian giữ phòng trên giao diện đặt phòng và trừ tạm `1` phòng khỏi tồn kho hiển thị với khách khác.
2. **Given** Khách A đang có phiên giữ phòng còn hiệu lực và bấm **Xác nhận đặt phòng**, **When** máy chủ xử lý tạo đơn, **Then** hệ thống tính chính phiên giữ phòng của Khách A vào phần tồn kho được phép chuyển đổi (không tự chặn chính mình), chuyển trạng thái giữ phòng sang **Đã chuyển thành đơn** và tạo đơn đặt phòng nguyên tử.
3. **Given** Khách A đang giữ `1` phòng cho khoảng `01/01 – 03/01`, **When** Khách A đổi ngày lưu trú sang `02/01 – 04/01` ngay trên trang đặt phòng, **Then** hệ thống kiểm tra tồn kho khoảng ngày mới, nếu còn phòng thì cập nhật phiên giữ phòng sang ngày mới và nhả ngay đêm `01/01`; nếu ngày mới hết phòng thì giữ nguyên phiên giữ phòng cũ và thông báo cho khách.
4. **Given** phiên giữ phòng của Khách A còn dưới ngưỡng cảnh báo (ví dụ dưới `2` phút) hoặc vừa hết giờ (`00:00`), **When** đồng hồ chạm mốc, **Then** giao diện đổi trạng thái cảnh báo trực quan; khi hết giờ, nút xác nhận đặt phòng bị khóa và hiển thị tùy chọn **Giữ lại phòng** (kiểm tra lại tồn kho thực tế) hoặc **Quay lại chọn phòng khác**.
5. **Given** Khách A bỏ dở trình duyệt hoặc bấm quay lại không đặt nữa, **When** khách chủ động thoát hoặc phiên giữ phòng quá thời hạn, **Then** hệ thống (và tác vụ nền dọn giữ phòng quá hạn) chuyển phiên giữ phòng sang trạng thái **Đã nhả / Hết hạn**, hoàn trả ngay số lượng phòng vào tồn kho mở bán và phát tín hiệu cập nhật thời gian thực.

---

### User Story 3 — Bảo Vệ Chống Xung Đột Giữa Đặt Phòng Trực Tuyến, Lễ Tân & Quản Lý Đóng Phòng (Priority: P1)

Là **Nhân viên Lễ tân và Quản lý khách sạn**, khi tôi đang gán phòng vật lý cho khách Check-in, gia hạn lưu trú, thêm phòng cho khách đang ở hoặc đóng bảo trì một phòng, tôi muốn hệ thống bảo vệ đồng thời cả mức hạng phòng lẫn mức phòng vật lý để không bao giờ gán trùng 1 phòng cho 2 đơn hoặc đóng phòng đang bị xung đột mà không có kiểm soát.

**Why this priority:** Mô hình All-in-One OTA + PMS đòi hỏi tồn kho bán online và thao tác vận hành tại quầy Lễ tân phải tuyệt đối nhất quán trên cùng một nguồn dữ liệu.

**Independent Test:** Hai tài khoản Lễ tân cùng mở màn hình gán phòng cho 2 đơn đặt phòng khác nhau có lịch lưu trú trùng nhau và cùng chọn phòng vật lý `P101` bấm xác nhận đồng thời → đúng 1 đơn gán thành công phòng `P101`, đơn còn lại nhận thông báo phòng `P101` vừa được gán cho đơn khác và sơ đồ phòng tự làm mới trạng thái mới nhất.

**Acceptance Scenarios:**

1. **Given** phòng vật lý `P101` đang trống trong khoảng `01/01 – 03/01`, **When** Lễ tân 1 và Lễ tân 2 cùng gán hoặc Check-in phòng `P101` cho 2 đơn khác nhau có khoảng thời gian giao nhau tại cùng một thời điểm, **Then** chỉ 1 thao tác thành công; thao tác còn lại bị từ chối với thông báo phòng vật lý đã có lịch trùng và giao diện tự làm mới danh sách phòng trống.
2. **Given** hạng phòng chỉ còn `1` phòng trống, **When** Khách A đặt phòng trực tuyến đồng thời với Lễ tân thực hiện Gia hạn lưu trú (`RM-017`) hoặc Thêm phòng (`RM-021`) trên cùng hạng phòng & đêm đó, **Then** hệ thống tuần tự hóa 2 yêu cầu trên cùng khóa hạng phòng, chỉ 1 giao dịch thành công và tuyệt đối không vượt tổng số phòng thực tế của hạng phòng.
3. **Given** hạng phòng chỉ còn `1` phòng khả dụng, **When** Khách A đang chốt đơn đồng thời với Quản lý đóng bảo trì phòng vật lý cuối cùng (`RM-010`), **Then** hệ thống xử lý tuần tự không gây dữ liệu mâu thuẫn giữa số phòng mở bán và số đơn đã xác nhận.

---

### User Story 4 — Chống Lạm Dụng Giữ Chỗ Ảo & Tải Lại Trang Không Mất Phiên Giữ Phòng (Priority: P2)

Là **Khách hàng và Chủ khách sạn**, tôi muốn khi khách lỡ bấm tải lại trang (F5) trên màn hình Đặt phòng thì phiên giữ phòng hiện tại vẫn được giữ nguyên (không bị tính thành 2 lần giữ phòng), đồng thời một người không thể mở hàng loạt tab để giữ hết phòng của khách sạn gây thất thoát doanh thu.

**Why this priority:** Ngăn chặn lỗi tự chặn chính mình khi F5 và bảo vệ khách sạn khỏi hành vi giữ phòng ảo (hoarding / denial-of-inventory).

**Independent Test:** Khách A vào trang Đặt phòng cho phòng cuối cùng, nhấn F5 tải lại trang → vẫn thấy phiên giữ phòng cũ với thời gian đếm ngược tiếp nối chính xác từ máy chủ (không báo hết phòng do tự chặn mình); khi Khách A mở tab khác chọn phòng/ngày khác → quy tắc giới hạn giữ phòng theo tài khoản được áp dụng đúng chuẩn.

**Acceptance Scenarios:**

1. **Given** Khách A đang giữ `1` phòng cuối cùng trên trang Đặt phòng, **When** Khách A bấm F5 tải lại trang với cùng lựa chọn phòng và ngày, **Then** hệ thống nhận diện phiên giữ phòng đang hoạt động của chính Khách A, không trừ thêm phòng thứ 2 và hiển thị đúng thời gian còn lại từ máy chủ.
2. **Given** Khách A bấm đúp nút **Xác nhận đặt phòng** liên tiếp (nhấn 2 lần nhanh), **When** máy chủ nhận 2 yêu cầu cùng khóa chống lặp (Idempotency), **Then** chỉ tạo duy nhất 1 đơn đặt phòng, chỉ chuyển đổi phiên giữ phòng 1 lần và trả về cùng kết quả đơn đã tạo.
3. **Given** Khách A đã có phiên giữ phòng đang hoạt động và mở đặt một hạng phòng / khách sạn khác, **When** yêu cầu giữ phòng mới được gửi lên, **Then** hệ thống thực thi đúng chính sách giới hạn số phiên giữ phòng đồng thời trên mỗi tài khoản (`Q2`) để không thể khóa cạn tồn kho ảo.

---

### Trường Hợp Biên (Edge Cases)

- **Chuyển đổi Hold sang Đơn Trả Trước (`PendingPayment`):** Ngay khi đơn được tạo trong cùng vùng khóa, Hold chuyển sang trạng thái `Converted` và đơn `PendingPayment` bắt đầu giữ chỗ theo chính sách 15 phút chờ thanh toán hiện có — tuyệt đối không tính trùng tồn kho (vừa tính Hold vừa tính Booking) và không có khoảng trống hở giữa lúc nhả Hold và lúc tạo Booking.
- **Khách để máy ngủ / lệch đồng hồ trình duyệt:** Mọi mốc hết hạn (`ExpiresAt`) được quyết định 100% theo đồng hồ máy chủ (UTC); giao diện tính số giây còn lại dựa trên thời gian máy chủ trả về, và nếu máy chủ xác nhận Hold đã hết hạn khi bấm Xác nhận đặt phòng thì tự động kiểm tra xem phòng còn trống không hoặc từ chối rõ ràng.
- **Lỗi giữa chừng trong Transaction (rollback):** Nếu tạo đơn thất bại do đổi giá, lỗi mã khuyến mãi hoặc lỗi CSDL, khóa mức hệ thống luôn được giải phóng ngay lập tức (không bao giờ treo khóa), và nếu Hold vẫn còn hạn thì giữ nguyên để khách sửa thông tin/mã khuyến mãi và bấm lại.
- **Lễ tân thao tác gán nhiều phòng (`RoomsCount > 1`):** Khi một thao tác cần khóa nhiều phòng vật lý cùng lúc, hệ thống luôn lấy khóa theo thứ tự ID tăng dần tất định để triệt tiêu hoàn toàn nguy cơ deadlock chéo (`A chờ B, B chờ A`).
- **Tác vụ nền dọn Hold hết hạn chạy song song với lúc khách vừa bấm Xác nhận ở giây cuối:** Cả tác vụ nền và luồng tạo đơn đều đi qua cùng khóa hạng phòng, đảm bảo chỉ một trong hai xảy ra trước và trạng thái Hold luôn nhất quán.
- **Khách bị đăng xuất hoặc hủy phiên giữa chừng:** Hold tự động hết hạn theo TTL mà không cần phụ thuộc hoàn toàn vào sự kiện đóng tab của trình duyệt.

---

## 3. Yêu Cầu Chức Năng (Functional Requirements)

### Khóa Đồng Thời Mức Hệ Thống (Cross-Process Locking)

- **FR-001 (`Q3: A`):** Hệ thống PHẢI bảo vệ mọi thao tác làm thay đổi tồn kho hạng phòng và phân bổ phòng vật lý bằng cơ chế khóa độc quyền mức CSDL bền vững (**SQL Server Application Lock `sp_getapplock`** hoạt động xuyên nhiều tiến trình/instance, không phụ thuộc Redis) kèm ngưỡng chờ timeout xác định (**mặc định 10 giây**, cấu hình được), trả lỗi xung đột thân thiện khi hết thời gian chờ và tự động giải phóng khóa an toàn khi kết thúc, rollback hoặc tiến trình gặp sự cố.
- **FR-002:** Hệ thống PHẢI áp dụng thứ tự lấy khóa tất định (deterministic lock ordering: khóa Hạng phòng → khóa Phòng vật lý theo thứ tự mã định danh tăng dần → khóa Đơn đặt phòng) trên toàn bộ các điểm ghi tồn kho (đặt phòng khách hàng, giữ/nhả phòng, gán/đổi phòng vật lý, check-in, gia hạn lưu trú, thêm phòng, đóng/bảo trì phòng, hết hạn thanh toán và tự động No-Show) để chống deadlock tuyệt đối.
- **FR-003:** Hệ thống PHẢI bảo vệ bổ sung bằng kiểm soát đồng thời lạc quan (Concurrency Token) trên phân bổ phòng vật lý và đơn đặt phòng; khi hai Lễ tân cùng gán/check-in 1 phòng vật lý cho 2 đơn trùng lịch, chỉ 1 giao dịch thành công và giao dịch còn lại nhận lỗi xung đột có mã lỗi chuẩn song ngữ.

### Giữ Phòng Tạm Thời Có Thời Hạn (Checkout Room Hold)

- **FR-004 (`Q1: A`):** Ngay khi khách hàng bước vào bước đặt phòng (`/booking`), hệ thống PHẢI tự động kiểm tra tồn kho và cấp một **phiên giữ phòng tạm thời (`RoomInventoryHold`) với thời hạn 10 phút** (cấu hình được theo giờ máy chủ UTC). Khi khách bấm Xác nhận đặt phòng thành công, phiên giữ phòng được chuyển đổi nguyên tử sang `Booking` chính thức; nếu đơn áp dụng thanh toán trực tuyến (`PendingPayment`), đơn tiếp nối liền mạch chính sách **Payment Hold 15 phút** hiện hành mà không để hở tồn kho hay tính trùng số phòng.
- **FR-005 (`Q2: A`):** Hệ thống PHẢI áp dụng giới hạn **tối đa 1 phiên giữ phòng đang hoạt động trên mỗi tài khoản khách hàng** tại một thời điểm:
  - Nếu khách tải lại (F5) trang đặt phòng với **cùng** khách sạn, hạng phòng, khoảng ngày và số lượng phòng trong lúc phiên còn hạn → tái sử dụng đúng phiên giữ phòng đang hoạt động (giữ nguyên mốc `ExpiresAt`, không gia hạn vô tận và không trừ thêm lần 2).
  - Nếu khách mở luồng đặt phòng mới cho khách sạn / hạng phòng / khoảng ngày / số phòng khác → hệ thống tự động nhả phiên giữ phòng cũ (`Released`) và cấp phiên giữ phòng mới (chỉ cấp mới nếu lựa chọn mới còn đủ phòng; trong trường hợp đổi ngày trực tiếp trên cùng trang `/booking` mà ngày mới hết phòng thì vẫn bảo toàn phiên cũ theo `FR-007`).
- **FR-006:** Mọi phép tính số phòng trống trên toàn hệ thống (tìm kiếm khách sạn, trang chi tiết khách sạn, chuẩn bị đặt phòng, chốt đơn, gia hạn lưu trú và thêm phòng bên Lễ tân) PHẢI trừ đi số lượng phòng đang nằm trong các phiên giữ phòng còn hiệu lực (`Active` và chưa quá `ExpiresAt`), nhưng **loại trừ chính phiên giữ phòng của người dùng đang thực hiện chốt đơn hoặc cập nhật lịch của chính họ**.
- **FR-007:** Khi khách hàng đổi ngày lưu trú hoặc số phòng ngay trong luồng đặt phòng, hệ thống PHẢI thẩm định tồn kho mới và cập nhật nguyên tử phiên giữ phòng hiện tại; nếu khoảng ngày mới không đủ phòng thì bảo toàn phiên giữ phòng cũ và thông báo rõ.
- **FR-008:** Khi khách hàng bấm **Xác nhận đặt phòng**, trong cùng vùng khóa hạng phòng và giao dịch nguyên tử, hệ thống PHẢI chuyển trạng thái phiên giữ phòng sang **Đã chuyển đổi** gắn với mã đơn vừa tạo (tránh tính trùng tồn kho và tránh khe hở thời gian cho giao dịch khác chen ngang).
- **FR-009:** Hệ thống PHẢI hỗ trợ nhả phòng chủ động khi khách rời trang/hủy giữ phòng VÀ có tác vụ nền định kỳ (Background Worker) tự động chuyển các phiên giữ phòng quá hạn sang trạng thái **Hết hạn**, trả phòng ngay lập tức về kho mở bán.

### Trải Nghiệm Người Dùng, Đồng Bộ Thời Gian Thực & Song Ngữ

- **FR-010:** Giao diện trang Đặt phòng khách hàng (chuẩn Concept **Booking Hotel**: Đỏ sẫm `#990000`, Đen `#000000`, Nền Trắng `#FFFFFF`) PHẢI hiển thị rõ ràng trạng thái giữ phòng và đồng hồ đếm ngược theo mốc thời gian máy chủ (nếu bật Soft Hold), đổi cảnh báo trực quan khi sắp hết giờ, khóa thao tác chốt đơn khi hết giờ kèm nút **Giữ lại phòng** hoặc **Quay lại chọn phòng khác**.
- **FR-011:** Khi phiên giữ phòng được cấp mới, nhả chủ động, hết hạn hoặc chuyển thành đơn đặt phòng, hệ thống PHẢI phát sự kiện đồng bộ thời gian thực tới nhóm khách sạn tương ứng (`RM-029`) để giao diện danh sách phòng, trang chi tiết khách sạn và màn hình Lễ tân phản ánh số phòng trống mới nhất không cần tải lại trang.
- **FR-012:** Toàn bộ thông báo trạng thái giữ phòng, đếm ngược, cảnh báo hết giờ và lỗi xung đột khóa phòng đồng thời PHẢI được bản địa hóa đầy đủ cả **Tiếng Việt và Tiếng Anh** (0 văn bản cứng, đúng tên thương hiệu **Booking Hotel**).

### Thực Thể Nghiệp Vụ Chính (Key Entities)

- **Phiên Giữ Phòng Tạm Thời (`RoomInventoryHold`):** Lưu trữ yêu cầu giữ tạm số lượng phòng của một khách hàng trong thời gian đặt phòng, gồm: định danh khách sạn, hạng phòng, ngày nhận/trả phòng, số phòng giữ, khách hàng sở hữu, khóa phiên, trạng thái vòng đời (*Đang giữ / Đã chuyển thành đơn / Đã nhả / Hết hạn*), thời điểm hết hạn theo giờ máy chủ và mã đơn liên kết (khi đã chuyển đổi).
- **Tài Nguyên Khóa Đồng Thời (Inventory Lock Scope):** Phạm vi khóa logic phân tầng theo *(Khách sạn + Hạng phòng)* cho tồn kho số lượng phòng, *(Khách sạn + Phòng vật lý)* cho phân bổ phòng cụ thể, và *(Đơn đặt phòng)* cho thay đổi vòng đời đơn.

---

## 4. Tiêu Chí Thành Công (Success Criteria)

### Kết Quả Đo Lường Được (Measurable Outcomes)

- **SC-001 (Zero Overbooking Under Contention):** Trong kịch bản mô phỏng **10 luồng đồng thời** cùng đặt **1 phòng cuối cùng** của một hạng phòng, tỷ lệ đặt vượt số lượng phòng phải bằng **0%** (luôn có đúng **1** đơn thành công và **9** yêu cầu bị từ chối sạch sẽ với thông báo hết phòng hợp lệ).
- **SC-002 (Zero Double Physical Room Assignment):** Trong kịch bản mô phỏng nhiều Lễ tân cùng gán **1 phòng vật lý** cho 2 đơn có lịch lưu trú trùng nhau tại cùng một thời điểm, **100%** các lần chạy chỉ có đúng **1** đơn được gán thành công, không phát sinh 2 phân bổ hoạt động trùng thời gian trên cùng phòng vật lý.
- **SC-003 (Timely Hold Release):** Khi phiên giữ phòng hết hạn hoặc khách chủ động hủy, phòng bị giữ tạm được giải phóng và mở bán lại cho khách khác trong vòng **tối đa 30–60 giây** (tức thì nếu nhả chủ động hoặc kiểm tra theo `ExpiresAt` thời gian thực).
- **SC-004 (Lock Performance & Stability):** Trong điều kiện hoạt động bình thường không tranh chấp, chi phí lấy/nhả khóa bổ sung không làm thời gian phản hồi chốt đơn tăng quá **100 ms** và **0%** trường hợp xảy ra deadlock trong toàn bộ bộ kiểm thử tự động đồng thời.
- **SC-005 (i18n & UX Clarity):** 100% thông báo giữ phòng, đếm ngược, hết giờ giữ phòng và lỗi xung đột đồng thời hiển thị chính xác song ngữ Việt – Anh và tuân thủ chuẩn giao diện **Booking Hotel**.

---

## 5. Giả Định & Phụ Thuộc (Assumptions & Dependencies)

### Giả Định (Assumptions)
- Toàn bộ khách hàng cần đăng nhập tài khoản Khách hàng (`Customer`) trước khi bước vào trang Đặt phòng (`/booking`), phù hợp với luồng đặt phòng hiện hành (`RM-015`).
- Đơn đặt phòng trả trước (`PendingPayment`) tiếp tục kế thừa chính sách tự động hủy sau 15 phút (`RM-016`) ngay sau khi được tạo từ phiên giữ phòng.
- Hệ thống chạy trên CSDL quan hệ SQL Server thông qua ABP Framework 10.7 & EF Core, cho phép dùng cơ chế khóa giao dịch mức CSDL mà không phụ thuộc hạ tầng bên ngoài nếu chọn phương án `Q3: A`.

### Phụ Thuộc (Dependencies)
- `RM-010` (Quản lý phòng & đóng bảo trì phòng), `RM-012` / `RM-018` (Gán phòng vật lý & dòng thời gian Lễ tân), `RM-015` (Trang đặt phòng Khách hàng), `RM-016` (Thanh toán trực tuyến & tự hủy `PendingPayment`), `RM-017` / `RM-021` (Gia hạn & thêm phòng Lễ tân), `RM-025` (Auto No-Show), `RM-029` (SignalR Real-Time Sync).

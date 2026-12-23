# Đặc Tả Chức Năng: Quản Lý Ưu Đãi Toàn Nền Tảng Từ Admin System (RM-040)

**Nhánh / Thư mục tính năng:** `040-platform-promotion-management`  
**Ngày tạo:** 2026-12-22  
**Trạng thái:** Implemented (Verified 2026-12-22)  
**Mã Roadmap:** `RM-040`  
**Wave:** Wave 1 — Vận hành nâng cao (All-in-One OTA + Integrated PMS)  
**Priority:** P1  
**Nguồn yêu cầu:** `/speckit.specify RM-040` — Thiết kế chức năng **Tạo, Xem/Lọc, Chỉnh sửa, Bật/Tắt và Xóa Ưu đãi cho toàn nền tảng** từ không gian quản trị **Admin System (Host)**.

---

## 1. Tổng Quan (Overview)

### 1.1. Bối Cảnh & Nhu Cầu Nghiệp Vụ

Hiện tại nền tảng **Booking Hotel** đã hỗ trợ chủ/quản lý từng cơ sở khách sạn tự tạo chương trình khuyến mãi riêng cho khách sạn mình (`RM-038`) và cho phép khách hàng áp mã giảm giá của khách sạn khi đặt phòng (`RM-039`).

Tuy nhiên, ở cấp độ **Quản trị viên Hệ thống (Admin System / Host)**, đội ngũ vận hành sàn **chưa có công cụ quản trị các chương trình ưu đãi toàn nền tảng** (ví dụ: chiến dịch Siêu Sale lễ Tết, mã chào mừng thành viên mới, ưu đãi tài trợ toàn sàn). Vì vậy, cần xây dựng phân hệ **Quản lý Ưu đãi Nền tảng** độc lập trong cổng quản trị của Admin System để toàn quyền kiểm soát vòng đời các chương trình ưu đãi cấp sàn.

### 1.2. Mục Tiêu & Phạm Vi Đã Chốt

1. **Quản trị trọn vẹn vòng đời Ưu đãi Nền tảng (Admin System Only — `Q1: B`):** Trong đợt `RM-040`, hệ thống tập trung xây dựng đầy đủ nghiệp vụ **Tạo mới, Xem/Tìm kiếm/Lọc, Chỉnh sửa, Tạm ngưng/Kích hoạt lại và Xóa an toàn** tại cổng quản trị Admin System. Luồng Khách hàng áp dụng mã ưu đãi nền tảng khi đặt phòng sẽ được tách sang hạng mục roadmap kế tiếp (tương tự lộ trình `RM-038` → `RM-039`).
2. **Phạm vi áp dụng thống nhất Toàn Nền Tảng (`Q2: C`):** Mọi ưu đãi do Admin System phát hành mặc định áp dụng chung cho **toàn bộ nền tảng** (mọi khách sạn đang hoạt động trên sàn), giúp cấu hình tinh gọn, nhất quán và dễ quản lý ngân sách chiến dịch toàn sàn.
3. **Bảo vệ ranh giới phân quyền tuyệt đối:** Chỉ Quản trị viên Hệ thống (Host) mới được truy cập và thao tác; Quản trị Chuỗi (Tenant Admin), Quản lý Khách sạn (Hotel Manager), Lễ tân (Receptionist) và Khách hàng hoàn toàn không thể xem quản trị, sửa đổi hoặc xóa ưu đãi của nền tảng.
4. **Sẵn sàng cộng dồn độc lập với Khuyến mãi Khách sạn (`Q3: B`):** Ưu đãi Nền tảng được quản lý và lưu trữ tách bạch hoàn toàn với Khuyến mãi cấp cơ sở (`RM-038`), định hướng sẵn sàng cho phép khách hàng **cộng dồn tối đa 1 mã Ưu đãi Nền tảng + 1 mã Khuyến mãi Khách sạn** trên cùng một đơn đặt phòng ở đợt tích hợp khách hàng tiếp theo (tổng thanh toán cuối cùng vẫn đảm bảo ngưỡng tối thiểu `>= 10.000 ₫`).
5. **Bảo toàn lịch sử đối soát tài chính:** Mọi ưu đãi đã phát sinh lượt sử dụng thực tế phải được bảo vệ tính bất biến cho các thông tin cốt lõi và không thể bị xóa gây sai lệch dữ liệu đơn đặt phòng.

### 1.3. Ngoài Phạm Vi Đợt `RM-040` (Out of Scope)

- **Luồng Khách hàng áp dụng / cộng dồn mã ưu đãi nền tảng trên trang đặt phòng (`Q1: B`):** Tách sang hạng mục roadmap tiếp theo; mô hình dữ liệu và quy tắc nghiệp vụ của `RM-040` vẫn thiết kế đầy đủ các trường cần thiết để tích hợp ngay mà không phá vỡ cấu trúc.
- **Nhắm mục tiêu theo từng Chuỗi (Tenant) hoặc từng Cơ sở khách sạn riêng lẻ (`Q2: C`):** Không nằm trong phạm vi `RM-040`; toàn bộ ưu đãi nền tảng áp dụng đồng nhất cho toàn sàn.

---

## 2. Kịch Bản Người Dùng & Kiểm Thử (User Scenarios & Testing)

### User Story 1 — Xem Danh Sách, Theo Dõi Chỉ Số & Lọc Ưu Đãi Nền Tảng (Priority: P1)

Là **Quản trị viên Hệ thống (Admin System)**, tôi muốn truy cập màn hình **Ưu đãi Nền tảng** từ thanh điều hướng của cổng quản trị hệ thống để xem tổng quan số lượng chương trình theo trạng thái thực tế và tìm kiếm/lọc nhanh danh sách ưu đãi.

**Why this priority:** Đây là màn hình trung tâm giúp vận hành sàn nắm rõ toàn bộ các chiến dịch ưu đãi đang chạy, sắp chạy, tạm ngưng hoặc đã hết hạn/hết lượt trên toàn nền tảng trước khi thực hiện mọi thao tác tạo, sửa, xóa.

**Independent Test:** Đăng nhập bằng tài khoản Admin System, mở mục **Ưu đãi Nền tảng** trên menu chính → hiển thị 4 chỉ số tổng quan lấy từ dữ liệu thật (Tổng ưu đãi, Đang diễn ra, Sắp diễn ra, Tạm ngưng / Hết hạn / Hết lượt) và bảng danh sách có phân trang; thử tìm theo tên/mã và lọc theo trạng thái/loại giảm giá → kết quả khớp chính xác 100%.

**Acceptance Scenarios:**

1. **Given** nền tảng có 4 ưu đãi gồm 1 đang diễn ra, 1 sắp diễn ra, 1 tạm ngưng và 1 đã hết hạn, **When** Admin System mở màn hình Quản lý Ưu đãi Nền tảng, **Then** hệ thống hiển thị đầy đủ 4 ưu đãi và 4 thẻ chỉ số tổng quan khớp chính xác từng trạng thái.
2. **Given** danh sách đang có nhiều ưu đãi nền tảng, **When** Admin System nhập từ khóa mã hoặc tên ưu đãi kết hợp chọn bộ lọc trạng thái và loại giảm giá, **Then** bảng chỉ hiển thị các ưu đãi đáp ứng đồng thời mọi điều kiện lọc.
3. **Given** nền tảng chưa có chương trình ưu đãi nào, **When** Admin System mở màn hình, **Then** hệ thống hiển thị trạng thái rỗng minh bạch kèm nút kêu gọi hành động **Tạo ưu đãi nền tảng đầu tiên** (không hiển thị dữ liệu giả).
4. **Given** người dùng đăng nhập bằng vai trò Tenant Admin, Hotel Manager, Receptionist hoặc Khách hàng, **When** cố gắng truy cập màn hình hoặc thực hiện bất kỳ thao tác quản lý ưu đãi nền tảng nào, **Then** hệ thống từ chối truy cập hoàn toàn.

---

### User Story 2 — Tạo Mới Chương Trình Ưu Đãi Toàn Nền Tảng (Priority: P1)

Là **Quản trị viên Hệ thống (Admin System)**, tôi muốn tạo mới một chương trình ưu đãi áp dụng cho toàn nền tảng với mã giảm giá, hình thức giảm (theo phần trăm có trần tối đa hoặc số tiền cố định), khung thời gian hiệu lực, điều kiện áp dụng và hạn mức sử dụng để nhanh chóng triển khai các chiến dịch thúc đẩy đặt phòng toàn sàn.

**Why this priority:** Tạo mới là điểm khởi đầu để phát hành ưu đãi cấp nền tảng cho toàn hệ thống.

**Independent Test:** Mở biểu mẫu Tạo ưu đãi nền tảng, nhập đầy đủ thông tin hợp lệ (mã, tên, loại giảm, mức giảm, ngày bắt đầu/kết thúc, điều kiện, giới hạn lượt dùng) và lưu → ưu đãi xuất hiện ngay trong danh sách với mã được chuẩn hóa in hoa và chỉ số tổng quan cập nhật tức thì.

**Acceptance Scenarios:**

1. **Given** Admin System mở hộp thoại Tạo mới ưu đãi nền tảng, **When** nhập Tên *Siêu Sale Hè 2027*, Mã `bhsale20`, Loại *Phần trăm*, Mức giảm `20%`, Trần giảm tối đa `500.000 ₫`, Thời gian hiệu lực hợp lệ, Đơn tối thiểu `1.000.000 ₫`, Số đêm tối thiểu `2`, Tổng lượt tối đa `500`, Lượt mỗi khách `2` và xác nhận Lưu, **Then** ưu đãi được lưu thành công với mã chuẩn hóa `BHSALE20`, phạm vi *Toàn nền tảng*, hiển thị đúng trạng thái theo ngày hiện tại và tăng tổng số ưu đãi lên 1.
2. **Given** mã `BHSALE20` đã tồn tại trong danh sách ưu đãi nền tảng chưa bị xóa, **When** Admin System tạo mới một ưu đãi nền tảng khác dùng mã `bhsale20` (hoặc có khoảng trắng dư), **Then** hệ thống từ chối và thông báo rõ mã ưu đãi đã tồn tại.
3. **Given** Admin System nhập dữ liệu không hợp lệ (ví dụ: giảm phần trăm > 100%, mức giảm ≤ 0, trần giảm tối đa ≤ 0, ngày kết thúc sớm hơn ngày bắt đầu, số đêm tối thiểu ngoài khoảng 1–30, hoặc số lượt mỗi khách lớn hơn tổng lượt tối đa), **When** bấm Lưu, **Then** hệ thống chặn thao tác và hiển thị thông báo lỗi cụ thể cho từng trường vi phạm.
4. **Given** Admin System muốn tạo mã nhanh, **When** bấm nút **Sinh mã nhanh**, **Then** hệ thống tự điền một mã hợp lệ, dễ đọc và chuẩn hóa in hoa vào ô Mã ưu đãi.

---

### User Story 3 — Chỉnh Sửa & Bật/Tắt Trạng Thái Ưu Đãi Nền Tảng (Priority: P1)

Là **Quản trị viên Hệ thống (Admin System)**, tôi muốn chỉnh sửa thông tin các chương trình ưu đãi đã tạo (như tên, mô tả, mức giảm, gia hạn thời gian, tăng tổng lượt sử dụng, điều kiện áp dụng) hoặc bật/tắt tạm ngưng nhanh chỉ với một thao tác để linh hoạt kiểm soát ngân sách và hiệu quả chiến dịch.

**Why this priority:** Trong quá trình chạy chiến dịch toàn sàn, vận hành thường xuyên cần gia hạn, điều chỉnh hạn mức hoặc tạm ngưng khẩn cấp khi hết ngân sách tài trợ.

**Independent Test:** Chỉnh sửa một ưu đãi chưa có lượt dùng (đổi mã, loại giảm, mức giảm, ngày kết thúc) và một ưu đãi đã có lượt dùng (kiểm tra khóa Mã & Loại giảm giá và chặn đặt tổng lượt thấp hơn lượt đã dùng); thử bấm Tạm ngưng / Kích hoạt → trạng thái và thẻ chỉ số cập nhật chính xác ngay lập tức.

**Acceptance Scenarios:**

1. **Given** một ưu đãi nền tảng chưa phát sinh lượt sử dụng (`UsedCount = 0`), **When** Admin System bấm **Sửa**, thay đổi tên, mã ưu đãi, loại giảm giá, mức giảm hoặc ngày hiệu lực hợp lệ và lưu, **Then** hệ thống cập nhật đầy đủ và giữ nguyên dữ liệu sau khi tải lại trang.
2. **Given** một ưu đãi nền tảng đã phát sinh lượt sử dụng (`UsedCount > 0`), **When** Admin System bấm **Sửa**, **Then** hệ thống khóa không cho thay đổi Mã ưu đãi và Loại giảm giá để bảo toàn lịch sử đối soát; nếu nhập tổng lượt tối đa nhỏ hơn số lượt đã dùng, hệ thống từ chối và báo lỗi rõ ràng; các thông tin cho phép (tên, mô tả, gia hạn ngày kết thúc, tăng tổng lượt, điều kiện đơn/đêm, trạng thái bật/tắt) vẫn cập nhật bình thường.
3. **Given** một ưu đãi đang ở trạng thái *Đang diễn ra*, **When** Admin System bấm **Tạm ngưng**, **Then** ưu đãi lập tức chuyển sang trạng thái *Tạm ngưng* và thẻ chỉ số *Đang diễn ra* giảm 1; khi bấm **Kích hoạt lại**, trạng thái tự động tính lại đúng theo ngày hiện tại và số lượt còn lại.

---

### User Story 4 — Xóa An Toàn Ưu Đãi Nền Tảng (Priority: P1)

Là **Quản trị viên Hệ thống (Admin System)**, tôi muốn xóa các ưu đãi tạo nhầm, bản nháp hoặc chưa từng sử dụng để giữ danh sách quản trị gọn gàng, đồng thời ngăn chặn xóa nhầm các chương trình đã có khách hàng sử dụng nhằm bảo vệ dữ liệu đối soát.

**Why this priority:** Đáp ứng trọn vẹn nghiệp vụ Tạo – Sửa – Xóa trong khi vẫn đảm bảo an toàn tài chính và lịch sử kiểm toán toàn nền tảng.

**Independent Test:** Chọn xóa một ưu đãi chưa có lượt sử dụng và xác nhận trong hộp thoại cảnh báo → ưu đãi biến mất khỏi danh sách và mã cũ có thể tạo lại; kiểm tra ưu đãi đã có lượt sử dụng → nút Xóa bị vô hiệu hóa kèm hướng dẫn dùng Tạm ngưng, đồng thời hệ thống từ chối nếu nhận yêu cầu xóa trực tiếp.

**Acceptance Scenarios:**

1. **Given** một ưu đãi nền tảng chưa có lượt sử dụng nào (`UsedCount = 0`), **When** Admin System bấm **Xóa** và xác nhận trên hộp thoại xác nhận, **Then** ưu đãi bị xóa mềm khỏi hệ thống, biến mất khỏi danh sách quản trị, thẻ chỉ số giảm tương ứng và mã cũ có thể được tái sử dụng cho ưu đãi nền tảng mới.
2. **Given** một ưu đãi nền tảng đã có ít nhất 1 lượt sử dụng (`UsedCount > 0`), **When** Admin System xem thao tác trên hàng ưu đãi hoặc cố tình gửi yêu cầu xóa, **Then** hệ thống chặn xóa, giữ nguyên dữ liệu lịch sử và hướng dẫn chuyển sang trạng thái **Tạm ngưng** thay vì xóa.

---

### Trường Hợp Biên (Edge Cases)

- **Chuẩn hóa mã nhập có ký tự thường hoặc khoảng trắng:** Mã nhập `"  welcome-2027  "` phải tự động chuẩn hóa thành `"WELCOME-2027"` trước khi kiểm tra trùng và lưu.
- **Tái sử dụng mã sau khi xóa mềm:** Một ưu đãi nền tảng chưa dùng bị xóa mềm thì mã đó được phép tạo lại cho chương trình ưu đãi nền tảng mới mà không báo trùng.
- **Đổi loại giảm giá từ Phần trăm sang Số tiền cố định khi sửa ưu đãi chưa dùng:** Hệ thống tự động xóa giá trị trần giảm tối đa cũ để tránh lưu thông tin mâu thuẫn.
- **Ưu đãi hết hạn được gia hạn lại:** Khi Admin System sửa một ưu đãi đang ở trạng thái *Đã hết hạn* bằng cách dời ngày kết thúc sang tương lai và vẫn đang bật hoạt động, trạng thái phải tự động cập nhật lại thành *Đang diễn ra* hoặc *Sắp diễn ra*.
- **Mốc thời gian hiệu lực theo ngày:** Trạng thái *Sắp diễn ra*, *Đang diễn ra*, *Đã hết hạn* luôn được hệ thống tính toán thống nhất theo múi giờ chuẩn của nền tảng (Việt Nam `UTC+7`), không phụ thuộc đồng hồ máy người dùng.
- **Độc lập mã giữa Ưu đãi Nền tảng và Khuyến mãi Khách sạn (`Q3: B`):** Do hai cấp ưu đãi tách bạch hoàn toàn để hỗ trợ cộng dồn riêng biệt (1 mã Nền tảng + 1 mã Khách sạn trên cùng đơn ở đợt tích hợp tiếp theo), việc kiểm tra trùng mã chỉ áp dụng trong phạm vi nhóm Ưu đãi Nền tảng, không gây cản trở hoạt động tạo mã riêng của từng khách sạn và ngược lại.

---

## 3. Yêu Cầu Chức Năng (Functional Requirements)

### Phân Quyền & Ranh Giới Hệ Thống

- **FR-001:** Hệ thống PHẢI bổ sung mục điều hướng **Ưu đãi Nền tảng** trong cổng quản trị của Admin System, tuân thủ đầy đủ nhận diện *Platform Dark Control* (Sidebar đen `#000000`, điểm nhấn Cyan `#00FFFF`, nền nội dung trắng `#FFFFFF`, nhận diện Host tím chàm `#7C3AED`).
- **FR-002:** Hệ thống PHẢI giới hạn toàn bộ quyền xem, tạo, chỉnh sửa, bật/tắt và xóa ưu đãi nền tảng cho duy nhất vai trò **Admin System (Host)**; mọi tài khoản thuộc vai trò khác (Tenant Admin, Hotel Manager, Receptionist, Khách hàng) PHẢI bị từ chối truy cập và thao tác.

### Cấu Hình & Xác Thực Dữ Liệu Ưu Đãi Nền Tảng

- **FR-003:** Hệ thống PHẢI cho phép Admin System tạo mới và cập nhật ưu đãi nền tảng với các thuộc tính:
  - **Tên chương trình** (bắt buộc, tối đa 150 ký tự).
  - **Mã ưu đãi** (bắt buộc, 3–32 ký tự gồm chữ in hoa không dấu `A-Z`, số `0-9`, `-`, `_`; tự chuẩn hóa in hoa và bỏ khoảng trắng hai đầu; duy nhất tuyệt đối trong danh sách ưu đãi nền tảng chưa bị xóa).
  - **Mô tả ngắn** (tùy chọn, tối đa 1.000 ký tự).
  - **Loại giảm giá** (bắt buộc): *Phần trăm (`%`)* hoặc *Số tiền cố định (`VND`)*.
  - **Giá trị giảm** (bắt buộc, `> 0`; nếu là *Phần trăm* thì `<= 100`).
  - **Mức giảm tối đa** (tùy chọn khi chọn *Phần trăm*, phải `> 0`; tự động bỏ trống khi chọn *Số tiền cố định*).
  - **Ngày bắt đầu & Ngày kết thúc hiệu lực** (bắt buộc, ngày kết thúc `>=` ngày bắt đầu).
  - **Điều kiện áp dụng tùy chọn**: Giá trị đơn tối thiểu (`>= 0`), Số đêm lưu trú tối thiểu (`1`–`30`).
  - **Giới hạn lượt sử dụng tùy chọn**: Tổng lượt sử dụng tối đa (`>= 1`, để trống = không giới hạn), Lượt tối đa mỗi khách hàng (`>= 1` và `<=` tổng lượt nếu cả hai cùng được thiết lập).
  - **Trạng thái kích hoạt** (`Đang bật` / `Tạm ngưng`).
- **FR-004 (`Q2: C`):** Mọi Ưu đãi Nền tảng PHẢI mặc định áp dụng cho **Toàn bộ nền tảng** (không yêu cầu chọn từng Chuỗi/Tenant hay từng Cơ sở khách sạn), hiển thị rõ nhãn phạm vi *Toàn nền tảng* trên danh sách và thông tin tóm tắt.
- **FR-005:** Mọi trường bắt buộc trên biểu mẫu PHẢI đánh dấu rõ bằng dấu sao đỏ (`*`) theo đúng chuẩn giao diện dự án (chỉ dấu sao màu đỏ, không in đậm nhãn); toàn bộ xác thực hợp lệ PHẢI được kiểm tra độc lập tại máy chủ (không chỉ kiểm tra ở trình duyệt).

### Vòng Đời Trạng Thái, Sửa, Bật/Tắt & Xóa

- **FR-006:** Hệ thống PHẢI tự động tính toán và hiển thị trạng thái vòng đời thực tế của mỗi ưu đãi theo thứ tự ưu tiên nhất quán (đối chiếu theo ngày hiện tại giờ Việt Nam `UTC+7`):
  1. **Tạm ngưng** (khi cờ kích hoạt đang tắt).
  2. **Đã hết hạn** (khi đang bật và ngày hiện tại lớn hơn ngày kết thúc).
  3. **Đã hết lượt** (khi đang bật và số lượt đã dùng đạt tổng lượt tối đa).
  4. **Sắp diễn ra** (khi đang bật và ngày hiện tại nhỏ hơn ngày bắt đầu).
  5. **Đang diễn ra** (khi đang bật, trong khoảng ngày hiệu lực và còn lượt sử dụng).
- **FR-007:** Khi chỉnh sửa ưu đãi đã phát sinh lượt sử dụng (`UsedCount > 0`), hệ thống PHẢI khóa không cho sửa **Mã ưu đãi** và **Loại giảm giá**, đồng thời không cho đặt **Tổng lượt sử dụng tối đa** thấp hơn số lượt đã dùng.
- **FR-008:** Hệ thống PHẢI cung cấp thao tác **Bật / Tắt nhanh** trực tiếp từ danh sách để Admin System tạm ngưng hoặc kích hoạt lại ưu đãi trong 1 thao tác và cập nhật ngay chỉ số tổng quan.
- **FR-009:** Hệ thống PHẢI cho phép **Xóa mềm** ưu đãi khi chưa có lượt sử dụng (`UsedCount = 0`) sau khi Admin System xác nhận trên hộp thoại cảnh báo, đồng thời cho phép tái sử dụng lại mã đó; và PHẢI **chặn xóa** (kèm hướng dẫn chuyển sang Tạm ngưng) khi ưu đãi đã có lượt sử dụng (`UsedCount > 0`).

### Tra Cứu, Chỉ Số, Tách Bạch Cộng Dồn & Song Ngữ

- **FR-010:** Màn hình quản lý PHẢI hiển thị 4 chỉ số tổng quan lấy từ dữ liệu thật (Tổng ưu đãi nền tảng, Đang diễn ra, Sắp diễn ra, Tạm ngưng / Hết hạn / Hết lượt), hỗ trợ tìm kiếm theo tên/mã, lọc theo trạng thái và loại giảm giá, phân trang, nút sao chép mã nhanh, nút sinh mã nhanh trong biểu mẫu tạo mới và trạng thái rỗng minh bạch.
- **FR-011 (`Q3: B`):** Dữ liệu và định danh của **Ưu đãi Nền tảng** PHẢI được tổ chức tách bạch hoàn toàn với **Khuyến mãi Cơ sở Khách sạn (`RM-038`)**, bảo đảm không ảnh hưởng đến danh sách hay mã khuyến mãi của từng khách sạn, đồng thời sẵn sàng cho nghiệp vụ **cộng dồn tối đa 1 mã Ưu đãi Nền tảng + 1 mã Khuyến mãi Khách sạn** trên cùng một đơn đặt phòng ở đợt tích hợp khách hàng kế tiếp (với ngưỡng thanh toán cuối cùng `>= 10.000 ₫`).
- **FR-012:** Toàn bộ nhãn giao diện, trạng thái, bộ lọc, thông báo thành công và thông báo lỗi PHẢI hỗ trợ đầy đủ song ngữ **Tiếng Việt và Tiếng Anh**, không chứa văn bản cố định cứng hay dữ liệu giả.

### Thực Thể Nghiệp Vụ Chính (Key Entities)

- **Ưu đãi Nền tảng (Platform Promotion):** Chương trình khuyến mãi cấp Host áp dụng cho toàn bộ nền tảng, tách bạch hoàn toàn với Khuyến mãi cơ sở khách sạn (`RM-038`), gồm:
  - Định danh & mô tả: Mã ưu đãi chuẩn hóa duy nhất cấp nền tảng, Tên chương trình, Mô tả ngắn.
  - Quy tắc giảm giá: Loại giảm giá (`Phần trăm` / `Số tiền cố định`), Giá trị giảm, Mức giảm tối đa (khi giảm theo phần trăm).
  - Hiệu lực & điều kiện: Ngày bắt đầu, Ngày kết thúc, Giá trị đơn tối thiểu, Số đêm lưu trú tối thiểu.
  - Kiểm soát sử dụng & vòng đời: Tổng lượt sử dụng tối đa, Lượt tối đa mỗi khách hàng, Số lượt đã sử dụng (`UsedCount`, mặc định `0`, chỉ đọc tại màn hình quản trị), Cờ kích hoạt (`IsActive`), Dấu vết kiểm toán đầy đủ (người tạo, người sửa, thời điểm tạo/sửa và xóa mềm).

---

## 4. Tiêu Chí Thành Công (Success Criteria)

### Kết Quả Đo Lường Được (Measurable Outcomes)

- **SC-001:** Quản trị viên Hệ thống có thể hoàn tất tạo mới, chỉnh sửa, bật/tắt hoặc xóa một ưu đãi nền tảng trong **dưới 60 giây** trên một màn hình thống nhất mà không cần chuyển trang hay tải lại thủ công.
- **SC-002:** **100%** các quy tắc bảo toàn dữ liệu và phân quyền được thực thi nghiêm ngặt: 0 trường hợp vai trò ngoài Admin System thao tác thành công; 0 trường hợp xóa được ưu đãi đã có lượt dùng; 0 trường hợp tạo trùng mã ưu đãi nền tảng đang tồn tại.
- **SC-003:** **100%** số liệu thống kê (4 thẻ tổng quan) và trạng thái vòng đời phản ánh trực tiếp dữ liệu thực tế và cập nhật tức thì ngay sau mỗi thao tác tạo, sửa, bật/tắt hoặc xóa.
- **SC-004:** **100%** nhãn hiển thị, trạng thái và thông báo lỗi xuất hiện đầy đủ, chính xác trên cả hai ngôn ngữ Tiếng Việt và Tiếng Anh (0 khóa ngôn ngữ chưa dịch).

---

## 5. Giả Định & Phụ Thuộc (Assumptions & Dependencies)

### Giả Định (Assumptions)
- Toàn bộ giao dịch và giá trị tiền tệ của ưu đãi nền tảng sử dụng đơn vị tiền tệ chính của hệ thống là **VND** (tương đồng `RM-038` và `RM-039`).
- Múi giờ tham chiếu mặc định để xác định ngày hiện tại cho ưu đãi cấp toàn nền tảng là giờ Việt Nam (`UTC+7`).
- Các ưu đãi cấp cơ sở khách sạn hiện có (`RM-038`) vẫn hoạt động bình thường và độc lập tại cổng Hotel Manager; `RM-040` không làm gián đoạn hay thay đổi quyền vận hành khuyến mãi riêng của từng khách sạn.
- Số lượt đã dùng (`UsedCount`) của ưu đãi nền tảng luôn khởi tạo bằng `0` và chỉ đọc tại màn hình quản trị (sẽ tự động tăng/hoàn lượt khi tích hợp luồng đặt phòng khách hàng ở hạng mục kế tiếp).

### Phụ Thuộc (Dependencies)
- **RM-003 & RM-006:** Mô hình phân quyền Host (`System Admin`) và không gian quản trị Admin System (*Platform Dark Control*).
- **RM-038:** Chuẩn nghiệp vụ vòng đời khuyến mãi, quy tắc validation và bảo vệ bản ghi đã sử dụng (`UsedCount > 0`).
- **RM-039:** Quy ước tính giảm giá và ngưỡng thanh toán tối thiểu `10.000 ₫` làm cơ sở tương thích cho đợt tích hợp cộng dồn mã nền tảng phía khách hàng kế tiếp.

---

## 6. Quyết Định Đã Chốt (Clarifications — 2026-12-22)

| Mã | Chủ đề | Quyết định đã chốt |
| --- | --- | --- |
| **Q1** | Phạm vi tích hợp luồng đặt phòng khách hàng | **Option B — Chỉ làm Quản trị CRUD tại cổng Admin System trong đợt `RM-040`** (Tạo, Xem/Lọc, Sửa, Bật/Tắt, Xóa); tách phần Khách hàng áp dụng mã ưu đãi nền tảng trên `/booking` sang hạng mục roadmap kế tiếp. |
| **Q2** | Các cấp phạm vi áp dụng của Ưu đãi Nền tảng | **Option C — 1 cấp duy nhất: Toàn bộ nền tảng (`AllPlatform`)**; mọi ưu đãi nền tảng áp dụng chung cho toàn sàn, không chọn theo từng Tenant hay từng khách sạn. |
| **Q3** | Quy tắc trùng mã & cộng dồn với Khuyến mãi Khách sạn (`RM-038`) | **Option B — Định hướng cho phép cộng dồn tối đa 1 mã Ưu đãi Nền tảng + 1 mã Khuyến mãi Khách sạn trên cùng 1 đơn**; tổ chức thực thể Ưu đãi Nền tảng tách bạch hoàn toàn với Khuyến mãi Khách sạn (kiểm tra trùng mã độc lập trong nhóm Nền tảng, sẵn sàng lưu tách 2 nguồn giảm giá và kiểm soát sàn `>= 10.000 ₫` ở đợt tích hợp khách hàng sau). |

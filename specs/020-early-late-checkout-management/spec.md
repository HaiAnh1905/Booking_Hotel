# ĐẶC TẢ TÍNH NĂNG: QUẢN LÝ TRẢ PHÒNG TIÊU CHUẨN, TRẢ PHÒNG SỚM, TRẢ PHÒNG MUỘN & CẢNH BÁO SẮP HẾT GIỜ TRẢ PHÒNG (RM-020)

**Feature Branch:** `020-early-late-checkout-management`  
**Ngày tạo:** 2026-12-01  
**Trạng thái:** Clarified — Ready for Planning  
**Mã Roadmap:** `RM-020`  
**Wave:** Wave 1 — Vận hành nâng cao (All-in-One OTA + Integrated PMS)  
**Module:** Frontdesk & Hotel Policy / Check-out Operations & Proactive Stay Alerts  
**Priority:** P1  
**Input:** `/speckit.specify RM-020` (dựa trên `docs/roadmap.md#RM-020`, kế thừa nền tảng công nợ & thanh toán của `RM-016`, `RM-017`, Lịch phân bổ phòng dòng thời gian + khoảng đệm chuyển giao của `RM-018` và mô hình chính sách khung giờ + miễn phụ thu có kiểm soát của `RM-019`)

---

## 1. Tổng quan (Overview)

### 1.1. Mục tiêu

Hoàn thiện toàn diện vòng đời **Trả phòng (Check-out)** tại quầy Lễ tân và bổ sung hệ thống **Cảnh báo chủ động theo thời gian thực** cho nhân viên trực ca, đảm bảo minh bạch tài chính, giải phóng tồn kho kịp thời và chống xung đột lịch nhận phòng kế tiếp:

- **Trả phòng theo giờ tiêu chuẩn (Standard Check-out):** Đối chiếu thời điểm trả phòng thực tế theo múi giờ riêng của từng khách sạn với **Giờ trả phòng tiêu chuẩn** (mặc định `12:00`, kèm khoảng thời gian ân hạn mặc định `15 phút`), giữ nguyên kiểm tra công nợ chưa thanh toán và quyền cho phép trả phòng còn công nợ từ `RM-017`.
- **Trả phòng sớm (Early Check-out):** Cho phép Lễ tân xem trước và xác nhận trả phòng trước ngày trả phòng dự kiến đối với đơn đang lưu trú (`CheckedIn`), tính lại chi phí thực tế và phí phạt/quy định không hoàn theo gói giá và chính sách khách sạn tại máy chủ, đồng thời rút ngắn lịch phân bổ phòng và giải phóng tồn kho ngay lập tức cho các đêm còn lại.
- **Trả phòng muộn (Late Check-out) & Điều phối xung đột Booking kế tiếp:** Cho phép Lễ tân xem trước và đăng ký khung giờ trả phòng muộn (sau giờ trả phòng tiêu chuẩn trong cùng ngày trả phòng) hoặc tự động nhận diện quá giờ khi khách trả phòng thực tế muộn; kiểm tra xung đột với đơn đặt phòng kế tiếp (có tính khoảng đệm chuyển giao dọn phòng) và lịch đóng phòng bảo trì; gợi ý phòng trống thay thế cùng hạng để điều phối đơn kế tiếp trước khi duyệt; tính phụ thu trả phòng muộn theo bậc khung giờ do Quản lý khách sạn cấu hình.
- **Thông báo chủ động tại thanh điều hướng Lễ tân (Proactive Stay Alerts):** Bổ sung biểu tượng chuông thông báo kèm số đếm cảnh báo trực tiếp trên thanh công cụ của Lễ tân, tự động cập nhật định kỳ theo giờ khách sạn để nhắc nhở ngay các đơn **sắp đến giờ trả phòng**, **quá giờ trả phòng** (ưu tiên đỏ nếu có đơn kế tiếp nhận cùng ngày) và **quá hạn nhận phòng có nguy cơ No-Show**, cho phép bấm điều hướng nhanh tới thao tác xử lý.

### 1.2. Phạm vi rõ ràng (Scope Boundaries)

- **Trong phạm vi (In-Scope):**
  - Xem trước và hoàn tất **Trả phòng tiêu chuẩn** (đúng ngày, trong giờ tiêu chuẩn + thời gian ân hạn).
  - Xem trước và hoàn tất **Trả phòng sớm (Early Check-out)** khi khách rời đi trước ngày trả phòng dự kiến (`Ngày hiện tại của khách sạn < Ngày trả phòng dự kiến`), gồm tính toán lại chi phí/phạt trả sớm, ghi nhận số tiền cần hoàn nếu khách đã thanh toán vượt, giải phóng tồn kho và cập nhật Lịch phân bổ phòng ngay lập tức.
  - Xem trước, đăng ký phê duyệt trước và hoàn tất **Trả phòng muộn (Late Check-out)** trong ngày trả phòng (bao gồm cả trường hợp khách đăng ký trước và trường hợp khách trả thực tế quá giờ mà chưa đăng ký trước).
  - Kiểm tra xung đột giữa khung giờ trả phòng muộn (+ khoảng đệm chuyển giao) với **Booking kế tiếp cùng ngày** và **Lịch đóng/bảo trì phòng**, hỗ trợ gợi ý và điều phối chuyển phòng cho Booking kế tiếp ngay trong luồng xử lý.
  - Cấu hình **Chính sách & Biểu phí Trả phòng sớm / Trả phòng muộn** cấp khách sạn bởi Quản lý khách sạn / Quản trị chuỗi.
  - Cơ chế **miễn phụ thu / miễn phạt ngoại lệ (Hybrid Waiver)** theo phân quyền ngoại lệ hoặc phiếu phê duyệt ngoại lệ từ Quản lý khách sạn.
  - **Chuông thông báo chủ động trên thanh công cụ Lễ tân** cho 3 nhóm cảnh báo: Sắp đến giờ trả phòng, Quá giờ trả phòng, và Quá hạn nhận phòng (nguy cơ No-Show).
  - Hiển thị minh bạch thông tin trả phòng sớm/muộn, phụ thu/phạt và trạng thái hoàn tiền (nếu có) trên Cổng Lễ tân, Cổng Quản lý (kèm Nhật ký kiểm toán lưu trú), Lịch phân bổ phòng và trang Đơn đặt phòng của khách hàng.
- **Ngoài phạm vi (Out-of-Scope):**
  - Gia hạn thêm đêm lưu trú sang ngày hôm sau (`Extend Stay`) — đã hoàn thiện tại `RM-017` (chuông cảnh báo chỉ cung cấp liên kết điều hướng nhanh sang luồng `RM-017`).
  - Tự động đảo giao dịch hoặc hoàn tiền tự động qua cổng thanh toán trực tuyến bên thứ ba khi phát sinh dư tiền do Early Check-out — hệ thống chỉ tính toán, ghi nhận chính xác **Số tiền cần hoàn (Refund Due)** và trạng thái cần hoàn tiền để khách sạn xử lý quyết toán hoàn tiền theo quy trình kế toán/quầy.
  - Đặt thêm phòng mới trong thời gian đang lưu trú — thuộc `RM-021`.
  - Gửi thông báo đẩy qua ứng dụng di động (Push Notification) hoặc SMS/Zalo tự động cho khách hàng.

### 1.3. Đối tượng sử dụng

- **Lễ tân (Receptionist):**
  - Theo dõi chuông cảnh báo trên thanh công cụ để chủ động liên hệ khách sắp hết giờ, xử lý khách quá giờ trả phòng hoặc rà soát đơn có nguy cơ No-Show.
  - Thực hiện xem trước và xác nhận Trả phòng tiêu chuẩn, Trả phòng sớm hoặc Đăng ký/Thực hiện Trả phòng muộn cho các đơn thuộc cơ sở khách sạn được phân công.
  - Chủ động điều phối đổi phòng cho đơn kế tiếp khi phát hiện xung đột với yêu cầu Trả phòng muộn.
  - Gửi phiếu xin phê duyệt miễn phụ thu/phạt ngoại lệ lên Quản lý khách sạn khi không có quyền miễn trực tiếp.
- **Quản lý khách sạn (Hotel Manager) & Quản trị chuỗi (Tenant Admin):**
  - Thiết lập chính sách & biểu phí Trả phòng sớm và Trả phòng muộn (nhiều bậc khung giờ, thời gian ân hạn, giờ trả muộn tối đa) riêng cho từng cơ sở khách sạn.
  - Trực tiếp miễn phụ thu/phạt ngoại lệ kèm lý do hoặc phê duyệt phiếu yêu cầu ngoại lệ từ Lễ tân.
  - Hậu kiểm lịch sử điều chỉnh trả phòng sớm/muộn, khoản phụ thu/phạt, số tiền cần hoàn và Nhật ký kiểm toán lưu trú.
- **Khách hàng (Customer):**
  - Xem minh bạch thông tin đã trả phòng sớm hoặc đã đăng ký/hoàn tất trả phòng muộn, chi tiết phụ thu trả phòng muộn hoặc phí phạt trả sớm, tổng tiền cập nhật, số tiền còn phải thanh toán hoặc số tiền khách sạn cần hoàn lại trên trang Đơn đặt phòng của tôi (không lộ ghi chú hay thông tin nội bộ nhân viên).

### 1.4. Nguyên tắc nghiệp vụ cốt lõi (Business Rules)

- **BR-001 (Múi giờ máy chủ làm chuẩn):** Mọi phép so sánh ngày trả phòng, giờ trả phòng tiêu chuẩn, thời gian ân hạn, bậc phụ thu trả phòng muộn và ngưỡng cảnh báo chuông thông báo đều tính hoàn toàn theo thời gian thực của máy chủ quy đổi sang múi giờ của khách sạn, tuyệt đối không phụ thuộc đồng hồ trình duyệt.
- **BR-002 (Phân loại tự động chế độ Trả phòng):** Tại thời điểm Lễ tân mở màn hình xem trước Trả phòng cho đơn đang ở trạng thái `CheckedIn`:
  - **Trả phòng sớm (`EarlyCheckOut`):** Khi `Ngày hiện tại của khách sạn < Ngày trả phòng dự kiến của đơn`.
  - **Trả phòng tiêu chuẩn (`Standard`):** Khi `Ngày hiện tại == Ngày trả phòng dự kiến` và `Giờ hiện tại <= (Giờ trả phòng tiêu chuẩn + Số phút ân hạn)`, hoặc khi khách đã có khung giờ Late Check-out được duyệt và trả trước hoặc đúng `(Giờ trả muộn đã duyệt + Số phút ân hạn)`.
  - **Trả phòng muộn (`LateCheckOut`):** Khi `Ngày hiện tại == Ngày trả phòng dự kiến` và `Giờ hiện tại > (Giờ trả phòng tiêu chuẩn + Số phút ân hạn)` (hoặc vượt quá `Giờ trả muộn đã duyệt + Số phút ân hạn`), hoặc khi `Ngày hiện tại > Ngày trả phòng dự kiến` (khách quá hạn sang ngày hôm sau mà chưa làm thủ tục gia hạn hay trả phòng).
- **BR-003 (Quy tắc tính chi phí & giải phóng tồn kho khi Trả phòng sớm):**
  - Số đêm thực tế đã lưu trú tối thiểu là `1 đêm` (nếu khách nhận phòng và trả sớm ngay trong cùng ngày `Ngày hiện tại == Ngày nhận phòng` vẫn tính tối thiểu `1 đêm` lưu trú).
  - Các đêm từ `Ngày trả phòng thực tế` đến `Ngày trả phòng ban đầu` được xác định là **Số đêm chưa sử dụng**.
  - Cách tính tổng chi phí mới 100% tại máy chủ:
    - Nếu đơn thuộc gói giá **Không hoàn hủy (Non-Refundable)**: giữ nguyên toàn bộ tiền phòng các đêm chưa sử dụng (phí phạt trả sớm = `100%` tiền phòng các đêm chưa sử dụng; tổng tiền không giảm).
    - Nếu đơn thuộc gói giá **Linh hoạt / Có hoàn hủy (Refundable)**: tổng tiền phòng mới = `Tiền phòng các đêm thực tế đã ở` + `Phí phạt trả sớm theo chính sách khách sạn` (mặc định cấu hình được: Miễn phạt `0%`, `%` trên tổng tiền các đêm chưa sử dụng, hoặc phạt `1 đêm` theo đơn giá đêm đầu tiên chưa sử dụng — không vượt quá tổng tiền các đêm chưa sử dụng) + các phụ thu đã phát sinh trước đó (như phụ thu nhận phòng sớm).
  - Sau khi xác nhận Trả phòng sớm thành công trong một giao dịch nguyên tử: lưu lại `Ngày trả phòng ban đầu`, cập nhật `Ngày trả phòng` mới bằng ngày hiện tại của khách sạn, rút ngắn khoảng thời gian trên toàn bộ phân bổ phòng vật lý của đơn để **giải phóng tồn kho ngay lập tức** cho các đêm còn lại, chuyển toàn bộ phòng của đơn sang trạng thái trống bẩn (`Dirty` / chờ dọn), và ghi Nhật ký kiểm toán.
  - Nếu khách đã thanh toán vượt quá tổng tiền mới (`Tổng đã thanh toán > Tổng tiền mới`): hệ thống ghi nhận `Số tiền cần hoàn = Tổng đã thanh toán - Tổng tiền mới` kèm trạng thái hoàn tiền (`Chờ hoàn tiền`) và cung cấp thao tác **Xác nhận đã hoàn tiền** (kèm phương thức hoàn, ghi chú và Nhật ký kiểm toán) để Lễ tân/Quản lý đánh dấu `Đã hoàn tiền`; không tự động xóa hay sửa các giao dịch thanh toán đã hoàn tất trước đó và không gọi hoàn tiền tự động qua cổng thanh toán bên thứ ba.
- **BR-004 (Đăng ký Trả phòng muộn & Kiểm tra xung đột Lịch phân bổ phòng):**
  - Chỉ áp dụng đăng ký Trả phòng muộn cho đơn đang `CheckedIn` (có thể đăng ký trước trong suốt thời gian đang lưu trú hoặc ngay trong ngày trả phòng), với khung giờ muộn yêu cầu nằm sau `Giờ trả phòng tiêu chuẩn` và không vượt quá `Giờ trả muộn tối đa cho phép` của khách sạn.
  - Đối với mọi phòng vật lý thuộc đơn (hỗ trợ cả đơn 1 phòng và đơn nhiều phòng), hệ thống kiểm tra trên Lịch phân bổ phòng xem khoảng `[Giờ trả phòng tiêu chuẩn, Giờ trả muộn yêu cầu + Khoảng đệm chuyển giao]` có xung đột với:
    - **Booking kế tiếp cùng ngày** trên cùng phòng vật lý (so sánh với giờ nhận phòng dự kiến của đơn kế tiếp); hoặc
    - **Lịch đóng phòng / bảo trì** bắt đầu trong ngày.
  - Nếu có xung đột với **Booking kế tiếp**: hệ thống chặn duyệt trực tiếp, hiển thị chi tiết đơn bị xung đột và danh sách phòng trống cùng hạng có thể chuyển đổi cho đơn kế tiếp; sau khi Lễ tân thực hiện chuyển phòng cho đơn kế tiếp thành công và hết xung đột, hệ thống cho phép duyệt Trả phòng muộn.
  - Nếu có xung đột với **Lịch đóng phòng / bảo trì**: hệ thống chặn duyệt và hiển thị rõ lý do/khung giờ bảo trì.
- **BR-005 (Tính phụ thu Trả phòng muộn nhiều bậc 100% tại máy chủ):**
  - Quản lý khách sạn cấu hình chính sách Trả phòng muộn theo nhiều bậc khung giờ nối tiếp không chồng lấn từ `Giờ trả phòng tiêu chuẩn` đến `Giờ trả muộn tối đa` (mỗi bậc chọn: Miễn phí, `%` giá đêm cuối cùng của đơn, hoặc số tiền cố định mỗi phòng; bậc sau mốc giờ muộn nhất hoặc quá giờ sang ngày hôm sau có thể tính `100%` giá 1 đêm).
  - Tổng phụ thu = `Phụ thu 1 phòng × Số lượng phòng của đơn`, làm tròn đến `1.000 VNĐ` gần nhất. Nếu khách đã đăng ký và được tính phụ thu Late Check-out trước đó (ví dụ mốc `15:00`) nhưng thực tế trả muộn hơn (ví dụ `17:30`), hệ thống chỉ cộng **phần chênh lệch tăng thêm** giữa bậc mới và khoản phụ thu Late Check-out đã ghi nhận (không tính trùng hai lần).
  - Khoản phụ thu Late Check-out sau khi duyệt/xác nhận được cộng vào `Tổng tiền đơn`, cập nhật `Công nợ còn lại` và `Trạng thái thanh toán` (nhất quán với `RM-017`, `RM-019`), và **tuyệt đối không tự tạo giao dịch thanh toán**.
- **BR-006 (Miễn phụ thu / Miễn phạt ngoại lệ có kiểm soát — Hybrid Waiver):**
  - Tương đồng nhất quán với `RM-019`, việc miễn phí phạt Early Check-out hoặc miễn phụ thu Late Check-out chỉ hợp lệ khi: (1) Người thao tác có quyền phê duyệt ngoại lệ và nhập lý do tối thiểu 5 ký tự; HOẶC (2) Đơn đã có một **Phiếu phê duyệt ngoại lệ** tương ứng (loại Trả phòng sớm hoặc Trả phòng muộn) gắn đúng đơn đặt phòng và đang ở trạng thái **Đã duyệt** bởi Quản lý khách sạn. Mọi yêu cầu miễn trực tiếp không thỏa điều kiện đều bị hệ thống từ chối do không đủ quyền hạn.
- **BR-007 (Chống lệch số tiền giữa Xem trước và Xác nhận):** Tại thời điểm xác nhận Early Check-out, duyệt Late Check-out hoặc hoàn tất Check-out, máy chủ tính lại toàn bộ chi phí/phụ thu độc lập; nếu giá trị tính lại khác với giá trị đã hiển thị ở bước Xem trước (do chuyển khung giờ hoặc Quản lý vừa thay đổi chính sách), hệ thống từ chối lưu và yêu cầu tải lại Xem trước mới nhất.
- **BR-008 (Kiểm soát công nợ khi hoàn tất Trả phòng):** Bảo toàn tuyệt đối quy tắc từ `RM-017`: sau khi đã tính đủ mọi phụ thu (gồm phụ thu trả muộn nếu có), nếu `Công nợ còn lại > 0`, hệ thống chặn hoàn tất Trả phòng trừ khi người thực hiện có quyền cho phép trả phòng còn công nợ kèm lý do ghi nhận vào Nhật ký kiểm toán.
- **BR-009 (Cảnh báo chủ động trên thanh công cụ Lễ tân):** Danh sách cảnh báo chỉ hiển thị các đơn thuộc đúng cơ sở khách sạn mà Lễ tân đang phụ trách, tính toán từ dữ liệu thực theo múi giờ khách sạn, tự động làm mới định kỳ (mỗi 60 giây) và có thể bấm làm mới thủ công; khi đơn đã hoàn tất Check-out, đã được gia hạn sang ngày khác hoặc đã duyệt khung giờ trả muộn mới chưa đến ngưỡng cảnh báo, cảnh báo tự động biến mất ở lần cập nhật kế tiếp.

---

## Clarifications

### Session 2026-12-01

- Q: Khi khách thực hiện Trả phòng sớm (Early Check-out) trên đơn gói Linh hoạt đã thanh toán trước và phát sinh số tiền khách đã trả vượt mức mới (`Số tiền cần hoàn > 0`), hệ thống nên quản lý khoản cần hoàn này theo cách nào? (BR-003, FR-005) → A: Chọn **Option A** — Lưu `Số tiền cần hoàn` kèm trạng thái hoàn tiền (`Chờ hoàn tiền` / `Đã hoàn tiền`) trên đơn đặt phòng và cung cấp thao tác **Xác nhận đã hoàn tiền** (kèm phương thức hoàn, ghi chú & Nhật ký kiểm toán) cho Lễ tân/Quản lý, không sửa lịch sử giao dịch thanh toán đã thu và không gọi hoàn tiền tự động qua cổng thanh toán bên thứ ba.
- Q: Khi yêu cầu Trả phòng muộn (Late Check-out) bị xung đột với một đơn đặt phòng kế tiếp nhận phòng trong cùng ngày trên cùng phòng vật lý, hệ thống nên hỗ trợ Lễ tân xử lý chuyển phòng cho đơn kế tiếp theo luồng nào? (BR-004, FR-006, FR-007) → A: Chọn **Option A** — Hiển thị chi tiết đơn kế tiếp bị xung đột kèm danh sách phòng trống cùng hạng ngay trong hộp thoại đăng ký Late Check-out; Lễ tân chọn phòng thay thế và bấm **Chuyển phòng cho đơn kế tiếp** ngay tại chỗ (từng phòng xung đột nếu đơn nhiều phòng), sau đó hệ thống tự tải lại Preview để duyệt Late Check-out.
- Q: Khi khách không làm thủ tục gia hạn lưu trú nhưng thực tế trả phòng muộn vượt quá mốc giờ trả muộn tối đa trong ngày (ví dụ sau `21:00`) hoặc quá sang ngày hôm sau (`Ngày hiện tại > Ngày trả phòng dự kiến`), hệ thống nên tính phụ thu và xử lý thao tác Trả phòng như thế nào? (EC-03, FR-009) → A: Chọn **Option A** — Cho phép hoàn tất Trả phòng trực tiếp (không chặn kẹt đơn); nếu quá mốc giờ trả muộn tối đa trong cùng ngày trả phòng thì áp dụng `100%` giá đêm cuối (hoặc bậc cao nhất); nếu quá sang ngày hôm sau (`Ngày hiện tại > Ngày trả phòng dự kiến`) thì tính `100%` giá đêm cuối × số ngày quá hạn (`(Ngày hiện tại - Ngày trả phòng dự kiến)` ngày, và cộng thêm phụ thu khung giờ trong ngày hiện tại nếu quá giờ chuẩn + ân hạn của ngày đó) × số phòng.
- Q: Biểu tượng chuông thông báo chủ động (sắp hết giờ trả phòng, quá giờ trả phòng, nguy cơ No-Show) nên hiển thị ở những cổng nào và có cho phép nhân viên bấm ẩn/tạm tắt cảnh báo thủ công không? (FR-012, FR-013) → A: Chọn **Option A** — Chỉ hiển thị trên **thanh công cụ Cổng Lễ tân**, phản ánh 100% trạng thái đơn thực tế và không có nút ẩn/tạm tắt thủ công (cảnh báo chỉ tự biến mất sau khi đơn đã được Check-out, Gia hạn, đánh dấu No-Show hoặc duyệt khung giờ Late Check-out mới chưa đến ngưỡng).
- Q: Đơn đặt phòng đã xác nhận (`Confirmed`) chưa đến nhận phòng nên bắt đầu xuất hiện trong nhóm cảnh báo **Nguy cơ No-Show** trên chuông thông báo Lễ tân từ mốc thời điểm nào? (FR-012) → A: Chọn **Option A** — Xuất hiện ngay trong ngày nhận phòng khi thời điểm hiện tại của khách sạn đạt `Giờ nhận phòng tiêu chuẩn + 4 giờ` (ví dụ `18:00` với giờ chuẩn `14:00`) **VÀ** các đơn đã qua ngày nhận phòng (`Ngày hiện tại > Ngày nhận phòng`) mà vẫn ở trạng thái `Confirmed` (không cần trường cấu hình riêng trên Hồ sơ khách sạn).

---

## 2. Kịch bản người dùng & Kiểm thử (User Scenarios & Testing)

### User Story 1 — Xem trước & Thực hiện Trả phòng Sớm (Early Check-out) (Priority: P1)

Khi khách đang lưu trú (`CheckedIn`) yêu cầu trả phòng trước ngày trả phòng dự kiến, Lễ tân mở thao tác Trả phòng và xem trước chi tiết số đêm đã ở, số đêm chưa sử dụng sẽ giải phóng, quy định phạt/không hoàn theo gói giá & chính sách khách sạn, tổng tiền mới và số tiền còn thiếu hoặc cần hoàn lại trước khi xác nhận hoàn tất.

**Why this priority:** Giải phóng phòng trống sớm giúp khách sạn bán lại được các đêm còn lại ngay lập tức thay vì bị khóa tồn kho đến ngày trả dự kiến, đồng thời đảm bảo tính đúng tài chính theo chính sách gói giá.

**Independent Test:** Tạo 2 đơn `CheckedIn` ở 3 đêm (1 đơn gói linh hoạt đã thanh toán đủ, 1 đơn gói không hoàn hủy chưa thanh toán), thực hiện Early Check-out sau đêm đầu tiên → kiểm tra đơn linh hoạt tính lại tổng tiền, ghi nhận đúng `Số tiền cần hoàn` (không tự tạo giao dịch hoàn), đơn không hoàn hủy giữ nguyên tổng tiền, cả 2 đơn đều rút ngắn lịch phân bổ phòng và giải phóng tồn kho ngay cho 2 đêm còn lại.

**Acceptance Scenarios:**

1. **Given** đơn đặt phòng `CheckedIn` 3 đêm (`01/12 → 04/12`, giá `1.000.000 ₫/đêm`, gói Linh hoạt, đã thanh toán đủ `3.000.000 ₫`) và chính sách khách sạn miễn phạt trả sớm (`0%`), **When** Lễ tân mở Xem trước Trả phòng vào ngày `02/12` (đã ở 1 đêm, còn 2 đêm chưa sử dụng), **Then** màn hình tự nhận diện chế độ **Trả phòng sớm**, hiển thị `Số đêm đã ở: 1`, `Số đêm giải phóng: 2`, `Phí phạt trả sớm: 0 ₫`, `Tổng tiền mới: 1.000.000 ₫`, `Số tiền cần hoàn cho khách: 2.000.000 ₫`.
2. **Given** Lễ tân xác nhận hoàn tất Trả phòng sớm ở kịch bản trên, **When** giao dịch hoàn tất, **Then** đơn chuyển trạng thái `Completed`, lưu `Ngày trả phòng ban đầu = 04/12`, cập nhật `Ngày trả phòng = 02/12`, gắn cờ `Trả phòng sớm`, cập nhật `Số tiền cần hoàn = 2.000.000 ₫`, rút ngắn phân bổ phòng trên Lịch phân bổ phòng về ngày `02/12`, chuyển phòng sang trạng thái `Dirty`, tồn kho các đêm `02/12–04/12` lập tức mở bán lại, và ghi Nhật ký kiểm toán.
3. **Given** đơn đặt phòng `CheckedIn` 3 đêm thuộc gói **Không hoàn hủy (Non-Refundable)** trị giá `3.000.000 ₫` đã thanh toán đủ, **When** khách trả phòng sớm sau 1 đêm, **Then** hệ thống hiển thị rõ thông báo gói không hoàn hủy (`Phí giữ lại do gói không hoàn: 2.000.000 ₫`), `Tổng tiền mới = 3.000.000 ₫`, `Số tiền cần hoàn = 0 ₫`, và sau khi xác nhận vẫn giải phóng tồn kho phòng các đêm còn lại ngay lập tức.
4. **Given** đơn đặt phòng `CheckedIn` 2 đêm chưa thanh toán (`Unpaid`, `2.000.000 ₫`, gói Linh hoạt, chính sách phạt `50%` đêm chưa ở), **When** khách trả phòng sớm sau 1 đêm, **Then** tổng tiền mới là `1.500.000 ₫` (`1.000.000 ₫` đêm đã ở + `500.000 ₫` phạt), `Công nợ còn lại = 1.500.000 ₫`; hệ thống chặn hoàn tất Trả phòng cho tới khi Lễ tân thu tiền hoặc sử dụng quyền cho phép trả phòng còn công nợ.

---

### User Story 2 — Đăng ký Trả phòng Muộn (Late Check-out) & Điều phối Xung đột Booking Kế tiếp (Priority: P1)

Khi khách đang lưu trú (`CheckedIn`) đề nghị ở quá giờ trả phòng tiêu chuẩn trong ngày trả phòng (ví dụ đến `15:00` hoặc `17:00`), Lễ tân mở màn hình Đăng ký Trả phòng muộn để hệ thống tự động kiểm tra xung đột với đơn đặt phòng kế tiếp (+ khoảng đệm dọn phòng) và lịch bảo trì, báo mức phụ thu theo khung giờ từ máy chủ; nếu phòng có đơn kế tiếp bị xung đột, Lễ tân có thể chọn chuyển phòng cho đơn kế tiếp sang phòng trống cùng hạng ngay trước khi duyệt.

**Why this priority:** Trả phòng muộn là nghiệp vụ phát sinh hàng ngày và là nguồn gây xung đột phòng phổ biến nhất tại khách sạn; kiểm soát tự động gắn liền với Lịch phân bổ phòng giúp ngăn chặn tình trạng khách đến nhận phòng mà phòng chưa sẵn sàng.

**Independent Test:** Với phòng `201` có đơn A trả hôm nay (`12:00`) và đơn B nhận hôm nay (`14:00`), Lễ tân thử đăng ký Late Check-out cho đơn A đến `15:00` → hệ thống báo xung đột với đơn B và gợi ý phòng trống `202` cùng hạng → Lễ tân điều phối chuyển đơn B sang `202` → duyệt Late Check-out cho đơn A thành công, phụ thu cộng vào công nợ, và thanh đơn A trên Lịch phân bổ phòng kéo dài tới `15:00`.

**Acceptance Scenarios:**

1. **Given** đơn `CheckedIn` 1 phòng (giá đêm cuối `1.000.000 ₫`, đã thanh toán đủ) có phòng không trùng đơn kế tiếp hay lịch bảo trì, khách sạn cấu hình khung `12:00–15:00` thu `30%`, **When** Lễ tân mở Xem trước Late Check-out với giờ mong muốn `15:00` và xác nhận khách đồng ý phụ thu `300.000 ₫`, **Then** hệ thống lưu `Giờ trả phòng muộn đã duyệt = 15:00`, `Phụ thu trả muộn = 300.000 ₫`, cộng `300.000 ₫` vào `Tổng tiền`, trạng thái thanh toán chuyển `Thanh toán một phần (PartiallyPaid)`, `Công nợ còn lại = 300.000 ₫` (không tự tạo giao dịch thanh toán), cập nhật đầu phải của thanh Booking trên Lịch phân bổ phòng tới `15:00`, và ghi Nhật ký kiểm toán.
2. **Given** đơn `CheckedIn` gán phòng `201` có đơn kế tiếp `BK-NEXT` nhận phòng `201` cùng ngày lúc `14:00` và khoảng đệm chuyển giao là `60 phút`, **When** Lễ tân thử đăng ký Late Check-out đến `15:00`, **Then** bước Xem trước báo **Xung đột lịch nhận phòng kế tiếp**, hiển thị mã `BK-NEXT`, tên khách, giờ nhận dự kiến `14:00`, và danh sách phòng trống cùng hạng khả dụng (ví dụ `202`, `203`) kèm nút **Chuyển phòng cho đơn kế tiếp**.
3. **Given** Lễ tân bấm chuyển đơn `BK-NEXT` sang phòng `202` trong tình huống trên, **When** việc chuyển phòng hoàn tất, **Then** hệ thống tự động tải lại Xem trước Late Check-out cho thấy không còn xung đột và cho phép Lễ tân duyệt Late Check-out đến `15:00`.
4. **Given** phòng `201` có đơn kế tiếp `BK-NEXT` nhưng toàn bộ các phòng khác cùng hạng đều đã kín lịch (không còn phòng trống thay thế), **When** Lễ tân xem trước Late Check-out đến `15:00`, **Then** hệ thống chặn nút duyệt và thông báo rõ không thể chấp nhận trả phòng muộn do không có phòng thay thế cho đơn kế tiếp.
5. **Given** phòng `201` có lịch đóng phòng bảo trì bắt đầu lúc `13:00` cùng ngày, **When** Lễ tân xem trước Late Check-out đến `15:00`, **Then** hệ thống chặn duyệt và hiển thị rõ thông tin lịch đóng phòng bảo trì bị xung đột.

---

### User Story 3 — Tự động Nhận diện Quá giờ khi Trả phòng Thực tế (Unplanned Overdue Check-out) (Priority: P1)

Khi khách đến quầy trả phòng thực tế **sau giờ trả phòng tiêu chuẩn (+ thời gian ân hạn)** mà chưa đăng ký Late Check-out trước, hoặc trả muộn vượt quá mốc giờ Late Check-out đã duyệt trước đó, hệ thống tự động phát hiện và tính phụ thu (hoặc phụ thu chênh lệch) ngay tại màn hình Xem trước Trả phòng.

**Why this priority:** Trong thực tế nhiều khách không báo trước mà tự ý trả phòng muộn; hệ thống phải tự động phát hiện và tính phí công bằng, không để thất thoát doanh thu hoặc tính trùng phí.

**Independent Test:** Thực hiện mở Trả phòng lúc `16:00` cho đơn chưa đăng ký Late Check-out (giờ chuẩn `12:00`, ân hạn `15 phút`) và cho đơn đã duyệt Late Check-out `15:00` (`30%`) nhưng trả thực tế lúc `17:00` (`50%`) → xác nhận đơn 1 tính đủ bậc `50%`, đơn 2 chỉ cộng thêm chênh lệch `20%` (`50% - 30%`).

**Acceptance Scenarios:**

1. **Given** đơn `CheckedIn` có `Giờ trả chuẩn = 12:00`, `Ân hạn = 15 phút`, chưa đăng ký Late Check-out, **When** Lễ tân mở Trả phòng lúc `12:10`, **Then** hệ thống nhận diện **Trả phòng tiêu chuẩn**, phụ thu trả muộn = `0 ₫`.
2. **Given** đơn trên nhưng Lễ tân mở Trả phòng lúc `13:30` (khung `12:00–15:00` thu `30%`), **When** bước Xem trước tải xong, **Then** hệ thống hiển thị cảnh báo **Quá giờ trả phòng (90 phút)**, tự động tính phụ thu trả muộn `30%`, cập nhật công nợ dự kiến và yêu cầu xác nhận trước khi hoàn tất Check-out.
3. **Given** đơn đã duyệt trước Late Check-out đến `15:00` (đã cộng phụ thu `300.000 ₫`), **When** khách trả phòng thực tế lúc `16:30` (thuộc khung `15:00–18:00` mức `500.000 ₫`), **Then** hệ thống chỉ cộng thêm **phần chênh lệch `200.000 ₫`** (tổng phụ thu trả muộn = `500.000 ₫`), không cộng trùng `500.000 ₫` mới vào `300.000 ₫` cũ.

---

### User Story 4 — Chuông Thông báo Chủ động Quầy Lễ tân (Sắp hết giờ / Quá giờ Trả phòng & Nguy cơ No-Show) (Priority: P1)

Trên thanh công cụ phía trên của Cổng Lễ tân luôn có biểu tượng **Chuông thông báo** kèm huy hiệu đếm số cảnh báo đang cần xử lý. Hệ thống tự động đồng bộ theo giờ khách sạn để liệt kê các đơn sắp hết giờ trả phòng, các đơn đã quá giờ trả phòng (ưu tiên đỏ nếu có đơn kế tiếp nhận trong ngày) và các đơn quá hạn nhận phòng chưa đến, cho phép Lễ tân bấm đi thẳng tới thao tác xử lý.

**Why this priority:** Lễ tân không thể kiểm tra thủ công từng phòng mỗi giờ; chuông cảnh báo chủ động giúp giảm thiểu tình trạng khách quá giờ mà không phát hiện kịp, bảo vệ lịch bàn giao cho khách đến sau.

**Independent Test:** Thiết lập 3 đơn tại cùng khách sạn: 1 đơn còn 30 phút tới giờ trả phòng, 1 đơn đã quá giờ trả phòng 45 phút và có đơn kế tiếp nhận cùng ngày, 1 đơn `Confirmed` đã quá ngày nhận phòng → đăng nhập Lễ tân, xác nhận chuông hiện badge `3`, bấm mở danh sách thấy phân loại rõ 3 mức độ (đơn quá giờ có khách kế tiếp nổi bật mức khẩn cấp đỏ), bấm hành động nhanh điều hướng đúng sang Check-out / Late Check-out / Extend Stay / Chi tiết đơn.

**Acceptance Scenarios:**

1. **Given** khách sạn có 1 đơn `CheckedIn` còn `40 phút` đến mốc trả phòng (trong ngưỡng cảnh báo mặc định `60 phút`) và 1 đơn `CheckedIn` đã quá giờ trả phòng `20 phút`, **When** Lễ tân đang làm việc trên bất kỳ trang nào của Cổng Lễ tân, **Then** biểu tượng chuông trên thanh công cụ hiển thị số đếm `2` và tự động cập nhật định kỳ mỗi 60 giây.
2. **Given** Lễ tân bấm vào biểu tượng chuông, **When** danh sách cảnh báo mở ra, **Then** các cảnh báo được sắp xếp theo mức độ ưu tiên: (1) **Quá giờ trả phòng có đơn kế tiếp cùng ngày** (khẩn cấp - đỏ), (2) **Quá giờ trả phòng** (cảnh báo cao - cam/đỏ), (3) **Sắp đến giờ trả phòng** (cảnh báo - vàng), (4) **Quá hạn nhận phòng / Nguy cơ No-Show** (thông tin - xám/xanh); mỗi dòng hiển thị mã đơn, số phòng, tên khách, mốc giờ trả/nhận và số phút còn lại hoặc quá hạn.
3. **Given** Lễ tân bấm nút thao tác nhanh trên một cảnh báo quá giờ hoặc sắp hết giờ, **When** chọn **Trả phòng (Check-out)**, **Đăng ký trả muộn** hoặc **Gia hạn lưu trú**, **Then** hệ thống điều hướng trực tiếp tới đúng đơn đó ở màn hình tương ứng để xử lý ngay.
4. **Given** Lễ tân đã hoàn tất Check-out (hoặc đã duyệt Late Check-out lùi giờ sang `17:00` trong khi hiện tại là `11:30`), **When** danh sách cảnh báo làm mới, **Then** đơn đó tự động biến mất khỏi danh sách cảnh báo và số đếm trên chuông giảm tương ứng.

---

### User Story 5 — Cấu hình Chính sách Trả phòng Sớm / Muộn bởi Quản lý & Miễn Phụ thu Ngoại lệ (Priority: P2)

Quản lý khách sạn thiết lập chính sách trả phòng sớm và biểu phí trả phòng muộn nhiều bậc cho từng chi nhánh phụ trách. Đối với tình huống ngoại lệ (VIP, lỗi dịch vụ), người có quyền phê duyệt ngoại lệ có thể miễn trực tiếp phí phạt trả sớm hoặc phụ thu trả muộn kèm lý do, hoặc Lễ tân gửi phiếu xin phê duyệt ngoại lệ cho Quản lý duyệt.

**Why this priority:** Đảm bảo mỗi chi nhánh vận hành linh hoạt theo tiêu chuẩn dịch vụ riêng (không dùng mức phí cố định cứng) và kiểm soát chặt mọi khoản miễn giảm tại quầy.

**Independent Test:** Quản lý vào Hồ sơ khách sạn, cấu hình thời gian ân hạn `15 phút`, bật Late Check-out tối đa `21:00` với 3 bậc phí và cấu hình chính sách phạt Early Check-out `20%` đêm chưa sử dụng → lưu thành công; thử cấu hình khung giờ chồng lấn bị từ chối; Lễ tân gửi phiếu xin miễn phụ thu Late Check-out → Quản lý duyệt → Lễ tân hoàn tất duyệt Late Check-out với phí `0 ₫` và đầy đủ dấu vết kiểm toán.

**Acceptance Scenarios:**

1. **Given** Quản lý khách sạn mở mục Chính sách Trả phòng trên Hồ sơ cơ sở phụ trách, **When** cấu hình bật/tắt `Cho phép Trả phòng muộn`, `Số phút ân hạn (0..60)`, `Giờ trả muộn tối đa`, danh sách bậc phí nối tiếp từ `Giờ trả chuẩn` đến `Giờ trả muộn tối đa`, cùng quy tắc phạt `Trả phòng sớm` cho gói linh hoạt (`Miễn phạt` / `%` đêm chưa sử dụng / `Phạt 1 đêm`), **Then** hệ thống xác thực tính hợp lệ và lưu thành công.
2. **Given** Quản lý nhập các bậc giờ Late Check-out chồng lấn hoặc có khoảng hở, hoặc đặt `Giờ trả muộn tối đa <= Giờ trả chuẩn`, **When** bấm Lưu, **Then** máy chủ từ chối với thông báo lỗi rõ ràng.
3. **Given** nhân viên Lễ tân không có quyền quản trị cấu hình khách sạn cố gắng sửa chính sách trả phòng, **When** gửi yêu cầu lên hệ thống, **Then** hệ thống từ chối do không đủ quyền hạn.
4. **Given** Lễ tân không có quyền miễn phụ thu ngoại lệ cần miễn phí phạt Early Check-out hoặc phụ thu Late Check-out cho khách VIP, **When** Lễ tân gửi **Phiếu xin phê duyệt ngoại lệ** từ bước Xem trước và Quản lý phê duyệt phiếu đó, **Then** bước Xem trước tự động nhận diện phiếu đã duyệt để Lễ tân hoàn tất với phụ thu/phạt = `0 ₫` và lưu đầy đủ người duyệt, mã phiếu và lý do vào Nhật ký kiểm toán.

---

### User Story 6 — Minh bạch Hiển thị Xuyên suốt 3 Cổng & Lịch Phân bổ Phòng (Priority: P2)

Toàn bộ kết quả Trả phòng sớm, Trả phòng muộn (mốc giờ mới, phụ thu/phạt, trạng thái miễn ngoại lệ, số tiền cần hoàn) được đồng bộ tức thời trên Lịch phân bổ phòng, Chi tiết đơn của Lễ tân, Chi tiết đơn của Quản lý (kèm Nhật ký kiểm toán) và trang Đơn đặt phòng của khách hàng.

**Why this priority:** Đảm bảo minh bạch tài chính giữa khách hàng và khách sạn, đồng thời giúp Quản lý hậu kiểm dễ dàng mọi ngoại lệ vận hành.

**Independent Test:** Sau khi hoàn tất 1 đơn Early Check-out có số tiền cần hoàn và 1 đơn Late Check-out có phụ thu, kiểm tra đồng thời trên Lịch phân bổ phòng, Chi tiết đơn Lễ tân, Chi tiết đơn Quản lý và trang Đơn đặt phòng của khách → xác nhận số liệu khớp 100%, thanh phòng trên Lịch cập nhật đúng mốc giờ và không lộ ghi chú nội bộ sang khách hàng.

**Acceptance Scenarios:**

1. **Given** đơn đã hoàn tất Trả phòng sớm, **When** mở Lịch phân bổ phòng và Chi tiết đơn trên Cổng Lễ tân / Quản lý, **Then** thanh phòng kết thúc đúng ngày trả phòng thực tế, hiển thị huy hiệu **Trả phòng sớm**, ngày trả phòng ban đầu, số đêm giải phóng, phí phạt (nếu có), số tiền cần hoàn (nếu có) và mục tương ứng trong Nhật ký kiểm toán.
2. **Given** đơn đã duyệt Trả phòng muộn đến `16:00` với phụ thu `500.000 ₫`, **When** mở Lịch phân bổ phòng, **Then** đầu phải của thanh Booking kéo dài chính xác đến `16:00` cùng ngày trả phòng; và khi Khách hàng mở trang Đơn đặt phòng của tôi, hiển thị rõ mốc giờ trả phòng muộn `16:00`, dòng `Phụ thu trả phòng muộn: 500.000 ₫`, tổng tiền mới và số tiền còn phải thanh toán (ẩn toàn bộ thông tin nội bộ nhân viên).

---

### Edge Cases (Các tình huống biên)

- **EC-01 (Trả phòng trong thời gian ân hạn):** `Giờ trả chuẩn = 12:00`, `Ân hạn = 15 phút`, khách trả phòng lúc `12:15:00` → tính là **Trả phòng tiêu chuẩn**, phụ thu = `0 ₫`; lúc `12:15:01` trở đi → kích hoạt **Trả phòng muộn**.
- **EC-02 (Trả phòng sớm ngay trong ngày Check-in):** Đơn `01/12 → 03/12` (2 đêm), khách nhận phòng lúc `14:00` ngày `01/12` và trả phòng lúc `20:00` cùng ngày `01/12` → `Số đêm thực tế đã ở = 1` (tối thiểu 1 đêm), `Số đêm giải phóng = 1` (đêm `02/12`), giải phóng tồn kho từ `02/12` trở đi.
- **EC-03 (Trả phòng muộn vượt quá mốc giờ tối đa hoặc quá sang ngày hôm sau):** Khách chưa làm thủ tục trả phòng lúc `22:00` (sau `Giờ trả muộn tối đa = 21:00`) hoặc đến ngày hôm sau (`Ngày hiện tại > Ngày trả phòng dự kiến`) → vẫn cho phép hoàn tất Trả phòng trực tiếp (không kẹt đơn): nếu quá giờ tối đa trong cùng ngày trả phòng thì tính `100%` giá đêm cuối × số phòng; nếu quá sang ngày hôm sau thì tính `100%` giá đêm cuối × số ngày quá hạn (cộng thêm phụ thu khung giờ ngày hiện tại nếu vượt `Giờ trả chuẩn + Ân hạn`) × số phòng, kèm cảnh báo Lễ tân rà soát; đồng thời không cho đăng ký trước Late Check-out vượt quá `Giờ trả muộn tối đa` (khuyến nghị dùng luồng **Gia hạn lưu trú `RM-017`** nếu khách muốn ở qua đêm).
- **EC-04 (Đơn nhiều phòng `RoomsCount > 1` khi Early/Late Check-out):**
  - Khi đăng ký Late Check-out cho đơn 2 phòng (`201` và `202`): hệ thống kiểm tra xung đột trên **cả 2 phòng**. Nếu phòng `201` không xung đột nhưng phòng `202` có đơn kế tiếp bị xung đột, toàn bộ yêu cầu vẫn báo xung đột và chỉ ra đúng phòng `202` cần điều phối đơn kế tiếp.
  - Phụ thu Late Check-out và phí phạt Early Check-out luôn áp dụng đồng nhất cho toàn bộ các phòng của đơn (nhân `RoomsCount`).
- **EC-05 (Đơn đã có Early Check-in `RM-019` và tiếp tục phát sinh Early/Late Check-out):**
  - Nếu khách đã trả phụ thu Early Check-in `300.000 ₫` và sau đó trả phòng sớm (Early Check-out): khoản phụ thu Early Check-in đã sử dụng **không bị xóa/hoàn** khi tính lại tiền phòng các đêm chưa ở (`Tổng tiền mới = Tiền phòng các đêm đã ở + Phí phạt trả sớm + Phụ thu Early Check-in`).
  - Nếu khách có cả Early Check-in và Late Check-out: hai khoản phụ thu được lưu trữ và hiển thị tách bạch rõ ràng trên hóa đơn/chi tiết đơn.
- **EC-06 (Khách sạn tắt tính năng Late Check-out):** Khi Quản lý cấu hình `Cho phép Trả phòng muộn = false`: Lễ tân bị chặn không thể đăng ký trước Late Check-out; tuy nhiên nếu khách thực tế vẫn ở quá giờ trả chuẩn và ra quầy làm thủ tục Check-out, hệ thống vẫn cho phép hoàn tất Check-out (không làm kẹt khách ở trạng thái `CheckedIn` vĩnh viễn) và áp dụng cảnh báo quá giờ + phụ thu theo cấu hình mặc định (hoặc 0 nếu không có bậc phí).
- **EC-07 (Chuyển khung giờ giữa Xem trước và Xác nhận):** Lễ tân xem trước lúc `14:59` (khung `30%`), nhấn Xác nhận lúc `15:01` (khung `50%`) → máy chủ phát hiện chênh lệch, từ chối giao dịch và yêu cầu tải lại Xem trước mới nhất.
- **EC-08 (Khách đã duyệt Late Check-out nhưng quay lại trả phòng sớm hơn giờ chuẩn trong ngày trả):** Ví dụ đã duyệt Late Check-out `15:00` (`300.000 ₫`) lúc `09:00` sáng nhưng `11:30` khách đổi ý trả phòng sớm trước `12:00` → hệ thống vẫn giữ phụ thu đã duyệt trừ khi người có quyền ngoại lệ miễn (hoặc hủy đăng ký Late Check-out trước khi Check-out). Hỗ trợ nút **Hủy đăng ký Late Check-out** trước khi khách Check-out (nếu hiện tại chưa quá giờ trả chuẩn + ân hạn) để hoàn tác phụ thu trả muộn và trả lại mốc giờ chuẩn trên Lịch phân bổ phòng.

---

## 3. Yêu cầu chi tiết (Requirements)

### 3.1. Functional Requirements

- **FR-001 (Đối chiếu giờ trả phòng theo múi giờ khách sạn):** Hệ thống PHẢI xác định ngày và giờ hiện tại tại máy chủ theo múi giờ của khách sạn để phân loại chính xác giữa Trả phòng tiêu chuẩn, Trả phòng sớm và Trả phòng muộn.
- **FR-002 (Cấu hình Chính sách Trả phòng Sớm & Muộn cấp khách sạn):** Hệ thống PHẢI cho phép Quản lý khách sạn và Quản trị chuỗi cấu hình cho từng cơ sở:
  - **Thời gian ân hạn trả phòng:** Từ `0` đến `60` phút (mặc định `15 phút`).
  - **Chính sách Trả phòng muộn:** Bật/tắt `Cho phép Trả phòng muộn` (mặc định bật), `Giờ trả muộn tối đa` (mặc định `21:00`, phải lớn hơn `Giờ trả phòng tiêu chuẩn`), và danh sách **nhiều bậc khung giờ** nối tiếp phủ kín từ `Giờ trả phòng tiêu chuẩn` đến `Giờ trả muộn tối đa` (mỗi bậc chọn: Miễn phí, `%` giá đêm cuối, hoặc số tiền cố định mỗi phòng; mặc định khởi tạo 3 bậc: `Giờ chuẩn–15:00`: `30%`, `15:00–18:00`: `50%`, `18:00–21:00`: `100%` giá đêm cuối).
  - **Chính sách Trả phòng sớm (áp dụng cho gói Linh hoạt):** Chọn quy tắc phạt mặc định (`Miễn phạt 0%`, `%` trên tổng tiền các đêm chưa sử dụng, hoặc `Phạt 1 đêm` chưa sử dụng; mặc định `Miễn phạt 0%`). Đối với gói Không hoàn hủy, luôn giữ nguyên toàn bộ tiền các đêm chưa sử dụng.
  - **Ngưỡng cảnh báo sắp hết giờ trả phòng:** Số phút cảnh báo trước mốc trả phòng (mặc định `60 phút`, phạm vi `15..180` phút).
- **FR-003 (Xác thực tính hợp lệ khi lưu cấu hình):** Khi Quản lý lưu chính sách trả phòng, hệ thống PHẢI kiểm tra: `Giờ trả muộn tối đa > Giờ trả chuẩn`; các bậc giờ Late Check-out nối tiếp liên tục không chồng lấn, không có khoảng trống và phủ kín `[Giờ trả chuẩn, Giờ trả muộn tối đa)`; tỷ lệ `%` nằm trong `0..100`; số tiền cố định `>= 0`; thời gian ân hạn trong `0..60` phút; ngưỡng cảnh báo trong `15..180` phút. Từ chối truy cập nếu tài khoản không có quyền quản trị cấu hình khách sạn.
- **FR-004 (Xem trước Trả phòng — Unified Check-out Preview):** Trước khi Lễ tân hoàn tất Trả phòng cho đơn `CheckedIn`, hệ thống PHẢI cung cấp kết quả Xem trước chỉ đọc (read-only) gồm: chế độ trả phòng (`Standard` / `EarlyCheckOut` / `LateCheckOut`), giờ hiện tại của khách sạn, mốc giờ trả phòng hiệu lực (`Giờ trả muộn đã duyệt` hoặc `Giờ trả chuẩn`), số phút quá giờ (nếu có), chi tiết Early Check-out (số đêm đã ở, số đêm giải phóng, chính sách gói giá, phí phạt trả sớm, tổng tiền mới, số tiền cần hoàn nếu đã thanh toán vượt), chi tiết Late Check-out (phụ thu mới / phần chênh lệch phát sinh), tổng công nợ cuối cùng, cờ quyền trả phòng còn công nợ, cờ quyền miễn phụ thu/phạt và thông tin phiếu phê duyệt ngoại lệ mới nhất gắn với đơn (nếu có).
- **FR-005 (Thực hiện Trả phòng Sớm nguyên tử & Xác nhận Hoàn tiền ghi sổ Giao dịch):** Khi Lễ tân xác nhận Early Check-out, trong một giao dịch nguyên tử có khóa đồng thời trên đơn và các phòng vật lý, hệ thống PHẢI: tính lại chi phí & phí phạt độc lập tại máy chủ (chống lệch giá so với Preview), lưu `Ngày trả phòng ban đầu`, cập nhật `Ngày trả phòng` bằng ngày hiện tại của khách sạn, cập nhật tổng tiền & `Số tiền cần hoàn` kèm trạng thái `Chờ hoàn tiền` (nếu thanh toán vượt), rút ngắn toàn bộ phân bổ phòng về ngày hiện tại để giải phóng tồn kho ngay lập tức, chuyển trạng thái đơn sang `Completed`, chuyển toàn bộ phòng sang `Dirty`, và ghi Nhật ký kiểm toán lưu trú. Đồng thời, hệ thống PHẢI cung cấp thao tác **Xác nhận đã hoàn tiền** trên các đơn đang ở trạng thái `Chờ hoàn tiền` (áp dụng nhất quán cho cả **trả phòng sớm**, **hủy đơn** và **No-Show**): bắt buộc tạo một bản ghi giao dịch hoàn `PaymentTransaction` (`Status = Refunded`, số tiền hoàn thực tế, phương thức hoàn, ghi chú) vào sổ giao dịch thanh toán để bảo đảm công thức đối soát dòng tiền `TotalPaid = Tổng Succeeded − Tổng Refunded` (`017 US4 AC-001`) luôn chính xác 100%, đồng thời cập nhật trạng thái hoàn tiền trên đơn sang `Đã hoàn tiền`, lưu người xác nhận, thời điểm hoàn và ghi Nhật ký kiểm toán.
- **FR-006 (Xem trước & Kiểm tra xung đột Đăng ký Trả phòng Muộn):** Khi Lễ tân chọn giờ trả phòng muộn mong muốn cho đơn `CheckedIn`, hệ thống PHẢI kiểm tra trên toàn bộ các phòng của đơn:
  - Xung đột với Booking kế tiếp cùng ngày dựa trên `Giờ trả muộn yêu cầu + Khoảng đệm chuyển giao` so với `Giờ nhận dự kiến của đơn kế tiếp`.
  - Xung đột với Lịch đóng phòng / bảo trì.
  - Nếu có xung đột với Booking kế tiếp, trả về đầy đủ thông tin đơn bị xung đột và danh sách phòng trống cùng hạng có thể chuyển đổi cho đơn kế tiếp.
  - Tính mức phụ thu trả muộn 100% tại máy chủ (bao gồm phần chênh lệch nếu đơn đã đăng ký trả muộn trước đó).
- **FR-007 (Điều phối chuyển phòng đơn kế tiếp & Phê duyệt Đăng ký Trả phòng Muộn):** Hệ thống PHẢI cho phép Lễ tân thực hiện chuyển phòng cho đơn kế tiếp bị xung đột ngay từ màn hình đăng ký Trả phòng muộn (tái sử dụng quy tắc đổi phòng an toàn của `RM-018`), sau đó phê duyệt đăng ký Trả phòng muộn trong giao dịch nguyên tử: lưu `Giờ trả muộn đã duyệt`, `Phụ thu trả muộn`, cộng phụ thu vào `Tổng tiền`, cập nhật `Công nợ còn lại` và `Trạng thái thanh toán` (không tự tạo giao dịch thanh toán), kéo dài đầu phải phân bổ phòng trên Lịch phân bổ phòng tới mốc giờ mới, và ghi Nhật ký kiểm toán.
- **FR-008 (Hủy đăng ký Trả phòng Muộn trước khi quá giờ chuẩn & Tự động hoàn tác khi Gia hạn lưu trú):** Hệ thống PHẢI cho phép Lễ tân hủy đăng ký Trả phòng muộn đã duyệt khi đơn vẫn đang `CheckedIn` và thời điểm hiện tại của khách sạn chưa vượt quá `(Giờ trả phòng tiêu chuẩn + Thời gian ân hạn)`, hoàn tác khoản phụ thu trả muộn khỏi tổng tiền, khôi phục mốc giờ trả phòng tiêu chuẩn trên Lịch phân bổ phòng và ghi Nhật ký kiểm toán. Ngoài ra, nếu đơn đã duyệt Trả phòng muộn nhưng khách thực hiện **Gia hạn lưu trú (`RM-017`)** sang ngày trả phòng mới, hệ thống PHẢI tự động hoàn tác `LateCheckOutFee` và xóa `ApprovedLateCheckOutTime` của ngày trả cũ để tránh tính trùng cả phụ thu trả muộn lẫn tiền đêm gia hạn mới.
- **FR-009 (Hoàn tất Trả phòng Tiêu chuẩn & Quá giờ Thực tế):** Khi xác nhận Check-out, nếu phát sinh quá giờ thực tế so với mốc trả phòng hiệu lực (+ ân hạn), máy chủ PHẢI tự động áp dụng phụ thu trả muộn (hoặc phần chênh lệch tăng thêm), yêu cầu xác nhận khách đã được thông báo phụ thu (khi phụ thu > 0 và không được miễn), kiểm tra lại điều kiện công nợ theo quy tắc `RM-017` (`Cho phép trả phòng còn công nợ`), chuyển đơn sang `Completed`, chuyển các phòng sang `Dirty`, cập nhật giờ trả phòng thực tế và ghi Nhật ký kiểm toán.
- **FR-010 (Miễn phí phạt Early Check-out / Phụ thu Late Check-out ngoại lệ — Hybrid Waiver):** Hệ thống PHẢI hỗ trợ 2 kênh miễn có kiểm soát: (a) Tài khoản có quyền phê duyệt ngoại lệ chọn miễn trực tiếp kèm lý do tối thiểu 5 ký tự; (b) Lễ tân không có quyền tự miễn gửi **Phiếu phê duyệt ngoại lệ** (loại Trả phòng sớm hoặc Trả phòng muộn) gắn với đơn đặt phòng để Quản lý phê duyệt; khi phiếu ở trạng thái Đã duyệt, hệ thống tự động nhận diện để Lễ tân hoàn tất miễn phí kèm lưu vết mã phiếu và người duyệt. Mọi nỗ lực miễn trái phép PHẢI bị từ chối do không đủ quyền hạn.
- **FR-011 (Chống lệch phí giữa Xem trước và Xác nhận):** Mọi thao tác xác nhận Early Check-out, duyệt Late Check-out hoặc hoàn tất Check-out đều PHẢI đối chiếu số tiền phụ thu/phạt/tổng tiền tính lại tại máy chủ với số tiền Lễ tân đã xem ở bước Xem trước; nếu khác biệt thì từ chối giao dịch và yêu cầu tải lại Xem trước.
- **FR-012 (Hệ thống Cảnh báo Chủ động Quầy Lễ tân):** Hệ thống PHẢI cung cấp danh sách cảnh báo theo thời gian thực (cô lập theo đúng cơ sở khách sạn Lễ tân phụ trách) gồm 3 nhóm:
  1. **Quá giờ trả phòng:** Đơn đang lưu trú đã vượt quá mốc trả phòng hiệu lực (+ ân hạn); gắn cờ ưu tiên khẩn cấp nếu bất kỳ phòng nào của đơn có đơn kế tiếp nhận cùng ngày.
  2. **Sắp đến giờ trả phòng:** Đơn đang lưu trú đang trong ngày trả phòng và thời gian còn lại tới mốc trả phòng hiệu lực nhỏ hơn hoặc bằng ngưỡng cảnh báo của khách sạn.
  3. **Quá hạn nhận phòng / Nguy cơ No-Show:** Đơn đã xác nhận nhưng đã qua ngày nhận phòng (hoặc đã quá giờ nhận chuẩn + 4 giờ trong ngày nhận phòng) mà chưa làm thủ tục nhận phòng.
- **FR-013 (Chuông Thông báo trên Thanh công cụ Lễ tân):** Thanh điều hướng phía trên của **Cổng Lễ tân** PHẢI hiển thị biểu tượng chuông thông báo kèm huy hiệu đếm tổng số cảnh báo (tự động đồng bộ mỗi 60 giây và có nút làm mới thủ công, không có nút ẩn/tắt thủ công — cảnh báo chỉ tự biến mất khi đơn đã được xử lý xong), danh sách phân nhóm/ưu tiên rõ ràng theo màu sắc chuẩn Concept Lễ tân (`#99FF99` / `#808080` kết hợp màu cảnh báo ngữ nghĩa), và các nút tác vụ nhanh điều hướng thẳng tới Trả phòng, Đăng ký trả muộn, Gia hạn lưu trú hoặc Chi tiết đơn.
- **FR-014 (Hiển thị đồng bộ trên 3 Cổng & Cổng Khách hàng):** Thông tin Early Check-out, Late Check-out, phụ thu/phạt, số tiền cần hoàn và mốc giờ mới PHẢI hiển thị nhất quán trên Lịch phân bổ phòng, Cổng Lễ tân, Cổng Quản lý (kèm Nhật ký kiểm toán) và trang Đơn đặt phòng của khách hàng (ẩn tuyệt đối lý do nội bộ và tên nhân viên với khách hàng).
- **FR-015 (Đa ngôn ngữ Song ngữ & Không dữ liệu ảo):** 100% nhãn, trạng thái, thông báo cảnh báo chuông, thông báo lỗi và mục nhật ký kiểm toán PHẢI hỗ trợ đầy đủ song ngữ Việt – Anh, tuân thủ quy chuẩn đánh dấu trường bắt buộc (`*` đỏ không in đậm), tuân thủ Concept màu sắc theo từng vai trò và sử dụng 100% dữ liệu thực từ hệ thống.

### 3.2. Key Entities (Thực thể dữ liệu chính)

- **Chính sách Trả phòng của Khách sạn (mở rộng trên Khách sạn):**
  - Thời gian ân hạn trả phòng (phút), ngưỡng cảnh báo sắp hết giờ trả phòng (phút).
  - Chính sách Trả phòng muộn: cờ bật/tắt, giờ trả muộn tối đa, danh sách bậc biểu phí khung giờ (`Từ giờ`, `Đến giờ`, `Loại phí`, `Giá trị phí`).
  - Chính sách Trả phòng sớm: loại phạt cho gói linh hoạt (`Miễn phạt`, `% đêm chưa sử dụng`, `Phạt 1 đêm`), giá trị phần trăm phạt (nếu áp dụng).
- **Đơn đặt phòng (mở rộng thông tin Early & Late Check-out):**
  - Nhóm Trả phòng sớm: cờ `Trả phòng sớm`, `Ngày trả phòng ban đầu`, `Số đêm chưa sử dụng đã giải phóng`, `Phí phạt trả sớm thực thu`, `Phí phạt gốc trước khi miễn`, cờ miễn phạt, lý do/người miễn, liên kết phiếu phê duyệt (nếu có), `Số tiền cần hoàn`, `Trạng thái hoàn tiền` (`Không áp dụng` / `Chờ hoàn tiền` / `Đã hoàn tiền`), thời điểm hoàn, người xác nhận hoàn và ghi chú hoàn tiền.
  - Nhóm Trả phòng muộn: cờ `Trả phòng muộn`, `Giờ trả phòng muộn đã duyệt`, `Số phút trả muộn`, `Phụ thu trả muộn thực thu`, `Phụ thu gốc trước khi miễn`, cờ miễn phụ thu, lý do/người miễn, liên kết phiếu phê duyệt (nếu có).
- **Phân bổ phòng vật lý (kế thừa từ `RM-018`):**
  - Cập nhật `Ngày/Giờ trả phòng dự kiến` rút ngắn khi Trả phòng sớm (giải phóng tồn kho tức thời) hoặc kéo dài khi duyệt Trả phòng muộn (đồng bộ Lịch phân bổ phòng và phát hiện xung đột đơn kế tiếp).
- **Phiếu phê duyệt ngoại lệ vận hành (mở rộng loại phiếu):**
  - Bổ sung loại phiếu cho **Miễn phạt Trả phòng sớm** và **Miễn phụ thu Trả phòng muộn** gắn với đơn đặt phòng và số tiền dự kiến miễn.
- **Nhật ký kiểm toán lưu trú (mở rộng loại hành động):**
  - Ghi nhận các hành động: `Trả phòng sớm`, `Đăng ký trả phòng muộn`, `Hủy đăng ký trả phòng muộn`, `Trả phòng muộn thực tế`, và `Miễn phí phạt/phụ thu trả phòng ngoại lệ`, kèm dữ liệu trước/sau và người thực hiện.
- **Cảnh báo lưu trú Lễ tân (dữ liệu tổng hợp thời gian thực):**
  - Danh sách cảnh báo phân loại theo mức độ (`Quá giờ có đơn kế tiếp`, `Quá giờ`, `Sắp hết giờ`, `Nguy cơ No-Show`), gắn với đơn đặt phòng, phòng vật lý, mốc giờ hiệu lực và hành động đề xuất.

---

## 4. Tiêu chí thành công (Success Criteria)

### Measurable Outcomes

- **SC-001 (Giải phóng tồn kho tức thời khi Trả phòng sớm):** 100% đơn hoàn tất Trả phòng sớm giải phóng toàn bộ số phòng cho các đêm chưa sử dụng và cập nhật Lịch phân bổ phòng ngay trong cùng giao dịch, cho phép khách hàng mới tìm kiếm và đặt ngay các đêm vừa giải phóng mà không cần thao tác thủ công.
- **SC-002 (Độ chính xác tài chính & chống tính trùng):** 100% giao dịch Trả phòng sớm và Trả phòng muộn (bao gồm đơn nhiều phòng, đơn đã có phụ thu nhận sớm, đơn trả muộn vượt khung giờ đã duyệt trước) tính đúng phụ thu/phạt/số tiền cần hoàn (làm tròn 1.000 VNĐ), cộng đúng vào công nợ và tạo `0` giao dịch thanh toán tự động.
- **SC-003 (Chống xung đột phòng kế tiếp tuyệt đối):** 0% yêu cầu Trả phòng muộn được duyệt nếu còn xung đột với đơn đặt phòng kế tiếp (+ khoảng đệm chuyển giao) hoặc lịch bảo trì trên bất kỳ phòng nào của đơn; 100% trường hợp có phòng trống cùng hạng hiển thị gợi ý chuyển phòng cho đơn kế tiếp.
- **SC-004 (Phát hiện kịp thời qua Chuông cảnh báo):** 100% đơn sắp đến giờ trả phòng (trong ngưỡng cấu hình), đơn quá giờ trả phòng và đơn nguy cơ No-Show thuộc khách sạn đang phụ trách xuất hiện trên chuông thông báo Lễ tân trong vòng tối đa 60 giây kể từ khi chạm ngưỡng, và tự động biến mất trong vòng tối đa 60 giây sau khi đã xử lý.
- **SC-005 (Kiểm soát phân quyền & bảo mật tuyệt đối):** 100% nỗ lực sửa chính sách trả phòng hoặc miễn phụ thu/phạt ngoại lệ trái phép từ tài khoản không có quyền bị máy chủ từ chối; 0% thông tin nội bộ nhân viên bị rò rỉ sang trang Đơn đặt phòng của khách hàng.
- **SC-006 (Hiệu quả tác nghiệp tại quầy):** Lễ tân hoàn tất xem trước và xử lý Trả phòng sớm, Đăng ký trả phòng muộn (không xung đột) hoặc điều hướng từ Chuông cảnh báo tới thao tác xử lý trong vòng dưới 30 giây.
- **SC-007 (Chất lượng song ngữ & độ tin cậy nghiệp vụ):** 100% giao diện, cảnh báo chuông và thông báo lỗi hỗ trợ đầy đủ song ngữ Việt – Anh (không có văn bản cứng), và 100% kịch bản kiểm thử quy tắc tính phí/phạt, ranh giới ân hạn, xung đột phòng kế tiếp và hoàn tiền đạt kết quả ĐẠT.

---

## 5. Giả định & Phụ thuộc (Assumptions & Dependencies)

### 5.1. Giả định mặc định (Assumptions)

- **Kế thừa cấu hình hiện có:** Giờ trả phòng tiêu chuẩn (mặc định `12:00`), múi giờ khách sạn (mặc định `Asia/Ho_Chi_Minh`) và khoảng đệm chuyển giao (từ `RM-018`) đã sẵn có trên hồ sơ từng khách sạn.
- **Chính sách mặc định cho cơ sở hiện hữu và cơ sở tạo mới:**
  - Thời gian ân hạn trả phòng mặc định: `15 phút`.
  - Ngưỡng cảnh báo sắp hết giờ trả phòng mặc định: `60 phút`.
  - Trả phòng muộn mặc định BẬT, giờ trả muộn tối đa `21:00` với 3 bậc biểu phí chuẩn: `Giờ trả chuẩn–15:00` (`30%` giá đêm cuối), `15:00–18:00` (`50%` giá đêm cuối), `18:00–21:00` (`100%` giá đêm cuối). Trường hợp khách sạn có `Giờ trả chuẩn >= 15:00` sẽ tự động tạo bậc mặc định an toàn phủ kín đến `21:00`.
  - Trả phòng sớm mặc định cho gói Linh hoạt: `Miễn phạt (0%)`; đối với gói Không hoàn hủy luôn giữ nguyên tiền phòng các đêm chưa sử dụng.
- **Quyết toán tiền hoàn lại khi Early Check-out:** Khi `Số tiền cần hoàn > 0`, hệ thống ghi nhận rõ khoản cần hoàn và trạng thái đối soát trên đơn để Lễ tân/Kế toán hoàn tiền trực tiếp hoặc chuyển khoản thủ công theo quy trình nội bộ; không tự động hoàn tiền ngược qua cổng thanh toán bên thứ ba.
- **Cơ chế cập nhật Chuông thông báo:** Đồng bộ tự động định kỳ theo chu kỳ `60 giây` kết hợp nút làm mới thủ công và tự làm mới sau khi Lễ tân hoàn tất thao tác Check-out / Late Check-out / Extend Stay, đảm bảo nhẹ tài nguyên và luôn phản ánh dữ liệu thực.

### 5.2. Phụ thuộc liên phân hệ (Dependencies)

- **RM-016 (Thanh toán trực tuyến & Thu tiền quầy):** Cung cấp danh sách giao dịch thanh toán đã hoàn tất để tính chính xác công nợ còn lại hoặc số tiền cần hoàn.
- **RM-017 (Gia hạn lưu trú & Kiểm soát công nợ):** Cung cấp quyền cho phép trả phòng còn công nợ và màn hình gia hạn lưu trú để điều hướng nhanh từ Chuông cảnh báo.
- **RM-018 (Lịch phân bổ phòng dòng thời gian & Gán đa phòng):** Cung cấp khung giờ sử dụng phòng, khoảng đệm chuyển giao, kiểm tra lịch bảo trì và nghiệp vụ đổi phòng an toàn cho đơn kế tiếp.
- **RM-019 (Kiểm soát giờ nhận phòng & Early Check-in):** Cung cấp mô hình cấu hình biểu phí nhiều bậc trên Hồ sơ khách sạn, cơ chế miễn phụ thu kết hợp (Hybrid Waiver) qua Phiếu phê duyệt ngoại lệ, và giữ nguyên phụ thu nhận phòng sớm khi tính lại tổng tiền trả phòng sớm.

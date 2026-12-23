# ĐẶC TẢ TÍNH NĂNG: ĐẶT THÊM PHÒNG TRONG THỜI GIAN ĐANG LƯU TRÚ (RM-021)

**Feature Branch:** `021-add-room-in-house-stay`  
**Ngày tạo:** 2026-12-01  
**Trạng thái:** Clarified — Ready for Planning  
**Mã Roadmap:** `RM-021`  
**Wave:** Wave 1 — Vận hành nâng cao (All-in-One OTA + Integrated PMS)  
**Module:** Frontdesk Operations / In-House Stay Expansion  
**Priority:** P1  
**Input:** `/speckit.specify RM-021` (dựa trên `docs/roadmap.md#RM-021`, kế thừa bảng giá động `RM-011`, kiểm soát công nợ `RM-016` & `RM-017`, và Lịch phân bổ phòng + gán đa phòng `RM-018`)

---

## 1. Tổng quan (Overview)

### 1.1. Mục tiêu

Cho phép nhân viên Lễ tân tiếp nhận và xử lý nhanh yêu cầu **đặt thêm 1 hoặc nhiều phòng (Add Room to In-House Stay)** cho khách hàng đang lưu trú (`CheckedIn`) trực tiếp từ hồ sơ đơn đặt phòng hiện tại trên Cổng Lễ tân (Danh sách đặt phòng, Sơ đồ buồng phòng và Lịch phân bổ phòng), đảm bảo:

- **Kiểm tra khả dụng & Báo giá động 100% từ hệ thống máy chủ:** Lễ tân chọn hạng phòng muốn thêm (cùng hạng hiện tại hoặc hạng phòng khác), khoảng ngày lưu trú của phòng thêm (mặc định từ ngày hiện tại của khách sạn đến ngày trả phòng hiện tại của đơn), gói giá áp dụng và số lượng phòng cần thêm; hệ thống kiểm tra tồn kho hạng phòng, kiểm tra xung đột phòng vật lý theo ngày + giờ + khoảng đệm chuyển giao và lịch đóng phòng/bảo trì, đồng thời trả về bảng kê giá từng đêm và tổng chi phí phát sinh trước khi xác nhận.
- **Linh hoạt cho cả 2 tình huống vận hành thực tế:**
  - **Thêm phòng cùng hạng phòng và cùng ngày trả phòng hiện tại:** Gộp trực tiếp phòng mới vào đơn đặt phòng hiện tại (tăng số lượng phòng, thêm phân bổ phòng vật lý, bổ sung thông tin khách lưu trú theo phòng và cộng chi phí phát sinh vào tổng tiền/công nợ của đơn hiện tại).
  - **Thêm phòng khác hạng phòng hoặc khác khoảng ngày lưu trú:** Tự động tạo một **Đơn đặt phòng liên kết (Linked Stay Booking)** gắn cùng **Nhóm lưu trú / Đơn gốc**, kế thừa thông tin người đặt và phương thức đối soát, đồng thời liên kết hiển thị chéo giữa đơn gốc và các đơn phòng thêm để Lễ tân, Quản lý và Khách hàng theo dõi liền mạch trên cùng một nhóm kỳ nghỉ.
- **Tách bạch chi phí phát sinh và giao dịch thanh toán:** Mọi chi phí phát sinh từ việc đặt thêm phòng được ghi nhận vào tổng tiền và công nợ còn lại (không tự động tạo biên lai/giao dịch thu tiền), để khách thanh toán qua luồng thu tại quầy hoặc thanh toán trực tuyến sẵn có (`RM-016`, `RM-017`).
- **Đồng bộ tức thời & Kiểm toán đầy đủ:** Mọi thao tác thêm phòng chạy trong giao dịch nguyên tử có khóa đồng thời chống trùng lịch, cập nhật ngay trạng thái phòng vật lý (`Đang ở` nếu nhận ngay hôm nay hoặc `Đã đặt` nếu nhận từ ngày hôm sau), đồng bộ tức thời trên Sơ đồ buồng phòng, Lịch phân bổ phòng (`RM-018`), Cổng Quản lý và trang Đơn đặt phòng của khách hàng, kèm bản ghi lịch sử thêm phòng và Nhật ký kiểm toán lưu trú.

### 1.2. Phạm vi rõ ràng (Scope Boundaries)

- **Trong phạm vi (In-Scope):**
  - Xem trước khả dụng, danh sách phòng vật lý phù hợp và báo giá từng đêm theo gói giá cho yêu cầu đặt thêm phòng từ đơn đang `CheckedIn`.
  - Hỗ trợ đặt thêm `1` hoặc nhiều phòng: **cùng hạng phòng** hoặc **khác hạng phòng**, **nhận ngay trong ngày hiện tại** hoặc **nhận từ ngày sau trong kỳ lưu trú**.
  - Gán trực tiếp phòng vật lý khả dụng (bắt buộc phòng sạch/sẵn sàng và không xung đột nếu nhận ngay hôm nay; cho phép chọn phòng không xung đột hoặc gán sau nếu nhận từ ngày hôm sau).
  - Nhập thông tin khách lưu trú cho các phòng mới thêm (mặc định có thể chọn giống người đặt chính hoặc nhập tên/liên hệ khách mới).
  - Thực thi nguyên tử có khóa đồng thời, chống lệch giá giữa bước Xem trước và bước Xác nhận, cập nhật tổng tiền/công nợ mà không tự tạo giao dịch thanh toán.
  - Lưu lịch sử đặt thêm phòng và Nhật ký kiểm toán lưu trú; hiển thị danh sách phòng/đơn liên kết trên Cổng Lễ tân, Cổng Quản lý, Lịch phân bổ phòng và trang Đơn đặt phòng của khách hàng.
- **Ngoài phạm vi (Out-of-Scope):**
  - Đặt thêm phòng cho đơn chưa nhận phòng (`Confirmed` / `PendingConfirmation`) hoặc đã kết thúc (`Completed` / `Cancelled`) — chỉ áp dụng cho đơn đang lưu trú (`CheckedIn`).
  - Tự động thu tiền hoặc tự động tạo giao dịch thanh toán trực tuyến khi xác nhận thêm phòng.
  - Cho phép Lễ tân tự ý nhập tay hoặc sửa đơn giá phòng/chiết khấu ngoài bảng giá hệ thống (tuân thủ nguyên tắc không tin cậy giá từ giao diện).
  - Gộp hóa đơn thanh toán chéo giữa hai đơn liên kết thành một giao dịch cổng thanh toán duy nhất (mỗi đơn thanh toán công nợ riêng của mình, đồng thời hiển thị tổng quan nhóm lưu trú để đối soát).

### 1.3. Đối tượng sử dụng

- **Lễ tân (Receptionist):**
  - Khởi tạo thao tác **Đặt thêm phòng** trực tiếp từ chi tiết đơn `CheckedIn` (trên Danh sách đặt phòng, Sơ đồ buồng phòng hoặc Lịch phân bổ phòng).
  - Xem trước tồn kho, chọn hạng phòng, khoảng ngày, gói giá, số phòng, phòng vật lý và nhập thông tin khách lưu trú cho phòng thêm, xác nhận khách đồng ý chi phí phát sinh và hoàn tất thêm phòng.
- **Quản lý khách sạn (Hotel Manager) & Quản trị chuỗi (Tenant Admin):**
  - Tra cứu đầy đủ lịch sử đặt thêm phòng, liên kết giữa đơn gốc và các đơn đặt thêm, tác động doanh thu/công nợ và Nhật ký kiểm toán lưu trú của từng chi nhánh phụ trách.
- **Khách hàng (Customer):**
  - Xem minh bạch thông tin các phòng đã đặt thêm (hoặc các đơn liên kết trong cùng nhóm lưu trú), chi tiết giá từng đêm phát sinh, tổng tiền cập nhật và số tiền còn phải thanh toán trên trang Đơn đặt phòng của tôi (ẩn toàn bộ ghi chú và thông tin nội bộ nhân viên).

### 1.4. Nguyên tắc nghiệp vụ cốt lõi (Business Rules)

- **BR-001 (Điều kiện trạng thái đơn gốc):** Thao tác Đặt thêm phòng CHỈ được phép thực hiện trên đơn đặt phòng đang ở trạng thái **`CheckedIn`** (đang lưu trú thực tế tại khách sạn) và thuộc đúng cơ sở khách sạn mà Lễ tân đang phụ trách.
- **BR-002 (Ràng buộc khoảng ngày lưu trú của phòng thêm):**
  - Ngày nhận của phòng thêm (`Ngày nhận phòng thêm`) phải lớn hơn hoặc bằng **Ngày hiện tại của khách sạn** (theo múi giờ khách sạn) và nhỏ hơn `Ngày trả phòng thêm`.
  - Ngày trả của phòng thêm (`Ngày trả phòng thêm`) phải lớn hơn `Ngày nhận phòng thêm`; mặc định khởi tạo bằng `Ngày trả phòng hiện tại của đơn gốc` (có thể chọn sớm hơn hoặc kéo dài thêm nhưng không vượt quá giới hạn tối đa `30 đêm` cho mỗi lần thêm).
- **BR-003 (Quy tắc gộp đơn vs Đơn liên kết theo Ngữ cảnh nghiệp vụ):**
  - **Chế độ Gộp trực tiếp vào đơn gốc (`SameBookingMerge`):** CHỈ áp dụng khi phòng thêm có **cùng hạng phòng**, **cùng ngày nhận phòng** với đơn gốc (`Ngày nhận thêm == Ngày nhận đơn gốc == Ngày hiện tại`), **cùng ngày trả phòng** với đơn gốc (`Ngày trả thêm == Ngày trả đơn gốc`) và **cùng gói giá** với đơn gốc → hệ thống gộp thẳng các phòng mới vào đơn gốc (tăng `Số lượng phòng`, thêm phân bổ phòng mới, thêm khách lưu trú theo chỉ số phòng tiếp theo, cộng chi phí phát sinh vào tổng tiền đơn gốc).
  - **Chế độ Tạo đơn liên kết (`LinkedBooking`):** Áp dụng cho mọi trường hợp còn lại — bao gồm khi phòng thêm **bắt đầu từ ngày giữa kỳ** (`Ngày nhận thêm > Ngày nhận đơn gốc`, dù nhận ngay hôm nay hay từ ngày mai), **khác hạng phòng**, **khác ngày trả phòng**, hoặc **khác gói giá** → hệ thống tự động tạo một đơn đặt phòng mới gắn liên kết `Đơn gốc (ParentBooking)` cùng mã nhóm lưu trú; đơn liên kết có trạng thái `CheckedIn` (nếu nhận ngay trong ngày hiện tại và đã gán đủ phòng sạch) hoặc `Confirmed` (nếu nhận từ ngày hôm sau), bảo toàn tuyệt đối tính đồng nhất 1 hạng phòng / 1 khoảng ngày / 1 gói giá trên mỗi đơn đặt phòng.
- **BR-004 (An toàn phòng vật lý & Kiểm tra tồn kho thời gian thực):**
  - Kiểm tra tồn kho khả dụng của hạng phòng muốn thêm trên toàn bộ từng đêm trong khoảng `[Ngày nhận thêm, Ngày trả thêm)` (tính cả các đơn đang giữ chỗ chưa gán phòng và các lịch đóng phòng).
  - Nếu **nhận phòng ngay trong ngày hiện tại**: bắt buộc phải chọn đủ số lượng phòng vật lý (`N` phòng) đang hoạt động, ở trạng thái sạch sẵn sàng (`Clean` / `Inspected`), không đang có khách (`Occupied`), không trùng lịch đóng phòng (`RoomClosure`) và không xung đột khung giờ + khoảng đệm chuyển giao với đơn khác trên Lịch phân bổ phòng (`RM-018`).
  - Nếu **nhận phòng từ ngày hôm sau trở đi**: cho phép chọn trước `0..N` phòng vật lý không xung đột trong khoảng ngày lưu trú (hoặc để trống để gán phòng sau trước khi khách nhận phòng).
- **BR-005 (Báo giá động 100% tại máy chủ & Chống lệch giá):**
  - Giá từng đêm của phòng thêm được tính 100% tại máy chủ dựa trên bảng giá và ghi đè giá hiện hành (`RM-011`) của hạng phòng + gói giá được chọn (chặn các ngày có hạn chế đóng nhận `CTA` / đóng trả `CTD` hoặc gói giá đang ngừng mở bán), nhân với số phòng thêm và làm tròn `1.000 VNĐ`. **Không áp dụng phụ thu nhận phòng sớm (`RM-019`)** đối với phòng đặt thêm trong kỳ lưu trú dù nhận ngay trước `StandardCheckInTime`.
  - Tại thời điểm xác nhận, máy chủ tính lại toàn bộ chi phí độc lập; nếu tổng chi phí phát sinh khác với giá trị hiển thị ở bước Xem trước (do Quản lý vừa đổi giá hoặc tồn kho vừa thay đổi), hệ thống từ chối giao dịch và yêu cầu Lễ tân tải lại Xem trước mới nhất.
- **BR-006 (Tách bạch Chi phí & Thanh toán — Nhất quán RM-016 / RM-017 / RM-019 / RM-020):**
  - Chi phí đặt thêm phòng được cộng vào `Tổng tiền` của đơn gốc (ở chế độ Gộp đơn) hoặc ghi nhận là `Tổng tiền` của đơn liên kết mới (ở chế độ Đơn liên kết), cập nhật lại `Công nợ còn lại` và `Trạng thái thanh toán` (`Chưa thanh toán` / `Thanh toán một phần`), và **tuyệt đối không tự tạo giao dịch thanh toán**.
- **BR-007 (Giao dịch nguyên tử, Khóa đồng thời & Kiểm toán):** Toàn bộ quá trình tạo phân bổ phòng, cập nhật trạng thái phòng vật lý (`Occupied` nếu nhận ngay, `Reserved` nếu nhận từ ngày sau), cập nhật thông tin khách lưu trú, lưu lịch sử đặt thêm phòng và ghi Nhật ký kiểm toán lưu trú PHẢI diễn ra trong một giao dịch nguyên tử có khóa đồng thời trên hạng phòng/phòng vật lý và đơn gốc.

---

## Clarifications

### Session 2026-12-01

- Q: Khi khách đang lưu trú muốn đặt thêm phòng cùng hạng bắt đầu từ giữa kỳ (`Ngày nhận thêm > Ngày nhận đơn gốc`), hệ thống nên gộp thẳng vào đơn gốc hay luôn tạo Đơn liên kết (`LinkedBooking`)? → A: **Option A** — Chỉ gộp vào đơn gốc khi cùng hạng phòng, cùng ngày nhận phòng (`Ngày nhận thêm == Ngày nhận đơn gốc == Ngày hiện tại`), cùng ngày trả phòng và cùng gói giá; mọi trường hợp thêm phòng từ ngày giữa kỳ (`Ngày nhận thêm > Ngày nhận đơn gốc`), khác hạng, khác ngày trả hoặc khác gói giá đều tự động tạo Đơn liên kết (`LinkedBooking`) gắn `ParentBookingId`.
- Q: Nếu khách đặt thêm phòng nhận ngay trong hôm nay nhưng sớm hơn giờ nhận phòng tiêu chuẩn (`StandardCheckInTime`), có áp dụng phụ thu nhận phòng sớm (`RM-019`) không? → A: **Option A** — Không áp dụng phụ thu nhận phòng sớm (`RM-019`) cho phòng đặt thêm trong kỳ lưu trú; chỉ tính đúng đơn giá từng đêm theo bảng giá động hiện hành.
- Q: Khi tạo Đơn liên kết (`LinkedBooking`) từ đơn gốc có tài khoản (`GuestId != null`), đơn liên kết có kế thừa `GuestId` để xuất hiện trên `/my-bookings` và cho phép thanh toán trực tuyến không? → A: **Option A** — Tự động kế thừa `GuestId` từ đơn gốc (giữ `null` nếu đơn gốc là khách vãng lai), hiển thị kèm nhãn liên kết trên `/my-bookings` và hỗ trợ thanh toán trực tuyến đầy đủ.
- Q: Khi Lễ tân bấm Check-out trên Đơn gốc trong khi vẫn còn Đơn liên kết (`LinkedBooking`) đang lưu trú hoặc còn công nợ, hệ thống nên xử lý thế nào? → A: **Option A** — Cho phép Check-out độc lập từng đơn nhưng hiển thị banner nhắc nhở không chặn trên hộp thoại Check-out liệt kê mã đơn, trạng thái và công nợ còn lại của các đơn liên kết trong cùng nhóm lưu trú.

---

## 2. Kịch bản người dùng & Kiểm thử (User Scenarios & Testing)

### User Story 1 — Xem trước Khả dụng & Báo giá Đặt thêm Phòng (Priority: P1)

Khi khách đang lưu trú (`CheckedIn`) muốn đặt thêm phòng (cho người thân/đồng nghiệp mới tới), Lễ tân mở hộp thoại **Đặt thêm phòng** từ hồ sơ đơn hiện tại, chọn hạng phòng (mặc định là hạng phòng hiện tại), khoảng ngày (mặc định từ hôm nay đến ngày trả phòng của đơn), gói giá và số lượng phòng cần thêm để xem ngay tồn kho còn trống, bảng giá chi tiết từng đêm, danh sách phòng vật lý khả dụng và chế độ xử lý (Gộp vào đơn hiện tại hay Tạo đơn liên kết).

**Why this priority:** Bước Xem trước cung cấp đầy đủ thông tin giá và phòng trống chính xác từ máy chủ để Lễ tân báo giá minh bạch cho khách trước khi xác nhận giao dịch.

**Independent Test:** Mở hộp thoại Đặt thêm phòng từ (a) đơn `CheckedIn` nhận phòng ngay hôm nay (`01/12 → 03/12`, hôm nay `01/12`) chọn cùng hạng phòng + cùng ngày nhận/trả + cùng gói giá → hiển thị chế độ **Gộp vào đơn hiện tại (`SameBookingMerge`)**; và (b) đơn `CheckedIn` đang ở giữa kỳ (`01/12 → 04/12`, hôm nay `02/12`) chọn cùng hạng `02/12 → 04/12` hoặc chọn khác hạng phòng / ngày nhận từ ngày mai → hiển thị chế độ **Tạo đơn liên kết (`LinkedBooking`)**, kèm bảng giá từng đêm đúng theo bảng giá hiện hành, số phòng trống và danh sách phòng vật lý đủ điều kiện.

**Acceptance Scenarios:**

1. **Given** đơn `CheckedIn` đang ở hạng `Deluxe` (`01/12 → 04/12`), hôm nay là `02/12` (giữa kỳ lưu trú, `Ngày nhận thêm > Ngày nhận đơn gốc`), **When** Lễ tân mở hộp thoại **Đặt thêm phòng**, **Then** biểu mẫu mặc định chọn hạng `Deluxe`, khoảng ngày `02/12 → 04/12` (2 đêm), số lượng `1` phòng, và hiển thị ngay kết quả Xem trước gồm đơn giá từng đêm, tổng chi phí phát sinh, chế độ **Tạo đơn liên kết trong cùng nhóm lưu trú (`LinkedBooking`)** (theo `BR-003`) và danh sách các phòng `Deluxe` đang trống sạch không xung đột.
2. **Given** đơn `CheckedIn` đang ở hạng `Deluxe` vừa nhận phòng hôm nay (`01/12 → 03/12`, hôm nay là `01/12`), **When** Lễ tân mở hộp thoại **Đặt thêm phòng** với cùng hạng `Deluxe`, cùng gói giá và khoảng ngày `01/12 → 03/12`, **Then** hệ thống hiển thị chế độ **Gộp vào đơn hiện tại (`SameBookingMerge`)** và danh sách các phòng `Deluxe` đang trống sạch không xung đột.
3. **Given** Lễ tân đổi lựa chọn sang hạng phòng `Suite Family` (khác hạng phòng gốc), đổi gói giá hoặc đổi ngày nhận sang `03/12`, **When** hệ thống tải lại Xem trước, **Then** giao diện tự cập nhật bảng giá tương ứng, hiển thị rõ chế độ **Tạo đơn liên kết trong cùng nhóm lưu trú (`LinkedBooking`)** và danh sách phòng khả dụng.
4. **Given** hạng phòng được chọn đã hết tồn kho trong 1 đêm bất kỳ thuộc khoảng ngày yêu cầu (hoặc có hạn chế đóng nhận `CTA` / đóng trả `CTD`), **When** hệ thống chạy Xem trước, **Then** hệ thống hiển thị rõ lý do không khả dụng (hết phòng đêm nào hoặc bị chặn CTA/CTD) và khóa nút Xác nhận.

---

### User Story 2 — Xác nhận Đặt thêm Phòng Cùng Hạng & Gộp trực tiếp vào Đơn Hiện tại (Priority: P1)

Khi khách vừa Check-in trong ngày hôm nay (`Ngày nhận đơn gốc == Ngày hiện tại`) và đồng ý báo giá thêm phòng **cùng hạng**, **cùng gói giá**, **nhận ngay trong hôm nay** và **trả cùng ngày** với đơn gốc (`BR-003`), Lễ tân chọn đủ phòng vật lý sạch, nhập (hoặc giữ mặc định) thông tin khách lưu trú cho phòng thêm, xác nhận khách đồng ý chi phí và hoàn tất — hệ thống gộp thẳng phòng mới vào đơn hiện tại (`SameBookingMerge`) trong một giao dịch nguyên tử.

**Why this priority:** Khi gia đình/nhóm bạn nhận phòng cùng ngày muốn lấy thêm 1 phòng giống hệt phòng đang ở cho toàn bộ kỳ lưu trú, việc gộp thẳng giúp quản lý toàn bộ chi phí tập trung trên một đơn duy nhất mà vẫn giữ nguyên tính đồng nhất 1 khoảng ngày / 1 hạng phòng / 1 gói giá.

**Independent Test:** Với đơn `CheckedIn` nhận phòng hôm nay (`01/12 → 03/12`, hôm nay `01/12`), 1 phòng `201` (`Paid`, `2.000.000 ₫`, 2 đêm), thực hiện thêm `1` phòng `202` cùng hạng, cùng gói giá, cùng khoảng ngày `01/12 → 03/12` (`1.000.000 ₫/đêm`, phát sinh `2.000.000 ₫`) → kiểm tra đơn gốc tăng thành `2` phòng (`201`, `202`), phòng `202` chuyển `Occupied`, `TotalAmount` tăng lên `4.000.000 ₫`, `PaymentStatus` chuyển `PartiallyPaid`, `OutstandingAmount = 2.000.000 ₫` (không tạo giao dịch thanh toán), phòng `202` xuất hiện ngay trên Lịch phân bổ phòng và ghi nhận Nhật ký kiểm toán.

**Acceptance Scenarios:**

1. **Given** đơn `CheckedIn` 1 phòng nhận phòng hôm nay (`01/12 → 03/12`, hôm nay `01/12`, `Paid`, `2.000.000 ₫`), bước Xem trước báo khả dụng phòng sạch `202` cùng hạng, cùng gói giá, cùng khoảng ngày `01/12 → 03/12` (chế độ `SameBookingMerge`) với chi phí phát sinh `2.000.000 ₫`, **When** Lễ tân chọn phòng `202`, nhập tên khách lưu trú phòng mới, tick xác nhận khách đồng ý chi phí và bấm **Xác nhận thêm phòng**, **Then** đơn gốc cập nhật `Số phòng = 2`, tạo phân bổ phòng cho `202` từ thời điểm hiện tại đến ngày trả phòng, chuyển phòng `202` sang `Occupied`, cộng `2.000.000 ₫` vào `Tổng tiền`, chuyển `Trạng thái thanh toán` sang `Thanh toán một phần`, lưu lịch sử thêm phòng và ghi Nhật ký kiểm toán.
2. **Given** 2 Lễ tân cùng lúc bấm xác nhận chọn cùng phòng vật lý `202` cho 2 đơn khác nhau, **When** máy chủ xử lý đồng thời, **Then** chỉ 1 giao dịch thành công nhờ khóa đồng thời và giao dịch còn lại nhận thông báo lỗi phòng không còn khả dụng.
3. **Given** giá phòng của hạng đó vừa bị Quản lý thay đổi giữa lúc Xem trước và lúc bấm Xác nhận, **When** Lễ tân bấm Xác nhận, **Then** máy chủ từ chối giao dịch với thông báo giá đã thay đổi và tự động tải lại Xem trước mới nhất.

---

### User Story 3 — Đặt thêm Phòng Giữa Kỳ, Khác Hạng hoặc Khác Ngày/Gói giá (Tạo Đơn Liên kết trong Nhóm Lưu trú) (Priority: P1)

Khi khách đang lưu trú muốn đặt thêm phòng **bắt đầu từ ngày giữa kỳ** (`Ngày nhận thêm > Ngày nhận đơn gốc`, kể cả cùng hạng phòng và nhận ngay hôm nay), thuộc **hạng phòng khác** (ví dụ đang ở `Deluxe` muốn đặt thêm `Suite Family` cho bố mẹ), **khác ngày trả** hoặc **khác gói giá**, hệ thống tự động tạo một **Đơn đặt phòng liên kết (`LinkedBooking`)** gắn chặt với đơn gốc trong cùng nhóm lưu trú.

**Why this priority:** Trong thực tế khách rất thường đặt thêm phòng giữa kỳ nghỉ hoặc thêm hạng phòng khác cho người thân; cơ chế Đơn liên kết giữ trọn vẹn quy tắc mỗi đơn 1 hạng phòng / 1 khoảng ngày / 1 gói giá (`BR-003`) mà vẫn liên kết đối soát mạch lạc.

**Independent Test:** Từ đơn `CheckedIn` hạng `Deluxe` (`01/12 → 05/12`, hôm nay `02/12`), (a) đặt thêm 1 phòng cùng hạng `Deluxe` giữa kỳ nhận ngay hôm nay (`02/12 → 05/12`) → tạo đơn liên kết `CheckedIn` gắn `ParentBookingId = đơn gốc`, và (b) đặt thêm 1 phòng hạng `Suite Family` từ `03/12 → 05/12` (nhận từ ngày mai) → tạo mới đơn liên kết `Confirmed` gắn `ParentBookingId = đơn gốc`, trạng thái phòng được chọn chuyển `Reserved`, cả đơn gốc và đơn liên kết đều hiển thị danh sách phòng/đơn liên kết của nhau trên chi tiết đơn.

**Acceptance Scenarios:**

1. **Given** đơn `CheckedIn` hạng `Deluxe` (`01/12 → 04/12`), hôm nay là `02/12` (giữa kỳ lưu trú), **When** Lễ tân đặt thêm `1` phòng cùng hạng `Deluxe` nhận ngay hôm nay (`02/12 → 04/12`), xác minh giấy tờ tùy thân CCCD/Hộ chiếu cho khách lưu trú phòng mới và chọn phòng sạch `202`, **Then** hệ thống tạo đơn liên kết mới (`LinkedBooking`) ở trạng thái `CheckedIn` gắn `ParentBookingId = đơn gốc`, gán phòng `202` chuyển `Occupied`, tạo `0` giao dịch thanh toán (`Unpaid`), giữ nguyên khoảng ngày `01/12 → 04/12` của đơn gốc và ghi Nhật ký kiểm toán trên cả hai đơn. *(Lưu ý: Phòng thêm/Đơn liên kết chỉ kế thừa thông tin liên hệ người đặt; khách lưu trú thực tế tại phòng thêm vẫn PHẢI được xác minh định danh CCCD/Hộ chiếu theo quy chuẩn Check-in `012 FR-022`.)*
2. **Given** đơn `CheckedIn` hạng `Deluxe` (`01/12 → 05/12`), hôm nay là `02/12`, **When** Lễ tân đặt thêm `1` phòng hạng `Suite Family` nhận ngay hôm nay (`02/12 → 05/12`) và chọn phòng sạch `301`, **Then** hệ thống tạo đơn liên kết mới (`LinkedBooking`) ở trạng thái `CheckedIn`, gán phòng `301` chuyển `Occupied`, gắn liên kết với đơn gốc, tạo `0` giao dịch thanh toán (`Unpaid`), và ghi Nhật ký kiểm toán trên cả đơn gốc lẫn đơn mới.
3. **Given** đơn `CheckedIn` hạng `Deluxe` (`01/12 → 05/12`), **When** Lễ tân đặt thêm `1` phòng nhận từ ngày mai (`03/12 → 05/12`), **Then** hệ thống tạo đơn liên kết mới (`LinkedBooking`) ở trạng thái `Confirmed` (cho phép chọn trước phòng vật lý sang trạng thái `Reserved` hoặc để gán sau), liên kết chặt với đơn gốc và hiển thị ngay trên Lịch phân bổ phòng (`RM-018`).

---

### User Story 4 — Minh bạch Lịch sử Thêm phòng, Nhật ký Kiểm toán & Hiển thị Xuyên suốt 3 Cổng (Priority: P2)

Toàn bộ lịch sử đặt thêm phòng (phòng nào thêm vào lúc nào, số đêm, đơn giá, tổng chi phí phát sinh, người thực hiện, liên kết đơn gốc ↔ đơn thêm) được hiển thị đồng bộ trên Cổng Lễ tân, Cổng Quản lý, Lịch phân bổ phòng và trang Đơn đặt phòng của khách hàng.

**Why this priority:** Đảm bảo Lễ tân dễ dàng đối soát công nợ khi Check-out, Quản lý hậu kiểm doanh thu phát sinh đầy đủ và Khách hàng nắm rõ chi tiết các phòng đã thêm.

**Independent Test:** Sau khi hoàn tất 1 lượt thêm phòng gộp đơn và 1 lượt thêm phòng tạo đơn liên kết, kiểm tra trên `/frontdesk/reservations`, `/frontdesk/room-timeline`, `/manager/bookings` và `/my-bookings` → xác nhận mọi số liệu, danh sách phòng, công nợ và liên kết đơn khớp 100%, không rò rỉ ghi chú nội bộ sang Khách hàng.

**Acceptance Scenarios:**

1. **Given** đơn gốc vừa thực hiện thêm phòng (gộp đơn hoặc tạo đơn liên kết), **When** mở Chi tiết đơn trên Cổng Lễ tân và Cổng Quản lý, **Then** hiển thị mục **Lịch sử đặt thêm phòng** (thời điểm, hạng phòng, số phòng, phòng vật lý, chi phí phát sinh, người xử lý), danh sách **Đơn liên kết cùng nhóm lưu trú** (bấm chuyển nhanh sang xem chi tiết đơn liên kết) và mục tương ứng trong **Nhật ký kiểm toán lưu trú**.
2. **Given** cùng đơn trên, **When** Khách hàng mở trang **Đơn đặt phòng của tôi (`/my-bookings`)**, **Then** thấy rõ danh sách phòng cập nhật (hoặc đơn liên kết mới xuất hiện trong danh sách đơn của tôi kèm nhãn liên kết), chi phí phát sinh, tổng tiền và công nợ còn lại để thanh toán trực tuyến nếu muốn, **không** hiển thị ghi chú hay tên nhân viên nội bộ.

---

### Edge Cases (Các tình huống biên)

- **EC-01 (Đơn không ở trạng thái `CheckedIn`):** Đơn đang `Confirmed`, `Completed`, `Cancelled` hoặc `NoShow` → nút Đặt thêm phòng bị ẩn và máy chủ từ chối mọi yêu cầu Preview/Confirm.
- **EC-02 (Thêm nhiều phòng `RoomsCount > 1` trong một lần thao tác):** Khách muốn thêm cùng lúc `2` phòng nhận ngay hôm nay → hệ thống yêu cầu chọn đủ `2` phòng sạch không trùng nhau và không xung đột; nếu chỉ còn `1` phòng sạch thì Preview báo không đủ phòng sạch sẵn sàng nhận ngay.
- **EC-03 (Phòng vật lý đang dọn `Dirty`/`Cleaning` khi nhận ngay trong ngày):** Phòng trống lịch nhưng chưa dọn sạch → không được phép chọn cho chế độ nhận ngay hôm nay (hiển thị rõ lý do phòng chưa sạch); vẫn cho phép chọn trước nếu ngày nhận của phòng thêm là từ ngày mai trở đi.
- **EC-04 (Đơn gốc đã qua `RM-017` Gia hạn hoặc `RM-019` Early Check-in):** Khi gộp phòng thêm vào đơn gốc, các khoản phụ thu đã có (`EarlyCheckInFee`, chi phí gia hạn cũ) được bảo toàn tuyệt đối; chỉ cộng thêm đúng khoản chi phí phát sinh mới của các phòng thêm.
- **EC-05 (Trả phòng sớm `RM-020` sau khi đã đặt thêm phòng):** Với đơn gộp cùng ngày nhận (`SameBookingMerge`), tất cả các phòng trong đơn có chung khoảng ngày nên công thức `RM-020` tính chính xác theo `RoomsCount`; với phòng thêm từ ngày giữa kỳ (`LinkedBooking`), mỗi đơn liên kết có khoảng ngày lưu trú riêng và được xử lý Check-out / trả phòng sớm độc lập hoàn toàn.
- **EC-06 (Gói giá của đơn gốc đã bị ngừng mở bán tại thời điểm thêm phòng):** Nếu gói giá cũ của đơn gốc hiện `Inactive` hoặc bị hạn chế `CTA`/`CTD`, hệ thống tự động gợi ý danh sách các gói giá đang mở bán khác của hạng phòng đó để Lễ tân chọn gói thay thế (nhất quán với `RM-017`).

---

## 3. Yêu cầu chi tiết (Requirements)

### 3.1. Functional Requirements

- **FR-001 (Kiểm tra điều kiện & Cô lập chi nhánh):** Hệ thống PHẢI chỉ cho phép xem trước và thực hiện Đặt thêm phòng đối với đơn đang ở trạng thái `CheckedIn`, thuộc đúng cơ sở khách sạn mà người thao tác được phân công và đúng phạm vi doanh nghiệp/chuỗi.
- **FR-002 (Xem trước Khả dụng & Báo giá Thêm phòng):** Hệ thống PHẢI cung cấp thao tác Xem trước chỉ đọc (read-only) nhận vào: đơn gốc, hạng phòng muốn thêm, gói giá (tùy chọn — mặc định gói giá của đơn gốc nếu cùng hạng và còn mở bán), ngày nhận thêm, ngày trả thêm, và số lượng phòng muốn thêm (`1..10`); trả về:
  - Cờ khả dụng và lý do chặn cụ thể (nếu hết tồn kho, bị chặn `CTA`/`CTD`, gói giá ngừng mở bán, khoảng ngày không hợp lệ hoặc không đủ phòng sạch khi nhận ngay).
  - Chế độ xử lý dự kiến: **Gộp vào đơn hiện tại** hay **Tạo đơn liên kết**.
  - Danh sách gói giá đang mở bán khả dụng của hạng phòng được chọn.
  - Bảng kê chi tiết giá từng đêm, tổng chi phí phát sinh cho 1 phòng và toàn bộ số phòng thêm, tổng tiền và công nợ dự kiến sau khi thêm.
  - Danh sách phòng vật lý khả dụng thuộc hạng phòng được chọn (lọc phòng sạch & không xung đột khung giờ + khoảng đệm chuyển giao + lịch đóng phòng nếu nhận ngay; lọc phòng không xung đột nếu nhận từ ngày sau).
- **FR-003 (Xác nhận Đặt thêm phòng Nguyên tử — Chế độ Gộp đơn):** Khi thỏa điều kiện gộp đơn (cùng hạng phòng, cùng ngày nhận `Ngày nhận thêm == Ngày nhận đơn gốc == Ngày hiện tại`, cùng ngày trả phòng và cùng gói giá), trong một giao dịch nguyên tử có khóa đồng thời, hệ thống PHẢI: kiểm tra lại tồn kho, phòng sạch, xung đột và chống lệch giá so với Preview; tạo phân bổ phòng mới (`RoomAssignment`) từ thời điểm hiện tại đến ngày trả phòng cho từng phòng thêm; chuyển các phòng vật lý mới sang trạng thái `Occupied`; tăng số lượng phòng của đơn gốc; lưu thông tin khách lưu trú cho các phòng mới; cộng chi phí phát sinh vào `Tổng tiền` và cập nhật lại `Công nợ` / `Trạng thái thanh toán` (không tự tạo giao dịch thanh toán); lưu bản ghi lịch sử thêm phòng và Nhật ký kiểm toán lưu trú.
- **FR-004 (Xác nhận Đặt thêm phòng Nguyên tử — Chế độ Tạo đơn liên kết):** Khi phòng thêm bắt đầu từ ngày giữa kỳ (`Ngày nhận thêm > Ngày nhận đơn gốc`), khác hạng phòng, khác ngày trả phòng hoặc khác gói giá, trong một giao dịch nguyên tử có khóa đồng thời, hệ thống PHẢI: tạo mới một đơn đặt phòng liên kết gắn `Đơn gốc (ParentBookingId)` kế thừa `GuestId` (nếu đơn gốc có tài khoản) cùng thông tin người đặt & khách lưu trú; nếu nhận ngay hôm nay thì đặt trạng thái `CheckedIn` và chuyển các phòng được chọn sang `Occupied`; nếu nhận từ ngày hôm sau thì đặt trạng thái `Confirmed` và chuyển các phòng được chọn trước (nếu có) sang `Reserved`; không tự tạo giao dịch thanh toán (`Unpaid`); lưu lịch sử thêm phòng và ghi Nhật ký kiểm toán lưu trú trên cả đơn gốc và đơn liên kết.
- **FR-005 (Yêu cầu xác nhận đồng ý chi phí & Chống lệch giá):** Hệ thống PHẢI yêu cầu Lễ tân xác nhận khách hàng đã được thông báo và đồng ý khoản chi phí phát sinh; nếu tổng chi phí tính lại tại máy chủ khác với tổng chi phí ở bước Xem trước, máy chủ PHẢI từ chối giao dịch và yêu cầu tải lại Xem trước.
- **FR-006 (Lưu trữ Lịch sử Đặt thêm phòng & Liên kết Nhóm lưu trú):** Hệ thống PHẢI lưu trữ bền vững lịch sử mọi lượt đặt thêm phòng (đơn gốc, đơn liên kết nếu có, chế độ gộp/liên kết, hạng phòng, gói giá, khoảng ngày, số phòng thêm, danh sách phòng vật lý, chi phí phát sinh, người thực hiện, thời điểm và ghi chú) và cung cấp liên kết 2 chiều giữa đơn gốc và các đơn liên kết. Khi Lễ tân mở hộp thoại Check-out của đơn gốc (hoặc đơn liên kết), hệ thống cho phép Check-out độc lập từng đơn đồng thời hiển thị banner nhắc nhở không chặn liệt kê các đơn liên kết cùng nhóm còn đang lưu trú hoặc còn công nợ chưa thanh toán.
- **FR-007 (Đồng bộ Sơ đồ buồng phòng, Lịch phân bổ phòng & Chuông cảnh báo):** Ngay sau khi xác nhận đặt thêm phòng thành công, Sơ đồ buồng phòng (Room Rack), Lịch phân bổ phòng (`RM-018`) và Chuông cảnh báo lưu trú (`RM-020`) PHẢI phản ánh ngay lập tức các phòng và đơn mới mà không cần thao tác thủ công.
- **FR-008 (Trải nghiệm giao diện Lễ tân, Quản lý & Khách hàng):**
  - Bổ sung nút **Đặt thêm phòng** trên chi tiết đơn `CheckedIn` tại Cổng Lễ tân (Danh sách đặt phòng, Sơ đồ buồng phòng, Lịch phân bổ phòng); hộp thoại sử dụng bộ chọn custom (không dùng thẻ chọn mặc định của trình duyệt), dấu `*` đỏ không in đậm cho trường bắt buộc, tuân thủ Concept Lễ tân (`#99FF99` / `#808080`).
  - Hiển thị lịch sử thêm phòng, danh sách đơn liên kết và Nhật ký kiểm toán trên Cổng Lễ tân & Cổng Quản lý.
  - Hiển thị minh bạch các phòng đã thêm / đơn liên kết cùng công nợ cập nhật trên trang Đơn đặt phòng của khách hàng (`/my-bookings`), ẩn tuyệt đối ghi chú và tên nhân viên nội bộ.
- **FR-009 (Song ngữ Việt – Anh & Không dữ liệu ảo):** 100% nhãn, thông báo lỗi, chế độ gộp/liên kết, lịch sử thêm phòng và mục kiểm toán PHẢI hỗ trợ đầy đủ song ngữ Việt – Anh và sử dụng 100% dữ liệu thực từ hệ thống.

### 3.2. Key Entities (Thực thể dữ liệu chính)

- **Đơn đặt phòng (mở rộng liên kết nhóm lưu trú):**
  - Bổ sung tham chiếu `Đơn gốc (ParentBookingId)` (nullable — trỏ về đơn `CheckedIn` ban đầu đối với các đơn đặt thêm tạo theo chế độ Đơn liên kết) và cờ/thông tin định danh đơn đặt thêm trong kỳ lưu trú.
- **Lịch sử Đặt thêm phòng (`BookingRoomAddition`):**
  - Ghi nhận từng lần đặt thêm phòng cho mục đích đối soát: mã đơn gốc, mã đơn liên kết (nếu tạo đơn mới), chế độ (`Gộp đơn` / `Đơn liên kết`), hạng phòng, gói giá snapshot, khoảng ngày lưu trú (`Từ ngày`, `Đến ngày`), số phòng thêm, danh sách phòng vật lý đã gán, bảng giá từng đêm snapshot, tổng chi phí phát sinh, người xử lý, thời điểm và ghi chú.
- **Phân bổ phòng vật lý & Khách lưu trú theo phòng (tái sử dụng từ `RM-015`, `RM-018`):**
  - Bổ sung các bản ghi phân bổ phòng và danh sách khách lưu trú tương ứng cho các phòng vừa thêm.
- **Nhật ký kiểm toán lưu trú (mở rộng loại hành động):**
  - Bổ sung hành động kiểm toán **Đặt thêm phòng trong thời gian lưu trú**, lưu dữ liệu trước/sau (số phòng, danh sách phòng vật lý, tổng tiền, đơn liên kết).

---

## 4. Tiêu chí thành công (Success Criteria)

### Measurable Outcomes

- **SC-001 (Độ chính xác tồn kho & chống trùng phòng tuyệt đối):** 0% giao dịch đặt thêm phòng vượt quá tồn kho thực tế, vi phạm hạn chế `CTA`/`CTD`, hoặc gán trùng phòng vật lý đang `Occupied`/bảo trì/chưa dọn sạch (khi nhận ngay trong ngày), kể cả dưới yêu cầu đồng thời.
- **SC-002 (Độ chính xác báo giá & công nợ):** 100% lượt đặt thêm phòng tính đúng đơn giá từng đêm theo bảng giá hiện hành (làm tròn `1.000 VNĐ`), cộng đúng vào tổng tiền/công nợ và tạo `0` giao dịch thanh toán tự động.
- **SC-003 (Tính nhất quán liên kết & đồng bộ tức thời):** 100% lượt thêm phòng (cả chế độ Gộp đơn và chế độ Tạo đơn liên kết) đồng bộ tức thời lên Sơ đồ buồng phòng, Lịch phân bổ phòng và chi tiết đơn ở cả 3 cổng ngay sau khi giao dịch hoàn tất.
- **SC-004 (Tốc độ tác nghiệp tại quầy):** Lễ tân hoàn tất xem trước, chọn phòng và xác nhận đặt thêm phòng trong vòng dưới 45 giây kể từ khi mở hộp thoại.
- **SC-005 (Bảo mật & Minh bạch khách hàng):** 100% nỗ lực đặt thêm phòng ngoài chi nhánh phụ trách hoặc trên đơn không ở trạng thái `CheckedIn` bị từ chối; 0% thông tin nội bộ nhân viên bị rò rỉ sang trang Đơn đặt phòng của khách hàng.
- **SC-006 (Chất lượng song ngữ & kiểm thử):** 100% giao diện và thông báo hỗ trợ song ngữ Việt – Anh (0 văn bản cứng), và 100% bài kiểm thử quy tắc chọn chế độ Gộp/Liên kết, tính giá động, kiểm tra tồn kho/phòng sạch và chống lệch giá đạt ĐẠT.

---

## 5. Giả định & Phụ thuộc (Assumptions & Dependencies)

### 5.1. Giả định mặc định (Assumptions)

- **Quy tắc chọn chế độ Gộp đơn vs Tạo đơn liên kết:** Hệ thống tự động áp dụng chế độ **Gộp vào đơn hiện tại** CHỈ khi phòng thêm cùng hạng phòng, cùng ngày nhận (`Ngày nhận thêm == Ngày nhận đơn gốc == Ngày hiện tại`), cùng ngày trả phòng và cùng gói giá với đơn gốc; mọi trường hợp khác (thêm phòng từ ngày giữa kỳ, khác hạng phòng, khác ngày nhận/trả hoặc khác gói giá) tự động áp dụng chế độ **Tạo đơn liên kết** gắn `ParentBookingId` để bảo toàn tính toàn vẹn dữ liệu giá và tồn kho trên từng đơn.
- **Giới hạn mỗi lần thêm:** Tối đa `10` phòng và tối đa `30` đêm cho mỗi lần đặt thêm phòng để tránh thao tác nhầm.
- **Định danh khách khi nhận phòng ngay ở chế độ Đơn liên kết:** Kế thừa trạng thái đã xác minh định danh từ đơn gốc (người đặt đã xác minh CCCD/Hộ chiếu khi Check-in ban đầu), đồng thời cho phép Lễ tân nhập tên và thông tin liên hệ của khách lưu trú thực tế cho từng phòng thêm.
- **Thanh toán phần phát sinh:** Khách hàng thanh toán khoản phát sinh bằng các chức năng sẵn có (`Xác nhận đã thu tiền` tại quầy hoặc thanh toán trực tuyến trên `/my-bookings`).

### 5.2. Phụ thuộc liên phân hệ (Dependencies)

- **RM-011 (Quản lý Giá phòng):** Cung cấp bảng giá gốc, giá ghi đè theo ngày và hạn chế `CTA`/`CTD` để tính báo giá động từng đêm.
- **RM-016 (Thanh toán trực tuyến & Thu tiền quầy):** Tái sử dụng tính toán tổng đã thanh toán và công nợ còn lại.
- **RM-017 (Gia hạn lưu trú):** Kế thừa mô hình khóa đồng thời tồn kho, chống lệch giá giữa Preview/Confirm và chọn gói giá thay thế khi gói cũ ngừng mở bán.
- **RM-018 (Lịch phân bổ phòng & Gán đa phòng):** Kế thừa kiểm tra xung đột phòng vật lý theo ngày + giờ + khoảng đệm chuyển giao và hiển thị đa phòng trên Gantt Timeline.

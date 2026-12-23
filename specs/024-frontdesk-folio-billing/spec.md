# ĐẶC TẢ TÍNH NĂNG: QUẢN LÝ FOLIO, PHỤ THU DỊCH VỤ & HÓA ĐƠN LỄ TÂN (RM-024)

**Feature Branch:** `024-frontdesk-folio-billing`  
**Ngày tạo:** 2026-12-08  
**Trạng thái:** Clarified — Ready for Planning  
**Mã Roadmap:** `RM-024`  
**Wave:** Wave 1 — Vận hành nâng cao (All-in-One OTA + Integrated PMS)  
**Module:** Frontdesk Operations / Folio, Extra Services & Invoicing  
**Priority:** P1  
**Input:** `/speckit.specify RM-024` (dựa trên `docs/roadmap.md#RM-024`, hiện thực hóa phân hệ Folio đã khai báo phân quyền từ `RM-003`/`RM-008`/`RM-012` và liên kết `OperationalApprovalTicket.FolioId`, đồng bộ với Thanh toán `RM-016`, Gia hạn `RM-017`, Nhận phòng sớm `RM-019`, Trả phòng sớm/muộn `RM-020`, Đặt thêm phòng `RM-021`, và Thông báo/Email `RM-022`/`RM-023`)

---

## 1. Tổng quan (Overview)

### 1.1. Mục tiêu

Hoàn thiện phân hệ **Folio / Hóa đơn Lễ tân & Phụ thu Dịch vụ Gia tăng** khép kín toàn bộ vòng đời tài chính của mỗi lượt lưu trú — từ tiền phòng ban đầu, các khoản phát sinh lưu trú (gia hạn, nhận sớm, trả muộn/sớm, thêm phòng), đến phụ thu dịch vụ (Minibar, Giặt là, Ẩm thực, Đưa đón sân bay, Phí hư hỏng), quyết toán thu tiền/hoàn tiền và xuất hóa đơn chuẩn thương hiệu `Booking Hotel`:

- **Danh mục Dịch vụ Gia tăng chuẩn hóa tại Cổng Quản lý:** Quản lý khách sạn chủ động thiết lập bảng dịch vụ gia tăng của chi nhánh (tên song ngữ Việt – Anh, nhóm dịch vụ, đơn vị tính, đơn giá chuẩn, trạng thái mở bán); Lễ tân chỉ chọn từ danh mục khả dụng và nhập số lượng, máy chủ tính thành tiền 100% để loại bỏ hoàn toàn rủi ro nhập sai giá tại quầy.
- **Sổ cái Folio bất biến gắn 1–1 với Đơn đặt phòng:** Mỗi đơn đặt phòng có một hồ sơ **Folio** duy nhất tổng hợp tự động toàn bộ dòng chi phí (tiền phòng, gia hạn, phụ thu sớm/muộn, thêm phòng, dịch vụ gia tăng) và đối chiếu trực tiếp với lịch sử giao dịch thanh toán hiện có (`RM-016`) để số dư công nợ luôn khớp 100% giữa Đơn đặt phòng và Folio.
- **Kiểm soát chặt Hủy dòng & Giảm trừ qua Phê duyệt Ngoại lệ:** Tuân thủ nguyên tắc kế toán không xóa dòng đã ghi sổ; mọi thao tác hủy dòng phụ thu (`Void`) hoặc giảm trừ (`Adjustment`) đều phải có lý do bắt buộc, ghi nhật ký kiểm toán và đi qua quy trình phê duyệt của Quản lý khách sạn (nối trực tiếp vào phiếu phê duyệt ngoại lệ gắn mã Folio).
- **Trang Quản lý Folio & In Hóa đơn cho Lễ tân (`/frontdesk/folios`):** Thay thế trang chuyển hướng tạm thời bằng màn hình quản lý Folio chuyên nghiệp chuẩn Concept Lễ tân (`#99FF99` & `#808080`), hỗ trợ thêm dịch vụ nhanh, thu tiền/quyết toán, hoàn tiền và in/xuất bản hóa đơn sạch đẹp mang thương hiệu `Booking Hotel`.
- **Minh bạch Khách hàng & Doanh thu Dịch vụ Thật:** Khách hàng nhìn thấy chi tiết phụ thu dịch vụ công khai trên trang Đơn đặt phòng của tôi (`/my-bookings`) và thanh toán online phần còn thiếu; Báo cáo Quản lý khách sạn thay thế hoàn toàn tỷ lệ ước tính 12% bằng **100% doanh thu dịch vụ thật** từ các dòng dịch vụ trên Folio.

### 1.2. Phạm vi rõ ràng (Scope Boundaries)

- **Trong phạm vi (In-Scope):**
  - Quản lý Danh mục Dịch vụ Gia tăng của chi nhánh (Tạo, Sửa, Bật/Tắt hoạt động) dành cho Quản lý khách sạn (`/manager/services`).
  - Tự động khởi tạo Folio gắn 1–1 với Đơn đặt phòng (bao gồm khởi tạo bổ sung khi mở Folio của các đơn đặt phòng cũ đã tồn tại trước đó) và tự động ghi sổ (*Auto-Posting*) các khoản tiền phòng, gia hạn, nhận phòng sớm, trả phòng sớm/muộn, đặt thêm phòng.
  - Trang Quản lý Folio & Hóa đơn cho Lễ tân (`/frontdesk/folios`) và liên kết mở nhanh Folio từ chi tiết đơn đặt phòng (`/frontdesk/reservations`, `/frontdesk/check-in-out`): lọc theo trạng thái (`Đang mở` / `Đã quyết toán` / `Còn công nợ`), tìm theo mã Folio / mã đơn / tên khách / số phòng.
  - Ghi nhận phụ thu dịch vụ (`Minibar`, `Giặt là`, `Ẩm thực`, `Đưa đón sân bay`, `Phí hư hỏng`, `Khác`) vào Folio đang mở cho đơn ở trạng thái `Confirmed` hoặc `CheckedIn`, cập nhật tổng tiền & công nợ tức thời (hiển thị minh bạch trên `/my-bookings` và bản Hóa đơn, không gửi thông báo/email lẻ cho từng lần thêm dịch vụ).
  - Hủy dòng phụ thu dịch vụ (`Void`) hoặc ghi nhận khoản giảm trừ (`Adjustment`): Quản lý khách sạn thực hiện trực tiếp nếu có quyền duyệt ngoại lệ; Lễ tân gửi phiếu yêu cầu phê duyệt gắn `FolioId` sang Cổng Quản lý (`/manager/approvals`), khi Quản lý duyệt hệ thống tự động áp dụng lên Folio.
  - Quyết toán thu tiền / hoàn tiền trực tiếp từ Folio (tái sử dụng hoàn toàn luồng giao dịch thanh toán của `RM-016`) và chốt trạng thái `Đã quyết toán (Settled)` khi Check-out xong và hết công nợ.
  - Xem trước và **In / Xuất Hóa đơn (Print-ready Invoice)** chuẩn thương hiệu `Booking Hotel` song ngữ Việt – Anh, định dạng ngày theo ngôn ngữ (`DD/MM/YYYY` cho VI, `MM/DD/YYYY` cho EN).
  - Hiển thị bảng kê phụ thu dịch vụ công khai trên `/my-bookings` (ẩn ghi chú nội bộ và tên nhân viên) và cập nhật Báo cáo Quản lý lấy doanh thu dịch vụ thật 100% từ Folio.
- **Ngoài phạm vi (Out-of-Scope):**
  - Phát hành hóa đơn điện tử kết nối cơ quan thuế (VNPT/MISA/Viettel e-Invoice XML/chữ ký số).
  - Tách nhiều Folio con (Split Folio / Master-Company Folio) cho cùng một đơn đặt phòng (mỗi đơn gắn 1 Folio duy nhất ở phiên bản này).
  - Quản lý tồn kho vật tư Minibar (nhập/xuất kho từng chai nước trong kho khách sạn).
  - Tích hợp máy POS nhà hàng/spa bên ngoài.

### 1.3. Đối tượng sử dụng

- **Quản lý khách sạn (Hotel Manager):**
  - Thiết lập và quản lý danh mục dịch vụ gia tăng (Minibar, Giặt là, Đưa đón...) cùng đơn giá chuẩn của chi nhánh.
  - Xem toàn bộ Folio của chi nhánh, phê duyệt/từ chối các yêu cầu hủy dòng phụ thu hoặc giảm trừ từ Lễ tân, và theo dõi doanh thu dịch vụ thực tế trên Báo cáo Quản lý.
- **Lễ tân (Receptionist):**
  - Truy cập `/frontdesk/folios` để theo dõi các Folio đang mở/còn công nợ, ghi nhận phụ thu dịch vụ trong thời gian khách lưu trú, gửi yêu cầu hủy dòng/giảm trừ khi có sai sót, thu tiền quyết toán và in hóa đơn bàn giao cho khách khi Check-out.
- **Khách hàng (Customer):**
  - Xem minh bạch các khoản phụ thu dịch vụ phát sinh trên trang `/my-bookings`, nhận thông báo khi có phụ thu mới (hoặc khi hoàn tất trả phòng) và có thể thanh toán trực tuyến phần công nợ còn lại.

### 1.4. Nguyên tắc nghiệp vụ cốt lõi (Business Rules)

- **BR-001 (Quan hệ 1–1 & Tự động Đồng bộ Công nợ với Booking):**
  - Mỗi đơn đặt phòng gắn với đúng **01** Folio duy nhất (sinh mã `FL-YYYYMMDD-XXXXXX` duy nhất).
  - Tổng giá trị Folio (`GrandTotal = RoomChargesTotal + ServiceChargesTotal + FeeChargesTotal - AdjustmentTotal`) LUÔN khớp 100% với `Tổng tiền (TotalAmount)` của đơn đặt phòng; `PaidTotal` và `BalanceDue` tính trực tiếp từ lịch sử giao dịch thanh toán hiện hữu (`RM-016`) để tuyệt đối không tồn tại 2 con số công nợ khác nhau.
- **BR-002 (Backend-Authoritative cho Bảng giá Dịch vụ):**
  - Toàn bộ dịch vụ gia tăng (kể cả các mức phí hư hỏng phổ biến) đều dùng **đơn giá cố định** do Quản lý khách sạn cấu hình trong danh mục của chi nhánh; Lễ tân chỉ được chọn dịch vụ đang hoạt động (`IsActive = true`) thuộc đúng chi nhánh hiện tại và nhập số lượng nguyên dương (`1..99`), tuyệt đối không tự nhập tay đơn giá.
  - Máy chủ tự động lấy đơn giá chuẩn hiện hành của dịch vụ để tính thành tiền (`Quantity × UnitPrice`) và lưu bản sao (*snapshot*) tên dịch vụ + đơn giá tại thời điểm ghi sổ (để việc Quản lý đổi giá sau này không làm sai lệch các Folio cũ).
- **BR-003 (Nguyên tắc Kế toán Bất biến — Không Xóa Dòng):**
  - Mọi dòng đã ghi vào Folio (`FolioLineItem`) tuyệt đối KHÔNG bị xóa khỏi CSDL.
  - Khi cần hủy một dòng phụ thu dịch vụ nhập nhầm: đánh dấu dòng đó `Đã hủy (IsVoided = true)` kèm lý do bắt buộc, người duyệt và thời điểm; tổng tiền Folio & công nợ tự động tính lại từ các dòng chưa hủy.
- **BR-004 (Phân quyền & Luồng Phê duyệt Hủy dòng / Giảm trừ):**
  - Thêm phụ thu dịch vụ: yêu cầu quyền `Folios.AddCharge`, chỉ thực hiện trên Folio đang mở (`Open`) thuộc đơn đang ở trạng thái **`Confirmed`** (dịch vụ đặt trước như Đưa đón sân bay) hoặc **`CheckedIn`** (Minibar, Giặt là, Ẩm thực, Phí hư hỏng); từ chối tuyệt đối khi đơn đã `Completed`, `Cancelled` hoặc `NoShow`.
  - Hủy dòng phụ thu (`Void`) hoặc thêm khoản giảm trừ (`ManualAdjustment`): người có quyền phê duyệt ngoại lệ (Hotel Manager) được thực hiện trực tiếp kèm lý do; Lễ tân không có quyền duyệt ngoại lệ sẽ tạo phiếu yêu cầu phê duyệt (`OperationalApprovalTicket` gắn `FolioId`) để Hotel Manager duyệt tại `/manager/approvals`.
- **BR-005 (Chốt Folio khi Quyết toán & Check-out):**
  - Khi đơn đặt phòng chuyển sang `Completed` và `BalanceDue == 0`, Folio tự động chuyển trạng thái `Settled` (đã quyết toán, khóa không cho thêm phụ thu mới).
  - Nếu đơn được phép Check-out còn công nợ (theo quyền ngoại lệ `AllowCheckoutWithOutstandingBalance` ở `RM-017`), Folio giữ trạng thái `Open` cho đến khi khách thanh toán hết `BalanceDue` rồi mới tự động chuyển `Settled`.
  - Khi đơn bị `Cancelled` hoặc `NoShow` và không còn công nợ, Folio chuyển trạng thái `Void` (hoặc `Settled` nếu có thu phạt/hoàn tiền đã hoàn tất).
- **BR-006 (Ẩn Dữ liệu Nội bộ & Dữ liệu Báo cáo Thật 100%):**
  - Mọi ghi chú nội bộ nhân viên, tên nhân viên thao tác, lý do hủy dòng nội bộ đều ẩn tuyệt đối trên trang `/my-bookings` và bản in hóa đơn giao khách (bản in chỉ hiển thị các dòng hợp lệ chưa bị `Void`).
  - Báo cáo doanh thu dịch vụ bên Cổng Quản lý (`ManagerReport`) PHẢI tính từ tổng các dòng dịch vụ chưa hủy trên Folio (thay thế hoàn toàn công thức ước tính `12%` trước đây).

---

## Clarifications

### Session 2026-12-08

- Q: Lễ tân được phép ghi nhận phụ thu dịch vụ gia tăng (`Folios.AddCharge`) trên Folio của đơn đặt phòng ở những trạng thái nào? → A: **Option A** — Cho phép trên đơn `Confirmed` và `CheckedIn` (khi Folio đang `Open`); khóa khi đơn đã `Completed`, `Cancelled` hoặc `NoShow`.
- Q: Đối với các khoản phụ thu biến động như Phí hư hỏng / đền bù (`DamageFee`), hệ thống nên bắt buộc dùng đơn giá cố định trong danh mục dịch vụ hay cho phép Quản lý bật tùy chọn nhập số tiền linh hoạt cho từng mục cụ thể? → A: **Option A** — Toàn bộ dịch vụ dùng đơn giá cố định do Quản lý cấu hình trong danh mục `HotelExtraService` (Lễ tân chỉ chọn dịch vụ + số lượng, không nhập tay đơn giá).
- Q: Khi Lễ tân thêm một khoản phụ thu dịch vụ nhỏ (như Minibar, Giặt là) vào Folio của khách, hệ thống có nên gửi thông báo / email ngay cho từng lần thêm hay chỉ cập nhật minh bạch trên `/my-bookings` và bản Hóa đơn tổng kết? → A: **Option A** — Chỉ hiển thị minh bạch trên `/my-bookings` và bản Hóa đơn; không gửi thông báo/email lẻ cho từng lần thêm dịch vụ (vẫn gửi tổng kết khi thu tiền hoặc hoàn tất Check-out theo `RM-022`/`RM-023`).

---

## 2. Kịch bản người dùng & Kiểm thử (User Scenarios & Testing)

### User Story 1 — Quản lý Danh mục Dịch vụ Gia tăng tại Chi nhánh (Priority: P1)

Quản lý khách sạn truy cập mục **Dịch vụ gia tăng (`/manager/services`)** để tạo mới, chỉnh sửa đơn giá/tên song ngữ và bật/tắt trạng thái mở bán cho các dịch vụ của cơ sở (ví dụ: Nước suối Minibar `25.000 ₫/Chai`, Giặt ủi nhanh `80.000 ₫/Kg`, Đưa đón sân bay `350.000 ₫/Lượt`), làm nguồn dữ liệu chính thống cho Quầy Lễ tân ghi nhận phụ thu.

**Why this priority:** Không có danh mục dịch vụ chuẩn hóa thì Lễ tân không thể ghi phụ thu dịch vụ một cách an toàn theo nguyên tắc Backend-Authoritative.

**Independent Test:** Đăng nhập `HotelManager` → mở `/manager/services` → tạo 2 dịch vụ (`Minibar - Nước suối`, `25.000 ₫`; `Giặt là`, `80.000 ₫`) → sửa giá và tạm ngừng 1 dịch vụ → xác nhận dữ liệu lưu đúng chi nhánh, cô lập với chi nhánh khác, và Lễ tân không thể truy cập hoặc sửa bảng giá dịch vụ.

**Acceptance Scenarios:**

1. **Given** Quản lý khách sạn đã đăng nhập và chọn chi nhánh phụ trách, **When** tạo mới dịch vụ gia tăng với tên Việt/Anh, nhóm dịch vụ, đơn vị tính và đơn giá `25.000 ₫`, **Then** dịch vụ được lưu ở trạng thái `Đang hoạt động` và hiển thị ngay trong danh sách dịch vụ của chi nhánh.
2. **Given** một dịch vụ đã được ghi vào Folio cũ với giá `25.000 ₫`, **When** Quản lý cập nhật giá dịch vụ lên `30.000 ₫`, **Then** Folio cũ vẫn giữ nguyên đơn giá snapshot `25.000 ₫`, còn các lần ghi mới từ thời điểm này áp dụng giá `30.000 ₫`.
3. **Given** nhân viên Lễ tân cố tình truy cập API tạo/sửa/xóa danh mục dịch vụ gia tăng, **When** gửi yêu cầu, **Then** máy chủ từ chối (`403 Forbidden`).

---

### User Story 2 — Xem Folio, Ghi nhận Phụ thu Dịch vụ & Tự động Đồng bộ Công nợ (Priority: P1)

Lễ tân mở trang **Quản lý Folio (`/frontdesk/folios`)** hoặc bấm **Xem Folio** trực tiếp từ chi tiết đơn đặt phòng, xem đầy đủ bảng kê chi phí tự động (tiền phòng, gia hạn, phụ thu nhận sớm/trả muộn, thêm phòng) cùng lịch sử thanh toán, và thực hiện **Thêm phụ thu dịch vụ** (chọn dịch vụ từ danh mục + số lượng + ngày sử dụng) để hệ thống tự tính tiền và cập nhật công nợ tức thời.

**Why this priority:** Đây là nghiệp vụ cốt lõi hàng ngày tại quầy Lễ tân (khách dùng Minibar, gọi giặt là trong thời gian ở) và thay thế trực tiếp route `/frontdesk/folios` đang bị redirect rỗng.

**Independent Test:** Mở Folio của một đơn `CheckedIn` đã thanh toán đủ tiền phòng (`2.000.000 ₫`, `Paid`) → thêm `2` chai Nước suối (`25.000 ₫/chai`) và `1` lượt Giặt là (`80.000 ₫`) → kiểm tra Folio xuất hiện 2 dòng dịch vụ tổng `130.000 ₫`, `GrandTotal` và `Booking.TotalAmount` cùng tăng lên `2.130.000 ₫`, `BalanceDue = 130.000 ₫`, `Booking.PaymentStatus` chuyển `PartiallyPaid` (không tự tạo giao dịch thanh toán), và ghi Nhật ký kiểm toán.

**Acceptance Scenarios:**

1. **Given** Lễ tân truy cập `/frontdesk/folios`, **When** trang tải xong, **Then** hiển thị danh sách Folio thực tế của chi nhánh (không redirect về Dashboard) kèm bộ lọc trạng thái (`Tất cả`, `Đang mở`, `Đã quyết toán`, `Còn công nợ`) và ô tìm kiếm mã Folio/mã Booking/tên khách.
2. **Given** Lễ tân mở Folio đang `Open` của đơn `CheckedIn` và chọn dịch vụ `Minibar` số lượng `2`, **When** bấm **Ghi nhận phụ thu**, **Then** máy chủ tự tính `2 × UnitPrice`, thêm dòng `ServiceCharge` vào Folio, cộng vào `ServiceChargesTotal` / `GrandTotal` / `Booking.TotalAmount`, cập nhật `BalanceDue` và `PaymentStatus`, không tự tạo `PaymentTransaction`.
3. **Given** Folio đã ở trạng thái `Settled` (đã chốt quyết toán), **When** Lễ tân xem chi tiết Folio, **Then** nút Thêm phụ thu bị khóa và máy chủ từ chối mọi yêu cầu ghi thêm dòng mới.

---

### User Story 3 — Hủy dòng Phụ thu & Giảm trừ có Phê duyệt Ngoại lệ gắn `FolioId` (Priority: P2)

Khi Lễ tân lỡ ghi nhầm dịch vụ (nhầm phòng hoặc nhầm số lượng) hoặc khách được đồng ý giảm trừ một khoản phí trên Folio, Lễ tân gửi **Yêu cầu hủy dòng / giảm trừ** (bắt buộc nhập lý do) tạo phiếu phê duyệt ngoại lệ gắn đúng `FolioId`; Quản lý khách sạn xem và duyệt/từ chối tại `/manager/approvals` (hoặc Quản lý thao tác trực tiếp trên Folio), khi duyệt hệ thống tự động đánh dấu `Void` dòng nhầm hoặc ghi dòng giảm trừ âm và cập nhật lại công nợ.

**Why this priority:** Đóng kín lỗ hổng gian lận doanh thu tại quầy lễ tân và hiện thực hóa hoàn chỉnh trường `FolioId` đã thiết kế sẵn trên `OperationalApprovalTicket`.

**Independent Test:** Lễ tân bấm **Yêu cầu hủy dòng** trên 1 dòng dịch vụ `80.000 ₫` nhập nhầm → kiểm tra tạo mới phiếu `OperationalApprovalTicket` có `FolioId = folio.Id` ở trạng thái `Pending` → đăng nhập `HotelManager` duyệt phiếu tại `/manager/approvals` → xác nhận dòng dịch vụ chuyển `IsVoided = true`, `GrandTotal` và `BalanceDue` giảm đúng `80.000 ₫` và ghi Nhật ký kiểm toán.

**Acceptance Scenarios:**

1. **Given** Lễ tân không có quyền duyệt ngoại lệ muốn hủy dòng dịch vụ nhập nhầm trên Folio `Open`, **When** nhập lý do và bấm **Gửi yêu cầu hủy dòng**, **Then** hệ thống tạo phiếu phê duyệt ngoại lệ gắn `FolioId` ở trạng thái `Chờ duyệt` và chưa trừ tiền cho đến khi được Quản lý duyệt.
2. **Given** Quản lý khách sạn duyệt phiếu hủy dòng / giảm trừ trên `/manager/approvals`, **When** thao tác duyệt hoàn tất, **Then** dòng dịch vụ trên Folio được đánh dấu `IsVoided = true` (hoặc thêm dòng `ManualAdjustment` âm), `GrandTotal` / `BalanceDue` / `Booking.TotalAmount` cập nhật tức thời.

---

### User Story 4 — Quyết toán Folio & In Hóa đơn chuẩn Thương hiệu `Booking Hotel` (Priority: P1)

Từ màn hình chi tiết Folio, Lễ tân có thể thu phần công nợ còn lại (`Folios.Settle`) hoặc xác nhận hoàn tiền (`Folios.Refund`), chốt Folio khi hoàn tất lưu trú và bấm **In hóa đơn (Print Invoice)** để mở bản hóa đơn trình bày sạch sẽ chuẩn thương hiệu `Booking Hotel` (logo tách rời, thông tin khách sạn, mã Folio, mã đơn, thông tin khách, bảng kê chi tiết từng dòng hợp lệ, tổng đã thanh toán, số dư còn lại) đúng định dạng ngày theo ngôn ngữ (`DD/MM/YYYY` cho VI, `MM/DD/YYYY` cho EN).

**Why this priority:** Bản hóa đơn chi tiết bàn giao cho khách khi trả phòng là yêu cầu bắt buộc của bất kỳ hệ thống PMS/khách sạn nào.

**Independent Test:** Với Folio có tiền phòng + 1 lần gia hạn + 2 khoản dịch vụ Minibar/Giặt là và 1 dòng đã bị `Void`, thực hiện thu đủ phần `BalanceDue` → bấm **In hóa đơn** → xác nhận bản in hiển thị đầy đủ các dòng hợp lệ (ẩn dòng đã `Void` và ẩn ghi chú nội bộ), tổng tiền = tổng đã thanh toán, số dư = `0 ₫`, đúng chuẩn tên thương hiệu `Booking Hotel` và đúng định dạng ngày VI/EN.

**Acceptance Scenarios:**

1. **Given** Folio có `BalanceDue = 130.000 ₫`, **When** Lễ tân bấm **Thu tiền** trên màn hình Folio và xác nhận phương thức thanh toán, **Then** tạo bản ghi `PaymentTransaction` mới, cập nhật `PaidTotal`, đưa `BalanceDue` về `0 ₫` và đồng bộ `Booking.PaymentStatus = Paid`.
2. **Given** Lễ tân bấm **In hóa đơn** trên chi tiết Folio, **When** hộp thoại xem trước/in mở ra, **Then** hiển thị đầy đủ thông tin khách sạn, mã Folio, mã Booking, ngày lưu trú theo chuẩn VI/EN, bảng kê các dòng chưa hủy, tổng cộng, đã thanh toán, còn lại và không chứa bất kỳ thông tin nội bộ nào.

---

### User Story 5 — Minh bạch Phụ thu Dịch vụ cho Khách hàng & Báo cáo Doanh thu Dịch vụ Thật (Priority: P2)

Khách hàng mở chi tiết đơn trên `/my-bookings` nhìn thấy đầy đủ các khoản phụ thu dịch vụ phát sinh (tên dịch vụ theo ngôn ngữ đang chọn, số lượng, thành tiền, công nợ cập nhật để thanh toán trực tuyến nếu muốn), đồng thời Báo cáo Quản lý (`/manager/reports`) tổng hợp doanh thu dịch vụ 100% từ các dòng `ServiceCharge` thực tế trên Folio thay cho con số ước tính 12%.

**Why this priority:** Đảm bảo minh bạch tài chính với khách hàng và tuân thủ tuyệt đối nguyên tắc Hiến pháp X (Zero Mock / Fake Data) trong báo cáo doanh thu.

**Independent Test:** Ghi nhận `130.000 ₫` dịch vụ vào Folio của 1 đơn có tài khoản khách hàng → (a) đăng nhập `Customer` mở `/my-bookings` thấy mục Phụ thu dịch vụ `130.000 ₫` và số tiền cần thanh toán tăng thêm `130.000 ₫` (không thấy dòng đã `Void` hay ghi chú nội bộ); (b) đăng nhập `HotelManager` mở `/manager/reports` thấy doanh thu dịch vụ phản ánh chính xác `130.000 ₫` (0 dữ liệu giả lập 12%).

**Acceptance Scenarios:**

1. **Given** đơn đặt phòng có phụ thu dịch vụ chưa hủy trên Folio, **When** Khách hàng xem chi tiết đơn trên `/my-bookings`, **Then** hiển thị danh sách phụ thu dịch vụ công khai, tổng tiền và công nợ cập nhật, cho phép bấm Thanh toán phần công nợ còn lại trực tuyến.
2. **Given** chi nhánh chưa phát sinh phụ thu dịch vụ nào trong kỳ báo cáo, **When** Quản lý xem Báo cáo Quản lý, **Then** doanh thu dịch vụ hiển thị chính xác `0 ₫` (không tự nhân 12% doanh thu phòng).

---

### Edge Cases (Các tình huống biên)

- **EC-01 (Đơn đặt phòng cũ đã tạo trước khi có `RM-024`):** Khi Lễ tân mở danh sách `/frontdesk/folios` hoặc mở chi tiết Folio của đơn cũ chưa có bản ghi Folio, hệ thống tự động khởi tạo Folio tương ứng (backfill an toàn với dòng tiền phòng, gia hạn, phụ thu sớm/muộn đã có của đơn) để mọi đơn đều hoạt động liền mạch.
- **EC-02 (Hủy dòng phụ thu làm `PaidTotal > GrandTotal`):** Nếu khách đã thanh toán đủ nhưng sau đó Quản lý duyệt hủy một dòng dịch vụ (ví dụ trả lại đồ Minibar chưa khui), `BalanceDue` được giữ ở `0 ₫` và hệ thống hiển thị rõ khoản tiền thừa cần hoàn (`OverpaidAmount`) để Lễ tân xử lý hoàn tiền (`Folios.Refund`).
- **EC-03 (Đơn đặt phòng có nhiều phòng `RoomsCount > 1` hoặc có Đơn liên kết `RM-021`):** Đơn gộp cùng booking dùng chung 1 Folio; đơn liên kết (`LinkedBooking`) có Folio riêng của đơn liên kết đó (hiển thị liên kết chéo để Lễ tân dễ đối soát).
- **EC-04 (Dịch vụ bị Quản lý tắt hoạt động sau khi đã ghi vào Folio):** Dịch vụ đã tắt không còn xuất hiện trong danh sách chọn thêm mới ở Quầy Lễ tân, nhưng các dòng đã ghi trước đó trên Folio vẫn hiển thị đầy đủ từ dữ liệu snapshot.
- **EC-05 (Thao tác ghi phụ thu đồng thời với thao tác Check-out):** Hệ thống dùng khóa đồng thời trên đơn đặt phòng (`BookingLock`) để ngăn trường hợp vừa Check-out chốt Folio vừa ghi thêm phụ thu dịch vụ ở cùng một thời điểm.

---

## 3. Yêu cầu chi tiết (Requirements)

### 3.1. Functional Requirements

- **FR-001 (Quản lý Danh mục Dịch vụ Gia tăng Chi nhánh):** Hệ thống PHẢI cho phép Quản lý khách sạn (đúng chi nhánh phụ trách) tạo mới, cập nhật và bật/tắt trạng thái các dịch vụ gia tăng (`Minibar`, `Giặt là`, `Ẩm thực`, `Đưa đón sân bay`, `Phí hư hỏng`, `Khác`) kèm tên song ngữ Việt – Anh, đơn vị tính và đơn giá `>= 0`.
- **FR-002 (Khởi tạo & Đồng bộ Tự động Folio 1–1 với Booking):** Hệ thống PHẢI bảo đảm mỗi đơn đặt phòng có đúng 01 Folio duy nhất (mã `FL-...`), tự động ghi sổ các dòng `RoomCharge`, `StayExtension`, `AddedRoom`, `EarlyCheckInFee`, `LateCheckOutFee`, `EarlyCheckOutPenalty`, và hỗ trợ tự khởi tạo an toàn cho các đơn cũ chưa có Folio.
- **FR-003 (Trang Quản lý Folio Lễ tân `/frontdesk/folios`):** Hệ thống PHẢI thay thế đường dẫn chuyển hướng tạm thời `/frontdesk/folios` bằng trang Danh sách & Chi tiết Folio (bảo vệ bằng quyền `Folios.View` và cô lập theo chi nhánh phân công), hỗ trợ lọc theo trạng thái (`Đang mở` / `Đã quyết toán` / `Đã hủy` / `Còn công nợ`) và tìm kiếm mã Folio/mã đơn/tên khách/số phòng.
- **FR-004 (Ghi nhận Phụ thu Dịch vụ Chuẩn Backend-Authoritative):** Hệ thống PHẢI cho phép Lễ tân có quyền `Folios.AddCharge` thêm phụ thu dịch vụ từ danh mục đang hoạt động của chi nhánh (nhập số lượng `1..99`, ngày sử dụng, ghi chú tùy chọn) vào Folio đang `Open`; máy chủ tự tính thành tiền từ đơn giá chuẩn, lưu snapshot, cập nhật `GrandTotal` / `BalanceDue` / `Booking.TotalAmount` / `PaymentStatus` (không tự tạo giao dịch thanh toán) và ghi Nhật ký kiểm toán.
- **FR-005 (Hủy dòng Phụ thu & Giảm trừ qua Phê duyệt Ngoại lệ):** Hệ thống PHẢI cấm xóa cứng dòng Folio; thao tác hủy dòng (`Void`) hoặc giảm trừ (`ManualAdjustment`) PHẢI ghi nhận lý do bắt buộc — Quản lý khách sạn có quyền duyệt ngoại lệ thực hiện trực tiếp, Lễ tân gửi phiếu `OperationalApprovalTicket` gắn `FolioId` để Quản lý duyệt tại `/manager/approvals` rồi tự động áp dụng lên Folio.
- **FR-006 (Quyết toán Thu tiền, Hoàn tiền & Chốt Folio):** Hệ thống PHẢI tích hợp trực tiếp nút Thu tiền (`Folios.Settle`) và Hoàn tiền (`Folios.Refund`) trên chi tiết Folio tái sử dụng `PaymentTransaction` (`RM-016`), tự động chuyển Folio sang `Settled` khi đơn đã `Completed` và hết công nợ.
- **FR-007 (Xem trước & In Hóa đơn chuẩn Thương hiệu `Booking Hotel`):** Hệ thống PHẢI cung cấp chế độ xem trước và in hóa đơn (Print-ready) từ chi tiết Folio hiển thị đầy đủ thông tin khách sạn, mã Folio, mã đơn, thông tin khách, bảng kê các dòng hợp lệ (ẩn dòng đã `Void` và ghi chú nội bộ), tổng tiền, đã thanh toán, số dư còn lại, tên thương hiệu `Booking Hotel` và định dạng ngày chuẩn VI (`DD/MM/YYYY`) / EN (`MM/DD/YYYY`).
- **FR-008 (Minh bạch trên Trang Khách hàng `/my-bookings`):** Trang chi tiết đơn của khách hàng PHẢI hiển thị danh sách phụ thu dịch vụ công khai (chỉ các dòng chưa `Void`, theo ngôn ngữ hiện tại, ẩn ghi chú và tên nhân viên) cùng tổng công nợ cập nhật để khách thanh toán trực tuyến; KHÔNG phát sinh thông báo/email lẻ cho từng lần thêm dịch vụ nhỏ (chỉ giữ thông báo/email tổng kết khi thanh toán hoặc hoàn tất trả phòng theo `RM-022`/`RM-023`).
- **FR-009 (Báo cáo Doanh thu Dịch vụ Thật 100%):** Báo cáo doanh thu dịch vụ bên Cổng Quản lý PHẢI tổng hợp trực tiếp từ các dòng `ServiceCharge` chưa bị hủy trên Folio, loại bỏ hoàn toàn phép ước tính `12%` doanh thu phòng.
- **FR-010 (Song ngữ Việt – Anh, Định dạng ngày chuẩn & Zero Mock Data):** 100% nhãn, nhóm dịch vụ, trạng thái Folio, hóa đơn in và thông báo lỗi PHẢI hỗ trợ song ngữ Việt – Anh (0 văn bản cứng), dùng chuẩn ngày `DD/MM/YYYY` (VI) / `MM/DD/YYYY` (EN), dùng bộ chọn custom (0 thẻ `<select>` thuần) và 100% dữ liệu thật.

### 3.2. Key Entities (Thực thể dữ liệu chính)

- **Dịch vụ Gia tăng Chi nhánh (`HotelExtraService`):**
  - Thuộc tính chính: mã dịch vụ, mã doanh nghiệp/chuỗi, mã khách sạn, tên Tiếng Việt, tên Tiếng Anh, nhóm dịch vụ (`Minibar`, `Laundry`, `FoodAndBeverage`, `AirportTransfer`, `DamageFee`, `Other`), đơn vị tính (VI/EN), đơn giá chuẩn (`UnitPrice`), trạng thái mở bán (`IsActive`).
- **Hồ sơ Hóa đơn (`Folio`):**
  - Thuộc tính chính: mã Folio (`FolioNumber`), mã doanh nghiệp/chuỗi, mã khách sạn, mã đơn đặt phòng (`BookingId`, duy nhất 1–1), trạng thái (`Open`, `Settled`, `Void`), tổng tiền phòng, tổng dịch vụ gia tăng, tổng phụ thu/phạt, tổng giảm trừ, tổng phải thanh toán (`GrandTotal`), thời điểm quyết toán (`SettledAt`).
- **Dòng Hạch toán Folio (`FolioLineItem`):**
  - Thuộc tính chính: mã dòng, mã Folio (`FolioId`), loại dòng (`RoomCharge`, `StayExtension`, `AddedRoom`, `EarlyCheckInFee`, `LateCheckOutFee`, `EarlyCheckOutPenalty`, `ServiceCharge`, `ManualAdjustment`), mã dịch vụ gia tăng (`ExtraServiceId`, tùy chọn), tên/mô tả snapshot (VI/EN), số lượng, đơn giá snapshot, thành tiền, ngày phát sinh, ghi chú nội bộ, cờ hủy dòng (`IsVoided`), lý do hủy, thời điểm hủy, mã phiếu phê duyệt ngoại lệ (`ApprovalTicketId`, tùy chọn).

---

## 4. Tiêu chí thành công (Success Criteria)

### Measurable Outcomes

- **SC-001 (Nhất quán tài chính tuyệt đối):** 100% Folio có `GrandTotal` và `BalanceDue` khớp chính xác `100%` với `TotalAmount` và `OutstandingAmount` của đơn đặt phòng tương ứng ở mọi thời điểm (sau khi thêm dịch vụ, gia hạn, hủy dòng hay thu tiền).
- **SC-002 (Toàn vẹn kế toán & Phân quyền):** 0% dòng Folio bị xóa vật lý; 100% thao tác hủy dòng/giảm trừ bởi nhân viên không có quyền duyệt đều đi qua phiếu phê duyệt gắn `FolioId`; 0% Lễ tân có thể sửa đơn giá dịch vụ.
- **SC-003 (Tốc độ tác nghiệp tại quầy):** Lễ tân có thể mở Folio, thêm phụ thu Minibar/Giặt là và xem công nợ cập nhật trong vòng dưới `20 giây`, và mở bản in hóa đơn trong `1` lần bấm.
- **SC-004 (Loại bỏ hoàn toàn dữ liệu ước tính):** 100% chỉ số doanh thu dịch vụ trên Báo cáo Quản lý phản ánh đúng tổng dòng dịch vụ thực tế trên Folio (0% số liệu ước tính `12%`).
- **SC-005 (Bảo mật & Minh bạch khách hàng):** 0% ghi chú nội bộ, tên nhân viên hay dòng đã `Void` bị lộ trên `/my-bookings` hoặc trên bản in hóa đơn giao khách.
- **SC-006 (Chất lượng song ngữ & kiểm thử):** 100% giao diện và bản in hóa đơn hỗ trợ song ngữ Việt – Anh, định dạng ngày `DD/MM/YYYY` (VI) / `MM/DD/YYYY` (EN), 0 văn bản cứng, và 100% bài kiểm thử quy tắc tính toán Folio & bất biến kế toán đạt ĐẠT.

---

## 5. Giả định & Phụ thuộc (Assumptions & Dependencies)

### 5.1. Giả định mặc định (Assumptions)

- **Mô hình 1 Booking – 1 Folio:** Phiên bản này áp dụng quan hệ 1–1 giữa Đơn đặt phòng và Folio (chưa tách Folio công ty/cá nhân riêng lẻ).
- **Chế độ In hóa đơn:** Sử dụng mẫu hóa đơn HTML chuẩn in ấn (`@media print` / `window.print()` xuất PDF trực tiếp từ trình duyệt) với bố cục gọn gàng chuẩn thương hiệu `Booking Hotel`, không yêu cầu tích hợp cổng hóa đơn điện tử cơ quan thuế.
- **Giá dịch vụ đã bao gồm thuế/phí:** Đơn giá dịch vụ gia tăng do Quản lý thiết lập là giá niêm yết cuối cùng tính cho khách (nhất quán với mô hình giá phòng hiện tại).
- **Khởi tạo Folio cho đơn cũ:** Các đơn đã tồn tại trước khi triển khai `RM-024` sẽ được khởi tạo Folio tự động khi truy cập lần đầu (lazy backfill an toàn) mà không làm thay đổi số tiền lịch sử của đơn.

### 5.2. Phụ thuộc liên phân hệ (Dependencies)

- **RM-003 / RM-008 / RM-012 (Phân quyền, Cổng Quản lý & Cổng Lễ tân):** Tái sử dụng trực tiếp bộ quyền `BookingHotelPermissions.Folios.*` (`View`, `AddCharge`, `Settle`, `Refund`) và hệ thống phiếu phê duyệt `OperationalApprovalTicket.FolioId` tại `/manager/approvals`.
- **RM-016 (Thanh toán Trực tuyến & Thu tiền Quầy):** Tái sử dụng `PaymentTransaction` và `BookingPaymentDomainService` để tính `PaidTotal` và `BalanceDue`.
- **RM-017, RM-019, RM-020, RM-021 (Vận hành Lưu trú Nâng cao):** Tích hợp tự động ghi dòng chi phí gia hạn, nhận phòng sớm, trả phòng sớm/muộn và đặt thêm phòng vào Folio.
- **RM-022 / RM-023 (Thông báo & Email Khách hàng):** Tái sử dụng hạ tầng thông báo khi có cập nhật công nợ / quyết toán Folio.

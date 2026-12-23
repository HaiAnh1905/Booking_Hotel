# Đặc Tả Chức Năng: Nhận Ưu Đãi Nền Tảng, Ví Voucher & Cộng Dồn Khi Đặt Phòng Phía Khách Hàng (RM-041)

**Nhánh / Thư mục tính năng:** `041-customer-platform-deals-wallet`  
**Ngày tạo:** 2026-12-22  
**Trạng thái:** Implemented (Verified 2026-12-22)  
**Mã Roadmap:** `RM-041`  
**Wave:** Wave 1 — Vận hành nâng cao (All-in-One OTA + Integrated PMS)  
**Priority:** P1  
**Nguồn yêu cầu:** `/speckit.specify RM-041` — Thiết kế chức năng **Nhận ưu đãi toàn nền tảng (`RM-040`), quản lý Ví ưu đãi cá nhân và áp dụng / cộng dồn ưu đãi nền tảng cùng khuyến mãi khách sạn (`RM-038`/`RM-039`) khi đặt phòng** cho Khách hàng trên **Booking Hotel**.

---

## 1. Tổng Quan (Overview)

### 1.1. Bối Cảnh & Nhu Cầu Nghiệp Vụ

Hiện tại trên **Booking Hotel**:
- Quản trị viên Hệ thống (Admin System) đã có công cụ tạo, sửa, bật/tắt và xóa các chương trình **Ưu đãi Toàn Nền tảng** áp dụng cho mọi khách sạn trên sàn (`RM-040`).
- Khách hàng đã có thể nhập hoặc chọn **Khuyến mãi riêng của từng khách sạn** ngay ở bước đặt phòng (`RM-038`, `RM-039`).

Tuy nhiên, phía Khách hàng **chưa có không gian khám phá và bấm "Nhận ưu đãi"** cho các chương trình ưu đãi toàn nền tảng do **Booking Hotel** phát hành, chưa có **Ví Ưu đãi cá nhân** để theo dõi các mã đã lưu và chưa thể **áp dụng hoặc cộng dồn ưu đãi nền tảng cùng khuyến mãi khách sạn** khi đặt phòng.

### 1.2. Mục Tiêu & Phạm Vi Đã Chốt

1. **Khám phá & Nhận ưu đãi toàn nền tảng (`Q3: A`):** Trưng bày 100% ưu đãi nền tảng thật (đang diễn ra / sắp diễn ra) tại **Trang Ưu đãi & Ví Voucher riêng** (gắn lối tắt trên Header Khách hàng và menu tài khoản) kết hợp **Khối Ưu đãi nổi bật trên Trang chủ**. Tài khoản Khách hàng bấm **Nhận ưu đãi** để lưu vào Ví cá nhân (chống nhận trùng); thao tác nhận **không trừ lượt dùng trước** — chỉ trừ lượt dùng (`UsedCount`) khi khách thực sự chốt đơn đặt phòng (dùng trước hưởng trước).
2. **Ví Ưu đãi Cá nhân (My Voucher Wallet):** Khách hàng xem và quản lý toàn bộ ưu đãi nền tảng đã nhận theo trạng thái thực tế (*Có thể dùng*, *Đã sử dụng*, *Hết hạn / Hết lượt*), tra cứu điều kiện chi tiết và chuyển nhanh sang tìm/đặt phòng.
3. **Bắt buộc nhận vào Ví trước khi áp dụng trên bước đặt phòng (`Q1: B`):** Tại bước đặt phòng, khách hàng **chỉ được chọn và áp dụng các ưu đãi nền tảng đã bấm "Nhận ưu đãi" vào Ví của mình** (không áp mã nền tảng chưa nhận); nếu Ví chưa có ưu đãi phù hợp, hiển thị lối tắt mở nhanh trang Săn Ưu đãi.
4. **Cộng dồn nối tiếp 1 mã Khách sạn + 1 mã Nền tảng & Đối soát tách bạch (`Q2: Custom`):**
   - Hỗ trợ áp dụng độc lập hoặc **cộng dồn tối đa 1 mã Khuyến mãi Khách sạn + 1 mã Ưu đãi Nền tảng** trên cùng một đơn đặt phòng.
   - **Thứ tự tính giảm giá nối tiếp:** Tính giảm giá Khách sạn trên Giá phòng gốc trước (`AfterHotel = OriginalPrice - HotelDiscount`), sau đó tính giảm giá Nền tảng trên phần còn lại (`AfterHotel`), và ra tổng thanh toán cuối cùng (`FinalAmount = AfterHotel - PlatformDiscount`).
   - **Điều kiện giá trị đơn tối thiểu (`MinOrderAmount`):** Cả hai mã đều kiểm tra `MinOrderAmount` trên **giá trị đơn hàng ban đầu trước khi áp dụng bất kỳ mã giảm giá nào (`OriginalPrice`)** để mã nền tảng không bị mất điều kiện chỉ vì khách đã áp mã khách sạn trước đó.
   - **Ngưỡng thanh toán tối thiểu (`>= 10.000 ₫`):** `FinalAmount` bắt buộc phải `>= 10.000 ₫`; **không tự động cắt giảm giá trị voucher** để ép đạt ngưỡng — nếu nhỏ hơn `10.000 ₫`, hệ thống từ chối và thông báo rõ không thể kết hợp hai mã giảm giá.
   - **Tách bạch đối soát Platform ↔ Hotel:** Lưu riêng số tiền giảm của từng mã trên Đơn đặt phòng và hiển thị rõ ràng tách 2 dòng giảm giá xuyên suốt vòng đời đơn (bước đặt phòng, xác nhận đặt phòng, đơn đặt phòng của tôi, hóa đơn/Folio, email xác nhận và màn hình nhân viên khách sạn), đồng thời tự động cộng/hoàn lượt sử dụng khi chốt hoặc hủy/quá hạn thanh toán.

---

## 2. Kịch Bản Người Dùng & Kiểm Thử (User Scenarios & Testing)

### User Story 1 — Khám Phá & Bấm "Nhận Ưu Đãi" Toàn Nền Tảng Trên Trang Chủ & Trang Ưu Đãi (Priority: P1)

Là **Khách hàng** trên **Booking Hotel**, tôi muốn nhìn thấy các ưu đãi toàn nền tảng nổi bật ngay trên Trang chủ hoặc mở Trang Ưu đãi từ thanh điều hướng để bấm **Nhận ưu đãi** lưu vào Ví cá nhân dùng cho các chuyến đi sắp tới.

**Why this priority:** Đây là điểm chạm đầu tiên giúp khách hàng khám phá và thu thập ưu đãi toàn sàn do Admin System phát hành (`RM-040`).

**Independent Test:** Sau khi Admin System tạo 2 ưu đãi nền tảng (1 đang diễn ra, 1 sắp diễn ra) và 1 ưu đãi đang tạm ngưng, mở Trang chủ và Trang Ưu đãi → chỉ hiển thị các ưu đãi đang mở/sắp mở thật (không hiện ưu đãi tạm ngưng hay đã xóa); bấm **Nhận ưu đãi** → lưu ngay vào Ví cá nhân, nút chuyển sang **Đã nhận / Dùng ngay**, tải lại trang vẫn giữ nguyên trạng thái đã nhận và số lượt `UsedCount` của chương trình vẫn chưa bị trừ.

**Acceptance Scenarios:**

1. **Given** nền tảng đang có ưu đãi toàn sàn `BHSALE20` (giảm 20%, tối đa 500.000 ₫, đang diễn ra), **When** khách vãng lai hoặc khách hàng mở Trang chủ (khối Ưu đãi nổi bật) hoặc Trang Ưu đãi, **Then** thẻ ưu đãi hiển thị trung thực mã, tên chương trình, mức giảm, trần giảm tối đa, ngày hiệu lực, điều kiện đơn/đêm tối thiểu và số lượt còn lại (0 dữ liệu giả).
2. **Given** khách hàng đã đăng nhập tài khoản Khách hàng và chưa nhận mã `BHSALE20`, **When** bấm nút **Nhận ưu đãi**, **Then** hệ thống lưu ưu đãi vào Ví cá nhân của khách hàng, hiển thị thông báo nhận thành công, giữ nguyên `UsedCount` (chưa trừ lượt) và chuyển nút sang trạng thái **Đã nhận** kèm lối tắt **Dùng ngay**.
3. **Given** khách hàng đã nhận mã `BHSALE20` trước đó, **When** bấm nhận lại hoặc gửi yêu cầu nhận trùng, **Then** hệ thống ngăn tạo bản ghi trùng lặp và giữ nguyên 1 ưu đãi duy nhất trong Ví của khách hàng đó.
4. **Given** khách vãng lai chưa đăng nhập bấm **Nhận ưu đãi**, **When** tương tác nút nhận, **Then** hệ thống chuyển sang đăng nhập kèm đường dẫn quay lại đúng trang ưu đãi để tiếp tục nhận sau khi đăng nhập.
5. **Given** một ưu đãi nền tảng đã hết hạn, tạm ngưng hoặc hết lượt sử dụng, **When** khách hàng cố gắng bấm nhận, **Then** hệ thống từ chối kèm thông báo lý do rõ ràng.

---

### User Story 2 — Quản Lý Ví Ưu Đãi Của Tôi (Priority: P1)

Là **Khách hàng đã đăng nhập**, tôi muốn mở tab/mục **Ưu đãi của tôi (Ví Voucher)** từ Trang Ưu đãi hoặc menu tài khoản để theo dõi tất cả các ưu đãi nền tảng tôi đã nhận, phân loại rõ ưu đãi nào còn dùng được, ưu đãi nào đã dùng hoặc đã hết hạn/hết lượt.

**Why this priority:** Sau khi nhận ưu đãi (và vì bắt buộc nhận trước khi dùng theo `Q1: B`), khách hàng cần một nơi tập trung để quản lý quyền lợi đã sưu tầm.

**Independent Test:** Đăng nhập Khách hàng đã nhận 3 ưu đãi (1 đang khả dụng, 1 đã dùng hết hạn mức cá nhân, 1 đã hết hạn), mở **Ví Ưu đãi của tôi** → các bộ lọc/tab phân loại đếm đúng số lượng thật, mỗi thẻ hiển thị đúng trạng thái, xem chi tiết điều kiện và có nút **Đặt phòng ngay** cho các ưu đãi còn khả dụng.

**Acceptance Scenarios:**

1. **Given** khách hàng có ưu đãi ở nhiều trạng thái khác nhau trong Ví, **When** mở Ví Ưu đãi của tôi và chuyển đổi giữa các nhóm *Có thể dùng*, *Đã sử dụng* và *Hết hạn / Hết lượt*, **Then** hệ thống lọc chính xác từng nhóm theo trạng thái thực tế mới nhất từ hệ thống.
2. **Given** khách hàng xem một ưu đãi còn hiệu lực trong Ví, **When** bấm **Xem điều kiện** hoặc **Sao chép mã** hoặc **Đặt phòng ngay**, **Then** khách hàng xem đủ điều kiện áp dụng, sao chép mã tức thì hoặc được điều hướng sang danh sách khách sạn để đặt phòng.
3. **Given** khách hàng A và khách hàng B đều có tài khoản trên hệ thống, **When** khách hàng A mở Ví của mình, **Then** chỉ thấy đúng các ưu đãi do chính mình nhận (cô lập tuyệt đối quyền riêng tư giữa các khách hàng).
4. **Given** khách hàng chưa nhận ưu đãi nào, **When** mở Ví Ưu đãi của tôi, **Then** hiển thị trạng thái rỗng thân thiện kèm nút chuyển sang tab Săn ưu đãi để nhận mã.

---

### User Story 3 — Chọn Ưu Đãi Nền Tảng Đã Nhận & Cộng Dồn Nối Tiếp Với Khuyến Mãi Khách Sạn Khi Đặt Phòng (Priority: P1)

Là **Khách hàng** đang ở bước đặt phòng, tôi muốn chọn một ưu đãi nền tảng đã lưu trong Ví của mình (và có thể kết hợp cùng 1 mã khuyến mãi riêng của khách sạn) để xem rõ từng khoản giảm nối tiếp và chốt đơn thanh toán đúng số tiền cuối cùng.

**Why this priority:** Đây là bước hiện thực hóa giá trị tài chính của ưu đãi nền tảng và thực thi chính xác cơ chế cộng dồn nối tiếp kiểm soát chi phí tài trợ giữa Khách sạn và Nền tảng (`Q2: Custom`).

**Independent Test:** Với đơn có Giá phòng gốc `2.000.000 ₫`, khách hàng chọn mã Khách sạn `HOTEL20` (giảm `20%`) và chọn mã Nền tảng đã nhận `BH10` (giảm `10%`, `MinOrderAmount = 2.000.000 ₫`) → kiểm tra mã Nền tảng **vẫn đạt điều kiện** vì `MinOrderAmount` so trên giá gốc `2.000.000 ₫`, bảng tóm tắt tính chính xác: Giảm Khách sạn `-400.000 ₫` (còn `1.600.000 ₫`), Giảm Nền tảng `-160.000 ₫` (`10% × 1.600.000 ₫`), Tổng thanh toán `1.440.000 ₫`; chốt đơn lưu riêng 2 khoản giảm giá, tăng `UsedCount` của cả 2 chương trình thêm 1, và thanh toán trực tuyến đúng `1.440.000 ₫`.

**Acceptance Scenarios:**

1. **Given** đơn có giá gốc `2.000.000 ₫`, khách hàng chỉ chọn ưu đãi nền tảng đã nhận `BH10` (giảm `10%`), **When** áp dụng và chốt đơn, **Then** Giảm Khách sạn = `0 ₫`, Giảm Nền tảng = `200.000 ₫`, Tổng thanh toán = `1.800.000 ₫`, đơn lưu snapshot ưu đãi nền tảng và lượt dùng ưu đãi nền tảng tăng thêm 1.
2. **Given** đơn có giá gốc `2.000.000 ₫`, khách hàng áp đồng thời mã Khách sạn `20%` và mã Nền tảng đã nhận `10%` (yêu cầu `MinOrderAmount = 2.000.000 ₫`), **When** xem trước và chốt đơn, **Then** cả hai mã đều đạt điều kiện `MinOrderAmount` trên giá gốc `2.000.000 ₫`; Giảm Khách sạn = `400.000 ₫` (`AfterHotel = 1.600.000 ₫`), Giảm Nền tảng = `160.000 ₫` (`10% × 1.600.000 ₫`), Tổng thanh toán = `1.440.000 ₫`, lưu tách riêng 2 khoản giảm để đối soát tài chính.
3. **Given** một mã nền tảng hợp lệ tồn tại trên hệ thống nhưng khách hàng **chưa bấm Nhận ưu đãi vào Ví** (`Q1: B`), **When** khách hàng cố gửi yêu cầu xem trước hoặc chốt đơn dùng mã đó, **Then** máy chủ từ chối với thông báo rõ ràng yêu cầu khách nhận ưu đãi vào Ví trước khi sử dụng.
4. **Given** kết hợp mã Khách sạn và mã Nền tảng làm `FinalAmount < 10.000 ₫`, **When** khách hàng chọn áp dụng hoặc chốt đơn, **Then** hệ thống **không tự động cắt giảm voucher** mà từ chối rõ ràng với thông báo không thể kết hợp hai mã giảm giá vì tổng thanh toán dưới mức tối thiểu `10.000 ₫`.
5. **Given** khách hàng đã chọn cả hai mã nhưng đổi ngày lưu trú hoặc đổi gói giá trên trang đặt phòng, **When** lựa chọn thay đổi, **Then** hệ thống tự động thẩm định lại cả 2 mã theo giá gốc mới; giữ lại mã còn hợp lệ và tự gỡ mã không còn đủ điều kiện kèm thông báo lý do.
6. **Given** đơn đặt phòng đã áp dụng ưu đãi nền tảng bị hủy (khách hủy, quản lý/lễ tân hủy hoặc từ chối, hoặc hết hạn chờ thanh toán), **When** trạng thái đơn chuyển sang Hủy/Từ chối, **Then** hệ thống tự động hoàn lại 1 lượt sử dụng cho ưu đãi nền tảng và giải phóng hạn mức cá nhân cho khách hàng trong Ví.

---

### User Story 4 — Hiển Thị Minh Bạch 2 Khoản Giảm Giá Phục Vụ Đối Soát Platform ↔ Hotel (Priority: P1)

Là **Khách hàng** (và nhân sự vận hành khách sạn đối soát đơn), tôi muốn nhìn thấy tách bạch **Giảm giá Khách sạn** và **Ưu đãi Nền tảng** kèm mã tương ứng trên trang Xác nhận đặt phòng, Đơn đặt phòng của tôi và các màn hình chi tiết đơn.

**Why this priority:** Minh bạch hóa số tiền tiết kiệm của khách hàng và tách rõ chi phí khuyến mãi do Khách sạn tài trợ với chi phí do Nền tảng **Booking Hotel** tài trợ.

**Independent Test:** Sau khi hoàn tất đơn cộng dồn 2 mã (`Original = 2.000.000 ₫`, `HotelDiscount = 400.000 ₫`, `PlatformDiscount = 160.000 ₫`, `Total = 1.440.000 ₫`), mở trang Xác nhận đặt phòng và Đơn đặt phòng của tôi → hiển thị đầy đủ Giá gốc, dòng Giảm giá Khách sạn kèm mã, dòng Ưu đãi Nền tảng kèm mã và Tổng tiền thực trả khớp từng đồng.

**Acceptance Scenarios:**

1. **Given** đơn đặt phòng có áp dụng đồng thời cả mã Khách sạn và mã Nền tảng, **When** mở trang Xác nhận đặt phòng và Đơn đặt phòng của tôi, **Then** hiển thị tách riêng 2 dòng giảm giá kèm mã tương ứng và tổng thanh toán cuối cùng chính xác.
2. **Given** đơn đặt phòng chỉ áp dụng mã Nền tảng (không có mã Khách sạn), **When** mở các màn hình chi tiết đơn, **Then** chỉ hiển thị dòng Ưu đãi Nền tảng và không hiển thị dòng giảm giá khách sạn trống.

---

### Trường Hợp Biên (Edge Cases)

- **Chưa nhận ưu đãi nhưng gọi trực tiếp yêu cầu áp mã (`Q1: B`):** Máy chủ luôn kiểm tra tồn tại bản ghi trong Ví của đúng khách hàng đó trước khi tính giảm giá; nếu chưa nhận thì từ chối ngay.
- **Hai khách cùng đã nhận mã nền tảng chỉ còn đúng 1 lượt sử dụng (`Q3: A`):** Cả hai đều có mã trong Ví, nhưng khi chốt đơn đồng thời chỉ 1 người thành công (`UsedCount` đạt trần), người thứ 2 bị từ chối báo hết lượt; Ví của người thứ 2 tự động phản ánh trạng thái *Hết lượt*.
- **Bấm đúp Xác nhận đặt phòng (Idempotency):** Yêu cầu trùng khóa chống lặp trả về đơn đã tạo và tuyệt đối không tăng `UsedCount` của cả mã Khách sạn lẫn mã Nền tảng lần thứ 2.
- **Gỡ mã Khách sạn sau khi đã cộng dồn với mã Nền tảng (`Q2: Custom`):** Khi khách gỡ mã Khách sạn, `AfterHotel` trở lại bằng `OriginalPrice` nên mức giảm của mã Nền tảng dạng `%` tự động tính lại trên `OriginalPrice` và cập nhật tức thì tổng thanh toán.
- **Cộng dồn với mã Nền tảng giảm số tiền cố định lớn hơn `AfterHotel - 10.000 ₫`:** Không tự cắt trần; máy chủ từ chối và thông báo không thể kết hợp hai mã giảm giá (`FinalAmount < 10.000 ₫`).
- **Tài khoản nhân sự (SystemAdmin / TenantAdmin / HotelManager / Receptionist):** Không được phép bấm Nhận ưu đãi vào Ví khách hàng hoặc đặt phòng áp mã.
- **Múi giờ hiệu lực:** Toàn bộ ưu đãi nền tảng kiểm tra hiệu lực ngày theo giờ chuẩn Việt Nam (`UTC+7`, thống nhất `RM-040`).

---

## 3. Yêu Cầu Chức Năng (Functional Requirements)

### Khám Phá, Nhận Ưu Đãi & Ví Cá Nhân

- **FR-001 (`Q3: A`):** Hệ thống PHẢI trưng bày danh sách 100% dữ liệu thật các **Ưu đãi Toàn Nền tảng** đang diễn ra và sắp diễn ra (`RM-040`, loại trừ tạm ngưng/hết hạn/đã xóa) tại hai vị trí trên cổng Khách hàng:
  1. **Trang Ưu đãi & Ví Voucher chuyên biệt** (gắn lối tắt trên thanh điều hướng Header Khách hàng và menu tài khoản, gồm 2 tab rõ ràng: *Săn ưu đãi* và *Ưu đãi của tôi*).
  2. **Khối Ưu đãi Toàn Nền tảng nổi bật** ngay trên **Trang chủ** kèm nút **Nhận ưu đãi** nhanh và nút **Xem tất cả** dẫn tới Trang Ưu đãi.
- **FR-002 (`Q3: A`):** Hệ thống PHẢI cho phép tài khoản **Khách hàng** bấm **Nhận ưu đãi** để lưu ưu đãi nền tảng hợp lệ vào **Ví Ưu đãi cá nhân**; đảm bảo mỗi khách hàng chỉ có tối đa 1 bản ghi nhận cho mỗi ưu đãi nền tảng (chống nhận trùng), từ chối nếu ưu đãi đã tạm ngưng, hết hạn hoặc hết lượt sử dụng, và **KHÔNG trừ `UsedCount` tại thời điểm bấm nhận** (chỉ trừ khi chốt đơn thành công).
- **FR-003:** Hệ thống PHẢI cung cấp tab **Ưu đãi của tôi (Ví Voucher)** dành riêng cho khách hàng đang đăng nhập (Zero IDOR, chỉ trả dữ liệu của chính khách hàng hiện tại), phân nhóm theo trạng thái thực tế mới nhất (*Có thể dùng*, *Đã sử dụng*, *Hết hạn / Hết lượt*), kèm xem chi tiết điều kiện, sao chép mã và nút **Đặt phòng ngay**.

### Điều Kiện Ví, Công Thức Cộng Dồn Nối Tiếp & Chốt Đơn

- **FR-004 (`Q1: B`):** Trên màn hình đặt phòng, hệ thống PHẢI bổ sung khu vực **Ưu đãi Nền tảng (`Booking Hotel`)** tách biệt với khu vực **Khuyến mãi Khách sạn (`RM-039`)**, **chỉ hiển thị và cho phép chọn áp dụng các ưu đãi nền tảng mà khách hàng đã bấm Nhận vào Ví cá nhân** (kèm lối tắt sang Trang Ưu đãi để săn thêm mã); máy chủ PHẢI từ chối nếu nhận yêu cầu áp mã ưu đãi nền tảng chưa có trong Ví của khách hàng đó.
- **FR-005:** Máy chủ PHẢI thẩm định độc lập toàn bộ điều kiện của Ưu đãi Nền tảng (Backend-Authoritative): đã được khách hàng nhận vào Ví (`Q1: B`), tồn tại & chưa xóa, đang bật hoạt động, ngày hiện tại (`UTC+7`) chưa quá ngày kết thúc và thời gian lưu trú nằm trong khoảng hiệu lực, còn lượt tổng (`MaxUsageCount`), còn lượt cá nhân (`MaxUsagePerCustomer`, không tính đơn Hủy/Từ chối), đạt số đêm tối thiểu (`MinNights`) và đạt giá trị đơn tối thiểu (`MinOrderAmount`) so với **giá phòng gốc ban đầu (`OriginalPrice`)**.
- **FR-006 (`Q2: Custom`):** Máy chủ PHẢI thực hiện tính giảm giá nối tiếp chính xác 4 bước khi có 1 hoặc cả 2 mã (làm tròn VND nguyên `MidpointRounding.AwayFromZero`):
  1. Tính `HotelDiscount` trên `OriginalPrice` (bằng `0` nếu không dùng mã Khách sạn; kiểm tra `MinOrderAmount` trên `OriginalPrice`).
  2. Tính `AfterHotel = OriginalPrice - HotelDiscount`.
  3. Tính `PlatformDiscount` trên `AfterHotel` (kiểm tra `MinOrderAmount` của mã Nền tảng trên `OriginalPrice`; nếu giảm `%` thì tính `Round(AfterHotel * DiscountValue / 100)` và áp trần `MaxDiscountAmount` nếu có; nếu `FixedAmount` thì `Round(DiscountValue)`).
  4. Tính `FinalAmount = AfterHotel - PlatformDiscount`.
  - Bắt buộc `FinalAmount >= 10.000 ₫`; **tuyệt đối không tự động cắt giảm giá trị voucher**. Nếu `FinalAmount < 10.000 ₫`, máy chủ PHẢI từ chối và trả thông báo lỗi rõ ràng (nêu rõ không thể kết hợp hai mã giảm giá khi đang dùng cả 2 mã).
- **FR-007:** Khi khách hàng thay đổi ngày lưu trú, đổi gói giá, hoặc thêm/gỡ mã Khách sạn ngay trên trang đặt phòng, hệ thống PHẢI tự động thẩm định và tính lại mức giảm của cả hai tầng ưu đãi; tự gỡ mã không còn đủ điều kiện kèm thông báo rõ lý do.
- **FR-008:** Khi chốt tạo đơn đặt phòng, máy chủ PHẢI tái thẩm định và thực thi nguyên tử trong vùng khóa chống xung đột + giao dịch: lưu riêng snapshot bất biến của cả hai ưu đãi trên Đơn đặt phòng (`OriginalTotalAmount`, `DiscountAmount` của Khách sạn, `PlatformPromotionId`, `PlatformPromotionCode`, `PlatformDiscountAmount` của Nền tảng, và `TotalAmount = FinalAmount`), đồng bộ đúng số tiền thực trả cho thanh toán trực tuyến và bảng kê Folio, tăng `UsedCount` (+1) cho các ưu đãi được áp dụng, và chống cộng trùng lượt khi gặp yêu cầu lặp (Idempotency).
- **FR-009:** Khi đơn đặt phòng có áp dụng Ưu đãi Nền tảng bị chuyển sang trạng thái Hủy hoặc Từ chối (khách hủy, quản lý/lễ tân hủy hoặc từ chối, quá hạn chờ thanh toán), hệ thống PHẢI tự động hoàn lại 1 lượt `UsedCount` cho Ưu đãi Nền tảng (không giảm dưới `0`) và giải phóng lại hạn mức cá nhân cho khách hàng.

### Hiển Thị Minh Bạch, Đối Soát & Song Ngữ

- **FR-010:** Màn hình Đặt phòng, Xác nhận đặt phòng, Đơn đặt phòng của tôi và các tóm tắt tài chính đơn PHẢI hiển thị tách biệt rõ ràng **Giá phòng gốc**, **Giảm giá Khách sạn** (kèm mã, nếu có), **Ưu đãi Nền tảng** (kèm mã, nếu có) và **Tổng thanh toán cuối cùng** để khách hàng và kế toán đối soát chính xác giữa Platform và Hotel.
- **FR-011:** Toàn bộ giao diện mới phía Khách hàng PHẢI tuân thủ nhận diện thương hiệu **Booking Hotel** (Đỏ sẫm `#990000`, Đen `#000000`, Nền Trắng `#FFFFFF`), hiển thị trạng thái rỗng minh bạch khi chưa có ưu đãi (Zero Mock Data), hỗ trợ song ngữ đầy đủ **Tiếng Việt và Tiếng Anh** (0 văn bản cứng).

### Thực Thể Nghiệp Vụ Chính (Key Entities)

- **Ưu đãi Đã Nhận Trong Ví Khách Hàng (Customer Claimed Promotion):** Bản ghi liên kết duy nhất giữa *(Khách hàng, Ưu đãi Toàn Nền tảng)* lưu thời điểm nhận ưu đãi, dùng để xác nhận điều kiện đã nhận (`Q1: B`) và xây dựng Ví Ưu đãi cá nhân.
- **Thông Tin Đối Soát Ưu Đãi Nền Tảng Trên Đơn Đặt Phòng (Booking Platform Promotion Snapshot):** Tập trường bất biến bổ sung trên Đơn đặt phòng (tách bạch hoàn toàn với cụm trường Khuyến mãi Khách sạn `RM-039`), gồm mã định danh Ưu đãi Nền tảng, Mã code tại thời điểm đặt và Số tiền giảm do Nền tảng tài trợ (`PlatformDiscountAmount`), giúp đối soát rõ ràng phần tài trợ của Nền tảng và phần tài trợ của Khách sạn.

---

## 4. Tiêu Chí Thành Công (Success Criteria)

### Kết Quả Đo Lường Được (Measurable Outcomes)

- **SC-001:** Khách hàng đã đăng nhập có thể tìm và bấm **Nhận ưu đãi** vào Ví cá nhân trong **1 chạm (dưới 5 giây)** ngay từ Trang chủ hoặc Trang Ưu đãi và thấy ưu đãi xuất hiện ngay trong tab *Ưu đãi của tôi*.
- **SC-002:** **100%** phép tính cộng dồn nối tiếp khớp chính xác ví dụ chuẩn (`Original = 2.000.000 ₫`, Hotel `20%` → `-400.000 ₫`, Platform `10%` trên `1.600.000 ₫` → `-160.000 ₫`, `Final = 1.440.000 ₫`), kiểm tra `MinOrderAmount` trên giá gốc ban đầu, từ chối khi `FinalAmount < 10.000 ₫` (không tự cắt voucher) và lưu riêng 2 khoản giảm giá để đối soát Platform ↔ Hotel.
- **SC-003:** **100%** quy tắc bảo mật và an toàn lượt dùng được thực thi chính xác: 0 trường hợp dùng được mã nền tảng chưa nhận vào Ví (`Q1: B`), 0 trường hợp nhận trùng vào Ví, 0 trường hợp vượt tổng lượt hoặc vượt lượt/khách, 0 trường hợp cộng trùng lượt khi bấm đúp, và **100%** hoàn lượt khi đơn bị hủy/quá hạn thanh toán.
- **SC-004:** **100%** nhãn hiển thị, trạng thái Ví, chi tiết điều kiện và thông báo lỗi hoạt động chuẩn xác trên cả **Tiếng Việt và Tiếng Anh** với 0 dữ liệu giả và 0 khóa chưa dịch.

---

## 5. Giả Định & Phụ Thuộc (Assumptions & Dependencies)

### Giả Định (Assumptions)
- Toàn bộ giá trị tiền tệ hiển thị và tính toán đều theo đơn vị **VND**, làm tròn đồng nguyên (`MidpointRounding.AwayFromZero`) thống nhất với `RM-039`.
- Múi giờ chuẩn để kiểm tra hiệu lực ngày của Ưu đãi Toàn Nền tảng là giờ Việt Nam (`UTC+7`, nhất quán với `RM-040`).
- Các đơn đặt phòng cũ trước `RM-041` có `PlatformDiscountAmount = 0`, không làm thay đổi công nợ hay lịch sử hiển thị cũ.
- Chỉ tài khoản Khách hàng (`Customer`) mới có quyền nhận ưu đãi vào Ví và áp dụng khi đặt phòng.

### Phụ Thuộc (Dependencies)
- **RM-040:** Thực thể & quản trị Ưu đãi Toàn Nền tảng từ Admin System (`PlatformPromotion`).
- **RM-038 & RM-039:** Hệ thống Khuyến mãi Khách sạn và luồng áp mã, xem trước giá, chốt đơn, hoàn lượt phía Khách hàng.
- **RM-015, RM-016 & RM-024:** Quy trình Đặt phòng, Thanh toán trực tuyến và bảng kê Folio.

---

## 6. Quyết Định Đã Chốt (Clarifications — 2026-12-22)

| Mã | Chủ đề | Quyết định đã chốt |
| --- | --- | --- |
| **Q1** | Điều kiện sử dụng Ưu đãi Nền tảng trên `/booking` | **Option B — Bắt buộc nhận trước vào Ví nghiêm ngặt:** Trên `/booking` chỉ cho chọn các ưu đãi nền tảng khách hàng đã bấm **Nhận ưu đãi** lưu vào Ví cá nhân; Backend từ chối nếu cố áp mã chưa nhận (hiển thị lối tắt nhanh sang Trang Ưu đãi để săn mã). |
| **Q2** | Công thức tính cộng dồn 1 mã Khách sạn + 1 mã Nền tảng | **Custom — Tính nối tiếp trên phần còn lại, kiểm tra `MinOrderAmount` trên giá phòng gốc ban đầu:** `AfterHotel = OriginalPrice - HotelDiscount` → `PlatformDiscount = calc(AfterHotel)` → `FinalAmount = AfterHotel - PlatformDiscount`; cả hai mã kiểm tra `MinOrderAmount` trên `OriginalPrice`; bắt buộc `FinalAmount >= 10.000 ₫` (không tự cắt voucher, thông báo rõ không thể kết hợp 2 mã nếu dưới `10.000 ₫`); lưu tách riêng số tiền giảm từng mã để đối soát Platform ↔ Hotel. |
| **Q3** | Cơ chế trừ lượt khi nhận & Vị trí trưng bày | **Option A — Không trừ `UsedCount` khi bấm Nhận ưu đãi** (chỉ trừ khi chốt đơn, dùng trước hưởng trước, hoàn lượt khi hủy/quá hạn) + **Trưng bày tại cả Trang Ưu đãi & Ví riêng (`/deals`, gắn Header & menu tài khoản) lẫn Khối Ưu đãi nổi bật trên Trang chủ (`/`)**. |

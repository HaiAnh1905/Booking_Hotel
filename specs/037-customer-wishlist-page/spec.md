# Đặc Tả Chức Năng: Trang Danh Sách Yêu Thích & Wishlist Khách Hàng (RM-037)

**Nhánh / Thư mục tính năng:** `037-customer-wishlist-page`  
**Ngày tạo:** 2026-12-21  
**Trạng thái:** Implemented (Verified 2026-12-21)  
**Mã Roadmap:** `RM-037`  
**Wave:** Wave 1 — Vận hành nâng cao (All-in-One OTA + Integrated PMS)  
**Module:** Customer Discovery & Wishlist (`PublicHotels`, `CustomerLayout`, `Wishlist`)  
**Priority:** P1  
**Nguồn yêu cầu:** `/speckit.specify RM-037` (xây dựng trang chuyên biệt `/wishlist` kế thừa thực thể `CustomerFavoriteHotel` (`AppCustomerFavoriteHotels`), API `/api/app/customer/favorite-hotels` và dịch vụ hybrid `CustomerWishlistService` từ `RM-036`)

---

## 1. Tổng quan (Overview)

### 1.1. Bối cảnh & Hiện trạng
Sau `RM-036`, hệ thống đã có nền tảng Wishlist lõi:
- Thực thể cấp Host **`CustomerFavoriteHotel`** (`AppCustomerFavoriteHotels`, khóa duy nhất `(UserId, HotelId)`).
- REST API **`/api/app/customer/favorite-hotels`** (`GET`, `POST /{hotelId}`, `DELETE /{hotelId}`, `POST /sync`, Zero IDOR theo `CurrentUser.GetId()`).
- Dịch vụ Angular **`CustomerWishlistService`** hoạt động theo cơ chế hybrid (`localStorage` cho khách vãng lai + tự động đồng bộ vào DB khi đăng nhập) cùng nút trái tim trên `/hotels` và `/hotels/:id`.

Tuy nhiên, người dùng **chưa có một trang chuyên biệt (`/wishlist`)** và **chưa có lối tắt trực tiếp trên thanh điều hướng Khách hàng** để tập trung xem lại, quản lý, kiểm tra giá theo ngày và so sánh các khách sạn đã lưu trước khi ra quyết định đặt phòng.

### 1.2. Mục tiêu của `RM-037`
Xây dựng trọn vẹn trải nghiệm **Danh sách Yêu thích / Wishlist (`/wishlist`)** chuẩn Concept Khách hàng (**Đỏ sẫm `#990000` · Đen `#000000` · Nền Trắng `#FFFFFF`**, font `Lora` / `Be Vietnam Pro`):
1. **Điểm vào trực quan & đồng bộ tức thì** trên Header (`CustomerLayoutComponent`), menu tài khoản, menu mobile và breadcrumb khách hàng.
2. **Trang quản lý Wishlist (`/wishlist`)** cho phép xem danh sách khách sạn đã lưu kèm giá/tình trạng phòng trống thời gian thực theo ngày lưu trú tùy chọn, tìm kiếm/lọc theo tỉnh thành, sắp xếp, gỡ từng mục (kèm nút hoàn tác nhanh) hoặc xóa toàn bộ danh sách.
3. **So sánh nhanh khách sạn yêu thích** (Side-by-Side Comparison) giúp khách đặt 2–3 khách sạn lên bàn cân theo dữ liệu thật (Giá/đêm, Hạng sao, Điểm đánh giá `RM-033`, Tỉnh/thành phố, Tiện ích, Chính sách) rồi bấm **Chọn phòng** ngay.

---

## 2. Câu Chuyện Người Dùng (User Stories)

### US-01: Truy cập nhanh Wishlist từ mọi trang Khách hàng
- **Là** Khách hàng (đã đăng nhập hoặc khách vãng lai),
- **Tôi muốn** thấy nút/icon Trái tim kèm số lượng khách sạn đang lưu trên thanh điều hướng Khách hàng (`CustomerLayoutComponent`) và lối tắt trong menu tài khoản,
- **Để** có thể mở ngay trang `/wishlist` bất cứ lúc nào mà không cần quay lại `/hotels` bật bộ lọc.

### US-02: Xem danh sách khách sạn yêu thích & kiểm tra giá theo ngày lưu trú
- **Là** Khách hàng đang lên kế hoạch chuyến đi,
- **Tôi muốn** chỉnh ngày nhận–trả phòng, số khách và số phòng ngay trên `/wishlist`,
- **Để** biết ngay mức giá thấp nhất/đêm (đã/chưa gồm thuế phí) và tình trạng còn phòng thực tế của các khách sạn tôi đã lưu.

### US-03: Lọc, sắp xếp & quản lý gọn danh sách yêu thích
- **Là** Khách hàng đã lưu nhiều khách sạn ở nhiều tỉnh/thành phố,
- **Tôi muốn** lọc nhanh theo tỉnh/thành phố, sắp xếp theo mới lưu / giá thấp đến cao / đánh giá cao nhất / hạng sao, gỡ từng khách sạn hoặc xóa toàn bộ danh sách,
- **Để** nhanh chóng thu hẹp lựa chọn của mình.

### US-04: So sánh song song các khách sạn yêu thích
- **Là** Khách hàng đang phân vân giữa 2–3 khách sạn trong Wishlist,
- **Tôi muốn** tích chọn tối đa 3 khách sạn và mở bảng so sánh trực quan,
- **Để** đối chiếu đồng thời giá/đêm, hạng sao, điểm đánh giá thật (`RM-033`), địa điểm, tiện ích nổi bật và chọn phòng ngay cho khách sạn ưng ý nhất.

### US-05: Đồng bộ liền mạch giữa khách vãng lai & tài khoản đăng nhập
- **Là** Khách vãng lai đã lưu vài khách sạn trên trình duyệt,
- **Tôi muốn** nhìn thấy thông báo gợi ý đăng nhập trên `/wishlist` và khi đăng nhập xong toàn bộ danh sách tự động gộp vào tài khoản DB của tôi,
- **Để** không bị mất danh sách yêu thích khi đổi thiết bị.

---

## 3. Yêu Cầu Chức Năng (Functional Requirements)

### FR-01: Định tuyến & Điểm vào Điều hướng
- **Route mới:** `/wishlist` nằm trong `CustomerLayoutComponent` (**không** bắt buộc đăng nhập để hỗ trợ khách vãng lai xem danh sách từ `localStorage`).
- **Breadcrumb:** Đăng ký tiêu đề song ngữ `::Menu:Wishlist` trong `CustomerBreadcrumbComponent` / `CustomerLayoutComponent` (`Trang chủ > Danh sách yêu thích`).
- **Header Khách hàng (`CustomerLayoutComponent`):**
  - Thêm nút icon Trái tim (kèm badge số lượng khi `wishlist.count() > 0`) ngay bên cạnh thanh hành động phải (trước chuông thông báo / cụm đăng nhập), tự động gọi `wishlist.ensureLoaded()` khi shell khởi tạo.
  - Thêm mục **Khách sạn yêu thích** trong dropdown menu người dùng và mobile drawer menu.

### FR-02: Thanh Công Cụ Ngày Lưu Trú & Lọc/Sắp Xếp trên `/wishlist`
- Cho phép thay đổi **Ngày nhận phòng – Ngày trả phòng, Người lớn, Trẻ em, Số phòng** bằng thanh công cụ ngày gọn (tái sử dụng `BhHotelSearchBarComponent` hoặc date range picker chuẩn của hệ thống — **0 `<input type="date">` thuần**), tự động tải lại giá & tồn kho thực tế từ Backend cho đúng danh sách ID đang lưu.
- Bộ lọc nhanh trên trang:
  - Lọc theo **Tỉnh/Thành phố** (`<bh-searchable-select>`, dùng `formatShortCityName`, **0 native `<select>`**).
  - Sắp xếp (`<bh-searchable-select>`): *Mới lưu gần nhất* (mặc định theo thứ tự lưu), *Giá thấp đến cao*, *Giá cao đến thấp*, *Đánh giá cao nhất* (`RM-033`), *Hạng sao cao nhất*.
- Nút **Xóa tất cả** (mở `<bh-modal>` xác nhận trước khi xóa toàn bộ danh sách yêu thích).

### FR-03: Thẻ Khách Sạn trong `/wishlist` & Quản Lý Mục Đã Lưu
- Thiết kế thẻ gọn, sạch, đồng nhất ngôn ngữ thiết kế thẻ tối giản đã chốt ở `RM-036` (tên khách sạn, sao vàng thuần không kèm chữ *"Khách sạn X sao"*, điểm đánh giá thật từ `RM-033` hoặc *"Chưa có đánh giá"*, tỉnh/thành phố + nút **Xem bản đồ**, tối đa 3 tiện ích + `N+`, giá/đêm + nhãn thuế/phí + nút **Chọn phòng** mở `/hotels/:id` bảo toàn ngày lưu trú).
- Bổ sung trên mỗi thẻ trong `/wishlist`:
  - Checkbox / nút **So sánh** để đưa vào khay so sánh (tối đa 3 khách sạn).
  - Nút **Bỏ yêu thích** (icon trái tim đỏ hoặc nút xóa gọn) gỡ ngay khỏi danh sách kèm Toast thông báo (hỗ trợ hoàn tác nhanh nếu cần).
- **Banner gợi ý đăng nhập (chỉ hiện với khách vãng lai khi có ≥ 1 mục):** nhắc nhẹ đăng nhập để đồng bộ Wishlist trên mọi thiết bị + nút **Đăng nhập** dẫn tới `/auth/login?returnUrl=/wishlist`.
- **Empty State:** khi chưa có khách sạn nào được lưu, hiển thị minh họa trống gọn gàng + nút **Khám phá khách sạn** (`/hotels`).

### FR-04: So Sánh Nhanh Khách Sạn (Side-by-Side Comparison)
- Khi người dùng chọn ≥ 1 khách sạn để so sánh, hiển thị **Thanh nổi So sánh (Sticky Comparison Bar)** phía dưới màn hình liệt kê các khách sạn đã chọn (tối đa 3), nút gỡ từng mục, nút **Xóa chọn** và nút **So sánh ngay (N)** (bật khi chọn ≥ 2 khách sạn).
- Bấm **So sánh ngay** mở `<bh-modal>` cỡ `xl` hiển thị bảng so sánh song song 100% dữ liệu thật:
  - Ảnh đại diện & Tên khách sạn
  - Hạng sao (★)
  - Điểm đánh giá khách hàng (`X.X / 5` + số lượt, hoặc *Chưa có đánh giá*)
  - Tỉnh/Thành phố & nút Xem bản đồ
  - Tình trạng phòng (`Còn X phòng` / `Hết phòng`)
  - Giá thấp nhất / đêm (làm nổi bật mức giá tốt nhất trong nhóm so sánh!)
  - Chính sách nổi bật (Miễn phí hủy / Thanh toán tại khách sạn / Ăn sáng — chỉ hiển thị các cờ có thật)
  - Danh sách tiện ích khách sạn
  - Nút CTA **Chọn phòng** mở trực tiếp `/hotels/:id` theo đúng ngày lưu trú đang xem.

### FR-05: Mở Rộng API Backend Wishlist (0 EF Core Migration ưu tiên)
- Bổ sung endpoint xóa toàn bộ danh sách yêu thích của chính người dùng hiện tại:
  - `DELETE /api/app/customer/favorite-hotels` (`CustomerFavoriteHotelAppService.ClearAllAsync()` — `[Authorize]`, Zero IDOR theo `CurrentUser.GetId()`).
- Bổ sung endpoint trả danh sách yêu thích kèm metadata lưu (hoặc giữ `GetFavoriteHotelIdsAsync` đã sắp xếp `OrderByDescending(CreationTime)` để bảo toàn thứ tự *Mới lưu gần nhất* — chốt chi tiết tại bước Clarify).
- Khi truy vấn chi tiết các khách sạn yêu thích theo `hotelIds`, xử lý an toàn trường hợp khách sạn không còn khả dụng / đã tạm ngừng khai thác (không làm lỗi cả trang).

---

## 4. Yêu Cầu Phi Chức Năng & Ràng Buộc Hiến Pháp

- **Zero Mock Data:** 100% giá, tồn kho, đánh giá, tiện ích, trạng thái yêu thích đều lấy từ Backend thật.
- **Zero IDOR:** Toàn bộ thao tác `GET`/`POST`/`DELETE`/`SYNC`/`CLEAR` của `CustomerFavoriteHotelAppService` bắt buộc định danh qua `CurrentUser.GetId()`.
- **Zero Native Controls:** Toàn bộ dropdown dùng `<bh-searchable-select>`, modal dùng `<bh-modal>`, ngày dùng date picker của hệ thống.
- **Thương hiệu Khách hàng:** Đỏ sẫm `#990000`, Đen `#000000`, Nền Trắng `#FFFFFF`, font tiếng Việt `Lora` / `Be Vietnam Pro`.
- **Song ngữ 100% VI/EN:** Đồng bộ đầy đủ `vi.json`, `en.json` và `npm run sync:i18n`.

---

## 5. Trường Hợp Biên (Edge Cases)

1. **Khách lưu ở tab `/hotels` rồi chuyển sang `/wishlist`:** Danh sách và badge đếm phải đồng bộ ngay lập tức qua `CustomerWishlistService` signal.
2. **Khách đang bật so sánh rồi bấm bỏ yêu thích 1 trong các khách sạn đang chọn so sánh:** Tự động loại khách sạn đó khỏi danh sách so sánh.
3. **Khách vãng lai bấm Đăng nhập từ `/wishlist`:** Sau khi đăng nhập thành công và quay lại `/wishlist`, `CustomerWishlistService.ensureLoaded()` tự động gọi `POST /sync` gộp danh sách `localStorage` vào DB mà không trùng lặp.
4. **Khách sạn đã lưu trước đó sau này bị ngừng khai thác (`Status != Operating`) hoặc tạm hết phòng/chưa mở giá:** Không gây crash 404/500; với khách sạn đã bị loại khỏi danh sách mở bán, hệ thống tự lọc gọn hoặc hiển thị thông báo rõ ràng (chốt ở Clarify).
5. **Danh sách trống sau khi gỡ mục cuối cùng:** Chuyển mượt về Empty State và ẩn thanh so sánh.

---

## 6. Tiêu Chí Chấp Nhận (Acceptance Criteria)

- [ ] Biểu tượng Trái tim + badge số lượng hiển thị trên Header Khách hàng và cập nhật tức thì khi thả/bỏ tim ở `/hotels`, `/hotels/:id`, `/wishlist`.
- [ ] Trang `/wishlist` hoạt động mượt cho cả khách vãng lai (`localStorage`) lẫn khách đăng nhập (DB), không bị redirect cưỡng bức sang login.
- [ ] Đổi ngày nhận–trả phòng / số khách / số phòng trên `/wishlist` cập nhật đúng giá/đêm và tình trạng phòng trống từ Backend.
- [ ] Lọc tỉnh/thành phố, sắp xếp (bao gồm *Mới lưu gần nhất* & *Đánh giá cao nhất*), gỡ từng mục và *Xóa tất cả* (có `<bh-modal>` xác nhận) hoạt động chính xác.
- [ ] So sánh song song 2–3 khách sạn hiển thị đầy đủ dữ liệu thật, đánh dấu giá tốt nhất và chuyển thẳng tới `/hotels/:id`.
- [ ] `npx ngc --noEmit` 0 lỗi, Backend build 0 lỗi, Integration Tests PASS 100%, 0 khóa i18n bị thiếu.

---

## 7. Quyết Định Đã Chốt (Clarifications — Session 2026-12-21)

- **Q1 — Phạm vi lưu trữ (0 EF Core Migration):** Tái sử dụng 100% bảng cấp Host `AppCustomerFavoriteHotels` (`CustomerFavoriteHotel`) đã tạo ở `RM-036` (**0 EF Core Migration mới**). Chỉ bổ sung endpoint `DELETE /api/app/customer/favorite-hotels` (`ClearAllAsync`) và giữ thứ tự `OrderByDescending(CreationTime)` từ `GetFavoriteHotelIdsAsync` để hỗ trợ chế độ sắp xếp mặc định **Mới lưu gần nhất**.
- **Q2 — So sánh nhanh song song (2–3 khách sạn):** **Có triển khai** ngay trong `RM-037`. Cho phép tích chọn tối đa **3 khách sạn** yêu thích kèm **Thanh nổi So sánh (Sticky Comparison Bar)** phía dưới và `<bh-modal>` bảng so sánh song song dữ liệu thật (Ảnh & Tên, Hạng sao, Điểm đánh giá thật từ `RM-033`, Tỉnh/thành phố, Tình trạng phòng, Giá/đêm có đánh dấu mức giá tốt nhất, Chính sách, Tiện ích và nút **Chọn phòng** dẫn thẳng tới `/hotels/:id`).
- **Q3 — Khách sạn tạm ngừng bán/chưa mở giá:** **Tự động ẩn** đồng nhất với quy tắc của `/hotels` (`PublicHotelAppService.GetActiveOperatingHotelsAsync`: yêu cầu `Operating` + có phòng `Active` + có `HotelRatePlan` đang bật). Khi số lượng ID đang lưu trong Wishlist lớn hơn số khách sạn khả dụng trả về (ở trạng thái không lọc thành phố), hiển thị 1 thông báo nhẹ giải thích có một số khách sạn đã lưu hiện tạm ngừng nhận đặt.

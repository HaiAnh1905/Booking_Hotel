# Đặc Tả Chức Năng: Thiết Kế Lại Trang Danh Sách Khách Sạn Khách Hàng (RM-036)

**Nhánh / Thư mục tính năng:** `036-customer-hotel-listing-redesign`  
**Ngày tạo:** 2026-12-21  
**Trạng thái:** Implemented (Verified 2026-12-21)  
**Mã Roadmap:** `RM-036`  
**Wave:** Wave 1 — Vận hành nâng cao (All-in-One OTA + Integrated PMS)  
**Module:** Customer Discovery Portal (`PublicHotels`, `Wishlist`, `Shared UI`)  
**Priority:** P1  
**Nguồn yêu cầu:** `/speckit.specify RM-036` (phản hồi rà soát chi tiết 3 nhóm: Sửa ngay, Cải thiện UX, Bổ sung tính năng + mẫu bố cục danh sách khách sạn chuẩn OTA ngang)

---

## 1. Tổng quan (Overview)

### 1.1. Mục tiêu

Thiết kế lại toàn diện **Trang Danh sách Khách sạn phía Khách hàng (`/hotels`)** theo bố cục danh sách OTA hiện đại (cột bộ lọc bên trái có các nhóm thu gọn/mở rộng, thanh tìm kiếm gọn không che khuất nội dung, hàng tiêu đề kết quả rõ ràng và **thẻ khách sạn dạng ngang 3 cột**: Ảnh đại diện bên trái – Thông tin chi tiết ở giữa – Cột giá/tổng tiền/CTA & nút yêu thích bên phải), tuân thủ chặt chẽ nhận diện thương hiệu **Booking Hotel** (Đỏ sẫm `#990000`, Đen `#000000`, Nền Trắng `#FFFFFF`, font tiếng Việt `Lora` / `Be Vietnam Pro` — **không dùng màu xanh mặc định của ảnh mẫu tham khảo**).

Phạm vi chức năng giải quyết trọn vẹn **3 nhóm yêu cầu từ người dùng**:

#### Nhóm 1 — Các vấn đề cần sửa ngay (Must-Fix)
1. **Rút gọn định dạng ngày trên Thanh tìm kiếm (`BhHotelSearchBarComponent`):**
   - Thay chuỗi dài kiểu `Th 2, 21 thg 12 - Th 3, 22 thg 12 (1 đêm)` dễ bị cắt `...` sang định dạng gọn, rõ ngày/tháng/năm: **`21/12/2026 – 22/12/2026 (1 đêm)`** (và tương ứng tiếng Anh `21/12/2026 – 22/12/2026 (1 night)` / `2 nights`).
   - Bảo đảm ô ngày hiển thị đầy đủ không bị cắt xén trên Desktop và tự co gọn hợp lý trên Mobile.
2. **Sửa lỗi Thanh tìm kiếm che khuất tiêu đề kết quả (`Tìm thấy X khách sạn`):**
   - Sửa cơ chế `position: sticky` / `top` / khoảng cách đệm (`padding-top` / `margin-top`) của `.bh-list-search-strip` so với thanh điều hướng & breadcrumb của `CustomerLayoutComponent`, đồng thời điều chỉnh `top` của sidebar lọc (`.bh-filter-card`) để không bao giờ đè lên tiêu đề kết quả hay nội dung bên dưới khi mới vào trang hoặc khi cuộn.
3. **Hiển thị đầy đủ & minh bạch thông tin giá phòng trên thẻ khách sạn:**
   - Thay vì chỉ hiện một con số `2.750.000 đ / đêm`, cột giá bên phải của mỗi thẻ khách sạn hiển thị đầy đủ dữ liệu thật từ Backend (`PublicHotelAppService`, theo liên kết `RM-030`/`RM-031`):
     - **Giá thấp nhất / đêm** trong các phòng có thể đặt (`StartingNightlyPrice`), kèm **tên hạng phòng áp dụng** (`CheapestRoomTypeName`, ví dụ: *Từ giá Phòng Đôi Superior*).
     - **Tổng tiền dự kiến cho toàn bộ kỳ lưu trú** (`StartingTotalStayPrice` cho `nights` đêm × `rooms` phòng).
     - **Nhãn minh bạch thuế & phí** (`IsTaxAndFeeIncluded`: *"Đã bao gồm thuế & phí"* hoặc *"Chưa bao gồm thuế & phí"* — đặt rõ ở cột giá và/hoặc thanh thông tin kết quả).
     - Nếu khách sạn tạm hết phòng cho khoảng ngày đã chọn: hiển thị trạng thái rõ ràng (*Hết phòng trong ngày đã chọn*) thay vì giá trống khó hiểu.

#### Nhóm 2 — Cải thiện trải nghiệm UX
4. **Phân tách rõ Hạng sao khách sạn với Điểm đánh giá khách hàng:**
   - **Hạng sao khách sạn (`StarRating` 1–5★):** Hiển thị biểu tượng sao vàng kèm nhãn/tooltip rõ ràng (ví dụ: *Khách sạn 4 sao*), tách biệt hoàn toàn với điểm đánh giá của khách hàng.
   - **Điểm đánh giá khách hàng (`ReviewScore` / `ReviewCount`):** Tách rõ khỏi hạng sao khách sạn; khi `ReviewCount === 0` (trước khi `RM-033` có dữ liệu) hiển thị nhãn trung thực *"Chưa có đánh giá"*, đồng thời mở sẵn trường `ReviewScore`/`ReviewCount` & tùy chọn sắp xếp theo đánh giá để nối thẳng với `RM-033` — **tuyệt đối không dùng số liệu giả (Zero Mock Data)**.
5. **Chuẩn hóa nhãn vị trí/thành phố không bị cắt cụt (`Thành phố Đ...`):**
   - Tạo hàm chuẩn hóa hiển thị tên thành phố ngắn gọn: bỏ tiền tố lặp `Thành phố ` / `Tỉnh ` cho các thành phố ngắn (`Thành phố Đà Nẵng` → **`Đà Nẵng`**, `Thành phố Hà Nội` → **`Hà Nội`**, `Thành phố Huế` → **`Huế`**, riêng `Thành phố Hồ Chí Minh` giữ nguyên **`TP. Hồ Chí Minh`** hoặc **`Thành phố Hồ Chí Minh`** tùy độ rộng, không cắt cụt bằng `...` trên badge ảnh nữa).
   - Đặt địa chỉ + tên thành phố rõ ràng ở cột thông tin giữa (ngay dưới tên khách sạn, tương tự bố cục tham khảo) thay vì nhét vào badge chật hẹp trên góc ảnh.
6. **Thu gọn hiển thị tiện ích trên thẻ khách sạn:**
   - Chuyển từ các thẻ tiện ích to sang dạng **chip/icon gọn 1 dòng**, giới hạn tối đa **3–4 tiện ích nổi bật** kèm badge **`+N tiện ích khác`** (hover hoặc tooltip hiển thị danh sách đầy đủ các tiện ích còn lại).
7. **Hiển thị tóm tắt các hạng phòng khả dụng thay vì chỉ `4 hạng phòng`:**
   - Backend trả về danh sách rút gọn tối đa **3 hạng phòng đại diện** (`RoomPreviews`: tên hạng phòng, loại giường từ `Room.BedType`, sức chứa tối đa `MaxOccupancy`, diện tích `SizeSquareMeters`, số phòng trống `AvailableRoomCount`, giá khởi điểm nếu có), ví dụ:
     - *Phòng Deluxe · 1 giường đôi*
     - *Phòng Superior · 2 giường đơn*
     - *Phòng Family · 2 giường đôi*
   - Nếu có nhiều hơn 3 hạng phòng, hiển thị thêm dòng `+N hạng phòng khác`.

#### Nhóm 3 — Bổ sung tính năng tìm kiếm, lọc & yêu thích
8. **Mở rộng sắp xếp (`SortBy`):**
   - Mặc định / Phổ biến (`Default`)
   - Giá thấp nhất (`PriceAsc`)
   - Giá cao nhất (`PriceDesc`)
   - Hạng sao cao nhất (`StarRatingDesc`)
   - Điểm đánh giá cao nhất (`ReviewScoreDesc` — kết nối thật với dữ liệu đánh giá, fallback hạng sao khi chưa có đánh giá)
   - *(Theo Q2: chưa mở sắp xếp theo khoảng cách do bảng `Hotel` chưa có cột tọa độ — tránh số km giả theo Zero Mock Data).*
9. **Sidebar Bộ lọc nâng cao (có nhóm thu gọn/mở rộng + Chip lọc nhanh đang chọn):**
   - **Tìm theo tên khách sạn** (ô tìm nhanh ngay đầu sidebar).
   - **Khoảng giá mỗi đêm:** chọn nhanh theo bậc giá phổ biến + nhập Từ / Đến (VNĐ).
   - **Thành phố / Khu vực:** danh sách thành phố thật từ `availableCities` (hiển thị tên đã chuẩn hóa).
   - **Hạng sao khách sạn:** checkbox chọn nhiều mức sao (5★, 4★, 3★, 2★, 1★) kèm số lượng khách sạn thật theo từng mức sao (facet count).
   - **Lọc tiện ích:** checkbox chọn nhiều tiện ích nổi bật thật có trong dữ liệu khách sạn (Wi-Fi, Hồ bơi, Bãi đỗ xe, Phòng gym, Nhà hàng, Đưa đón sân bay...).
   - **Lọc chính sách đặt phòng (100% dữ liệu thật từ `RatePlan` / `HotelRatePlan`):**
     - **Miễn phí hủy** (`IsRefundable == true`)
     - **Bao gồm ăn sáng** (`IncludesBreakfast == true`)
     - **Thanh toán tại khách sạn** (`PaymentPolicy == PayAtHotel`)
   - **Lọc chỉ xem Khách sạn yêu thích** (khi người dùng đã lưu ít nhất 1 khách sạn yêu thích).
   - **Chip bộ lọc đang áp dụng** phía trên danh sách kết quả để xóa từng tiêu chí hoặc đặt lại tất cả trong 1 chạm; hỗ trợ Drawer lọc gọn gàng trên Mobile.
10. **Lưu khách sạn yêu thích (Wishlist — khuyến nghị ưu tiên):**
    - Nút trái tim (Toggle Yêu thích) trên mỗi thẻ khách sạn tại `/hotels` (và đồng bộ hiển thị nếu mở `/hotels/:id`).
    - Hiển thị bộ đếm số khách sạn đã lưu yêu thích + bộ lọc nhanh *"Chỉ xem đã yêu thích"* giúp khách hàng so sánh thuận tiện trước khi đặt (lưu bền vững qua bảng `CustomerFavoriteHotel` cho khách đã đăng nhập + `localStorage` cho khách vãng lai, tự động gộp khi đăng nhập — `Q1`).
11. **Hiển thị Bản đồ xem vị trí khách sạn:**
    - Nút **Xem bản đồ** trên thẻ khách sạn mở modal nhúng bản đồ theo địa chỉ (`Address, City`) không cần API key trả phí, kèm liên kết mở Google Maps (`Q2`).

### 1.2. Phạm vi rõ ràng (Scope Boundaries)

- **Trong phạm vi (In-Scope):**
  - Thiết kế lại toàn diện UI/UX trang `/hotels` (`HotelListComponent`) theo bố cục thẻ ngang OTA chuẩn thương hiệu Booking Hotel (`#990000` / `#000000` / `#FFFFFF`), kèm Skeleton Loading, Empty State gợi ý nới lỏng bộ lọc, Responsive Mobile Filter Drawer.
  - Sửa định dạng ngày gọn trên `BhHotelSearchBarComponent` (áp dụng nhất quán cả trang chủ `/` và `/hotels`) và sửa triệt để lỗi sticky bar đè tiêu đề kết quả.
  - Mở rộng `GetPublicHotelsInput`, `PublicHotelSummaryDto`, `PublicHotelListResultDto` và `PublicHotelAppService.GetListAsync` để trả về: giá thấp nhất + tên hạng phòng rẻ nhất + tổng tiền dự kiến + trạng thái thuế/phí, tóm tắt tối đa 3 hạng phòng (`RoomPreviews` kèm `BedType`), cờ chính sách (`HasFreeCancellation`, `HasBreakfastIncluded`, `HasPayAtHotel`), danh sách tiện ích khả dụng & bộ đếm facet thật, hỗ trợ lọc theo tiện ích & chính sách & nhiều mức sao, và mở rộng `PublicHotelSortBy`.
  - Bổ sung tính năng **Lưu khách sạn yêu thích (Wishlist)** và **Xem bản đồ vị trí khách sạn** theo phương án được chốt tại bước Clarify.
  - Đồng bộ song ngữ Việt – Anh (`vi.json`, `en.json`, `npm run sync:i18n`), 0 thẻ `<select>` / `<input type="date">` thuần, kiểm thử Backend + Angular `ngc`.
- **Ngoài phạm vi (Out-of-Scope):**
  - Xây dựng luồng gửi, phản hồi và kiểm duyệt đánh giá khách hàng (thuộc hạng mục riêng `RM-033`).
  - Thay đổi trang quản lý khách sạn của Tenant Admin (`/tenant/hotels`).
  - Tích hợp bản đồ trả phí yêu cầu API key thương mại (Google Maps Paid Billing / Mapbox Paid) nếu chưa được cấp key.

### 1.3. Nguyên tắc nghiệp vụ cốt lõi (Business Rules)

- **BR-001 (Zero Mock Data — Dữ Liệu Thật 100%):**
  - Giá phòng, tổng tiền kỳ lưu trú, trạng thái thuế/phí, hạng phòng & loại giường, tiện ích, chính sách hoàn hủy/ăn sáng/thanh toán tại KS, và số đếm bộ lọc (facet counts) phải tính 100% từ dữ liệu thật trong CSDL theo đúng liên kết `HotelRatePlan` (`RM-030`/`RM-031`).
  - Tuyệt đối không sinh điểm đánh giá giả, không sinh dòng *"Last Booked - 18 hours ago"* giả, không sinh `% giảm giá` giả khi không có dữ liệu khuyến mãi thực.
- **BR-002 (Nhất Quán Giá Giữa `/hotels` và `/hotels/:id`):**
  - `StartingNightlyPrice`, `StartingTotalStayPrice`, `CheapestRoomTypeName` và `IsTaxAndFeeIncluded` trên thẻ khách sạn `/hotels` phải dùng chung logic tính giá động theo khoảng ngày (`CheckInDate`–`CheckOutDate`, `Guests`, `Rooms`) từ `PublicHotelDiscoveryDomainService` để khớp 100% với giá khi khách bấm vào `/hotels/:id`.
- **BR-003 (Phân Tách Hạng Sao & Điểm Đánh Giá):**
  - Luôn phân biệt rõ **Hạng sao khách sạn (`Hotel.StarRating`)** với **Điểm đánh giá khách hàng**; không dùng hạng sao khách sạn làm điểm đánh giá người dùng.
- **BR-004 (Bảo Toàn Phiên Tìm Kiếm `RM-014`):**
  - Giữ nguyên cơ chế bảo toàn tiêu chí tìm kiếm 3 ô (`destination`, `checkInDate`, `checkOutDate`, `adults`, `children`, `rooms`) qua F5 và truyền đúng query params sang `/hotels/:id`.
- **BR-005 (Quyền Riêng Tư & Bảo Mật Wishlist):**
  - Nếu Wishlist lưu trên Backend cho tài khoản đã đăng nhập, mọi thao tác thêm/xóa/truy vấn yêu thích bắt buộc lấy danh tính từ `CurrentUser.GetId()` (Zero IDOR); khách chưa đăng nhập không bị chặn duyệt `/hotels` (có thể lưu tạm `localStorage` hoặc nhắc đăng nhập theo phương án chốt ở Q1).

---

## Clarifications

### Session 2026-12-21

- **Q1 (Cơ chế lưu Khách sạn yêu thích — Wishlist):** Lưu bền vững trong **Database (`CustomerFavoriteHotel` — 1 EF Core Migration nhỏ, bảng cấp Host, unique index `(UserId, HotelId)`)** cho khách hàng đã đăng nhập (đồng bộ đa thiết bị, Zero IDOR theo `CurrentUser.GetId()`), và tự động dùng `localStorage` cho khách vãng lai chưa đăng nhập (tự đồng bộ/gộp lên Backend khi đăng nhập).
- **Q2 (Bản đồ & Sắp xếp theo khoảng cách):** Bổ sung nút **Xem bản đồ** trên thẻ khách sạn mở modal nhúng bản đồ theo `Address, City` (iframe Google Maps / OpenStreetMap không cần API key trả phí, kèm liên kết mở tab bản đồ ngoài); **không thêm cột tọa độ và chưa bật sắp xếp khoảng cách** để tránh số km giả (tuân thủ Zero Mock Data).
- **Q3 (Điểm đánh giá khách hàng khi `RM-033` chưa triển khai):** Tách rõ **Hạng sao khách sạn (★)** khỏi **Đánh giá khách hàng** — hiển thị nhãn trung thực *"Chưa có đánh giá"* khi `ReviewCount === 0`, đồng thời mở sẵn trường `ReviewScore`/`ReviewCount` trên DTO & tùy chọn sắp xếp `ReviewScoreDesc` (fallback `StarRating`) để tự động nối với `RM-033`.

---

## 2. Kịch Bản Người Dùng & Kiểm Thử (User Scenarios & Testing)

### User Story 1 — Tìm Kiếm Rõ Ngày, Không Bị Che Tiêu Đề & Xem Giá Minh Bạch (Priority: P1)

Khách hàng vào `/hotels`, chọn khoảng ngày lưu trú trên thanh tìm kiếm và xem ngay danh sách kết quả với giá thấp nhất theo hạng phòng, tổng tiền dự kiến và thông tin thuế/phí rõ ràng.

**Kiểm thử độc lập:** Mở `/hotels` với ngày `21/12/2026` → `23/12/2026` (2 đêm, 1 phòng). Kiểm tra thanh ngày hiển thị gọn `21/12/2026 – 23/12/2026 (2 đêm)` không bị `...`; dòng `Tìm thấy X khách sạn` hiển thị trọn vẹn không bị thanh tìm kiếm che; mỗi thẻ khách sạn hiển thị tên thành phố gọn (`Đà Nẵng`), giá/đêm, tên hạng phòng rẻ nhất, tổng tiền 2 đêm và nhãn thuế/phí.

**Kịch bản chấp nhận:**
1. **Given** khách hàng chọn ngày nhận/trả phòng, **When** xem ô ngày trên thanh tìm kiếm, **Then** chuỗi ngày hiển thị theo định dạng `dd/MM/yyyy – dd/MM/yyyy (N đêm)` không bị cắt `...`.
2. **Given** khách hàng mở `/hotels` và cuộn trang lên/xuống, **When** quan sát phần tiêu đề kết quả và sidebar bộ lọc, **Then** thanh tìm kiếm không che khuất dòng `Tìm thấy X khách sạn` hay các chip bộ lọc.
3. **Given** khách sạn có nhiều hạng phòng/gói giá mở bán, **When** hiển thị trên thẻ kết quả, **Then** cột giá hiển thị giá thấp nhất/đêm của phòng đặt được, tên hạng phòng tương ứng, tổng tiền dự kiến cho toàn bộ số đêm/phòng và ghi chú thuế/phí khớp với `/hotels/:id`.

---

### User Story 2 — So Sánh Nhanh Khách Sạn Qua Tiện Ích Gọn, Tóm Tắt Hạng Phòng & Wishlist (Priority: P1)

Khách hàng lướt thẻ khách sạn dạng ngang, xem nhanh 3–4 tiện ích nổi bật (+N khác), 2–3 hạng phòng kèm loại giường, xem vị trí trên bản đồ và bấm biểu tượng trái tim để lưu khách sạn yêu thích vào danh sách so sánh.

**Kiểm thử độc lập:** Trên `/hotels`, kiểm tra thẻ khách sạn có 8 tiện ích chỉ hiển thị 4 tiện ích gọn + `+4 tiện ích khác`; hiển thị tối đa 3 dòng tóm tắt hạng phòng kèm loại giường; bấm nút trái tim trên 2 khách sạn → biểu tượng chuyển trạng thái đã lưu → bật lọc *"Đã yêu thích"* → danh sách chỉ còn đúng 2 khách sạn đó.

**Kịch bản chấp nhận:**
1. **Given** khách sạn có nhiều hơn 4 tiện ích, **When** render thẻ khách sạn, **Then** chỉ hiển thị tối đa 4 tiện ích gọn kèm badge `+N tiện ích khác` (hover/click xem đầy đủ).
2. **Given** khách sạn có các hạng phòng hoạt động, **When** render thẻ khách sạn, **Then** hiển thị danh sách rút gọn tên hạng phòng + thông tin giường (nếu có) / sức chứa thay vì chỉ hiện số tổng `4 hạng phòng`.
3. **Given** khách hàng bấm nút trái tim trên một thẻ khách sạn, **When** thao tác hoàn tất, **Then** khách sạn được lưu vào Wishlist, bộ đếm yêu thích tăng lên và có thể lọc nhanh các khách sạn đã lưu.

---

### User Story 3 — Lọc Đa Tiêu Chí Theo Chính Sách, Tiện Ích, Hạng Sao & Sắp Xếp (Priority: P1)

Khách hàng lọc đồng thời theo nhiều mức sao, khoảng giá, tiện ích (Wi-Fi, Hồ bơi, Bãi đỗ xe...) và chính sách (Miễn phí hủy, Bao gồm ăn sáng, Thanh toán tại khách sạn), xem chip lọc đang chọn và sắp xếp kết quả theo nhu cầu.

**Kiểm thử độc lập:** Tích chọn `Miễn phí hủy` + tiện ích `Hồ bơi` + `4 sao` → kết quả tự cập nhật từ Backend, hiển thị 3 chip lọc phía trên danh sách; bấm `×` trên chip `Hồ bơi` → chỉ gỡ điều kiện hồ bơi và tải lại kết quả; đổi sắp xếp sang `Giá thấp nhất` → danh sách sắp đúng tăng dần theo `StartingNightlyPrice`.

**Kịch bản chấp nhận:**
1. **Given** khách hàng chọn bộ lọc chính sách (`Miễn phí hủy`, `Thanh toán tại khách sạn`, `Bao gồm ăn sáng`) và tiện ích, **When** áp dụng lọc, **Then** Backend chỉ trả về các khách sạn có ít nhất một gói giá/phòng đáp ứng đầy đủ các tiêu chí đó.
2. **Given** khách hàng đang áp dụng nhiều bộ lọc, **When** bấm xóa 1 chip lọc hoặc bấm Đặt lại, **Then** tiêu chí tương ứng được gỡ bỏ ngay và danh sách tự cập nhật.
3. **Given** không có khách sạn nào khớp bộ lọc, **When** API trả về rỗng, **Then** hiển thị Empty State rõ ràng kèm nút gỡ bộ lọc nhanh.

---

## 3. Yêu Cầu Chức Năng (Functional Requirements)

- **FR-001 (Search Bar & Layout Fix):** Định dạng ngắn ngày `dd/MM/yyyy – dd/MM/yyyy (N đêm)` trên `BhHotelSearchBarComponent`; sửa sticky positioning & khoảng đệm trên `/hotels` để không bao giờ che khuất tiêu đề kết quả.
- **FR-002 (Backend Public Hotels API Enhancement):** Mở rộng `GetPublicHotelsInput` (thêm `StarRatings` đa chọn, `Amenities` đa chọn, `FreeCancellationOnly`, `BreakfastIncludedOnly`, `PayAtHotelOnly`, `HotelIds` cho lọc Wishlist, mở rộng `PublicHotelSortBy`) và `PublicHotelSummaryDto` (thêm `CheapestRoomTypeName`, `StartingTotalStayPrice`, `IsTaxAndFeeIncluded`, `RoomPreviews`, `HasFreeCancellation`, `HasBreakfastIncluded`, `HasPayAtHotel`, `ReviewScore?`, `ReviewCount`) + `PublicHotelListResultDto` (thêm `AvailableAmenities`, `StarFacetCounts`).
- **FR-003 (OTA Horizontal Hotel Card Redesign):** Thiết kế lại thẻ khách sạn trên `/hotels` theo bố cục 3 cột chuẩn OTA (Ảnh trái có nút Wishlist, Thông tin giữa gồm Tên + Hạng sao tách riêng đánh giá + Thành phố chuẩn hóa không lặp `"Thành phố"` + Địa chỉ & nút Xem bản đồ + 3–4 tiện ích gọn & `+N khác` + Tóm tắt tối đa 3 hạng phòng/giường + Badge chính sách, Cột giá phải gồm Giá thấp nhất/đêm + Tên hạng phòng + Tổng tiền dự kiến + Ghi chú thuế/phí + Nút xem chi tiết).
- **FR-004 (Advanced Filter Sidebar, Active Chips & Mobile Drawer):** Sidebar lọc thu gọn/mở rộng (Tên khách sạn, Khoảng giá, Thành phố, Hạng sao kèm facet count, Tiện ích, Chính sách, Đã yêu thích), chip lọc đang áp dụng có nút xóa từng mục, thanh sắp xếp & skeleton loading.
- **FR-005 (Wishlist — Khách Sạn Yêu Thích):** Bảng `CustomerFavoriteHotel` + API `/api/app/customer/favorite-hotels` (`GET`, `POST /{hotelId}`, `DELETE /{hotelId}`, `POST /sync` gộp từ `localStorage`), nút trái tim toggle trên thẻ khách sạn, bộ đếm & lọc *"Đã yêu thích"* trên `/hotels` (`Q1`).
- **FR-006 (Map View — Xem Bản Đồ Vị Trí):** Nút **Xem bản đồ** trên thẻ khách sạn mở `<bh-modal>` nhúng bản đồ theo `Address, City` kèm nút mở Google Maps ngoài (`Q2`).

---

## 4. Điểm Cần Làm Rõ (Open Questions)

*Tất cả 3 câu hỏi làm rõ đã được chốt trong mục **Clarifications (Session 2026-12-21)** — sẵn sàng chuyển sang `/speckit.plan RM-036`.*

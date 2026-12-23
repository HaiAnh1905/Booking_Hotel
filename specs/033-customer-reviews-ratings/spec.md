# Đặc Tả Chức Năng: Chức Năng Đánh Giá Khách Hàng (RM-033)

**Nhánh / Thư mục tính năng:** `033-customer-reviews-ratings`  
**Ngày tạo:** 2026-12-21  
**Trạng thái:** Implemented (Verified 2026-12-21)  
**Mã Roadmap:** `RM-033`  
**Wave:** Wave 1 — Vận hành nâng cao (All-in-One OTA + Integrated PMS)  
**Module:** Customer Reviews & Manager Feedback (`Reviews`, `PublicHotels`, `ManagerFeedback`, `Notifications`)  
**Priority:** P1  
**Nguồn yêu cầu:** `/speckit.specify RM-033` (dựa trên `docs/roadmap.md#RM-033` — khép kín luồng đánh giá khách hàng từ `/my-bookings` → hiển thị công khai trên `/hotels/:id` & `/hotels` (`RM-036`) → quản lý/phản hồi/kiểm duyệt trên `/manager/reviews`, kế thừa thực thể `BookingHotel.Reviews.Review` và `ManagerFeedbackAppService` đã có sẵn)

---

## 1. Tổng quan (Overview)

### 1.1. Mục tiêu & Hiện trạng mã nguồn

Trong hệ thống hiện tại đã tồn tại sẵn:
- Thực thể **`BookingHotel.Reviews.Review`** (bảng `AppReviews`, unique filtered index `BookingId` khi `IsDeleted = 0`) gồm 4 tiêu chí chấm điểm **1–5** (`CleanlinessScore` — Vệ sinh, `StaffScore` — Nhân viên/Dịch vụ, `AmenitiesScore` — Tiện nghi, `LocationScore` — Vị trí), `OverallScore` (trung bình 4 tiêu chí, làm tròn 1 chữ số thập phân), `Comment` (tối đa 4.000 ký tự), và `OfficialReply` / `RepliedById` / `RepliedAt`.
- Quyền hạn **`BookingHotelPermissions.Reviews`** (`.Default`, `.Reply`, `.ManageComplaints`).
- Trang quản trị phản hồi sơ bộ bên Hotel Manager (`/manager/reviews` — `ReviewListComponent` + `ManagerFeedbackAppService`).

Tuy nhiên, **toàn bộ phía Khách hàng & Công khai vẫn chưa có** (khách hàng không có màn hình/API gửi đánh giá, trang `/hotels/:id` và `/hotels` chưa hiển thị điểm & danh sách đánh giá thực tế, và phía Manager chưa có kiểm duyệt ẩn/hiện hay phát thông báo khi phản hồi).

`RM-033` hoàn thiện khép kín hệ thống **Đánh giá Khách hàng Đã Xác Thực (Verified Guest Reviews & Ratings)** qua **3 trụ cột chính**:

1. **Gửi & Xem Đánh Giá Chính Chủ (Phía Khách Hàng — `/my-bookings`):**
   - Chỉ khách hàng **chính chủ (`Booking.GuestId == CurrentUser.GetId()`)** của đơn đặt phòng đã hoàn tất lưu trú (**`BookingStatus.Completed`**) mới được phép gửi đánh giá — mỗi đơn chỉ được gửi **1 đánh giá duy nhất** (khóa chặt ở cả Backend lẫn Unique Index DB, chống spam/đánh giá ảo).
   - Trên danh sách đơn `/my-bookings` (và chi tiết đơn):
     - Đơn `Completed` chưa đánh giá: hiển thị nút nổi bật **"Viết đánh giá"**.
     - Đơn `Completed` đã đánh giá: hiển thị tóm tắt điểm đã chấm + nút **"Xem đánh giá"** (hiển thị nhận xét đã gửi và **Phản hồi chính thức** từ khách sạn nếu có).
   - Form gửi đánh giá (`<bh-modal>`): chấm sao 1–5 cho **4 tiêu chí** (*Vệ sinh*, *Nhân viên & Dịch vụ*, *Tiện nghi*, *Vị trí*), hiển thị điểm tổng hợp thang **5.0** tự tính trực tiếp (`Q3`), ô nhận xét chi tiết (10–4.000 ký tự), tùy chọn **Ẩn danh tên** (`IsAnonymous`, `Q2`); cho phép gửi trong vòng **30 ngày** kể từ ngày Check-out và chỉnh sửa **1 lần trong 7 ngày** sau khi gửi (`Q1`).
   - Sau khi khách gửi đánh giá thành công, hệ thống phát **thông báo nội bộ (`RM-028`)** tới `HotelManager` phụ trách cơ sở khách sạn đó.
2. **Hiển Thị Đánh Giá Công Khai (`/hotels/:id`, `/hotels` & Trang Chủ):**
   - **Trên Trang chi tiết khách sạn (`/hotels/:id`):**
     - Khu vực **Đánh giá của khách hàng** với:
       - Điểm tổng hợp thực tế + nhãn xếp loại (*Tuyệt vời*, *Rất tốt*, *Tốt*, *Khá*...) + tổng số lượt đánh giá đã xác thực.
       - Thanh điểm trung bình theo **4 tiêu chí** (*Vệ sinh*, *Nhân viên & Dịch vụ*, *Tiện nghi*, *Vị trí*).
       - Biểu đồ phân bổ theo mức sao (**5★ → 1★**) có thể bấm để lọc nhanh.
       - Bộ lọc theo mức sao & sắp xếp (*Mới nhất*, *Điểm cao nhất*, *Điểm thấp nhất*) dùng `<bh-searchable-select>` (0 native `<select>`), phân trang danh sách đánh giá.
       - Mỗi thẻ đánh giá hiển thị: tên khách (hoặc ẩn danh nếu chọn), avatar (nếu có), hạng phòng & thời gian lưu trú (tháng/năm), nhãn *"Khách đã lưu trú"*, điểm tổng + 4 tiêu chí, nội dung nhận xét, ngày đánh giá, và **Phản hồi chính thức từ khách sạn** (nếu Manager đã trả lời).
     - Nếu khách sạn chưa có đánh giá nào: hiển thị trạng thái trung thực *"Chưa có đánh giá nào cho khách sạn này"* (Zero Mock Data).
   - **Trên Trang danh sách khách sạn (`/hotels`, đồng bộ `RM-036`) & Trang chủ (`/`):**
     - `PublicHotelAppService` tính điểm trung bình & tổng lượt đánh giá **100% dữ liệu thật** từ `AppReviews` (loại trừ các đánh giá đã bị ẩn kiểm duyệt), tách biệt rõ với **Hạng sao khách sạn (`Hotel.StarRating`)**.
3. **Quản Lý, Phản Hồi & Kiểm Duyệt Đánh Giá (Phía Hotel Manager — `/manager/reviews`):**
   - Nâng cấp màn hình `/manager/reviews` (`ReviewListComponent`, chuẩn Concept Đen `#000000` / Cyan `#00FFFF`, 0 native `<select>`):
     - Thống kê tổng quan thật của cơ sở đang chọn: Điểm trung bình, Tổng số đánh giá, Số đánh giá chưa phản hồi, Số đánh giá đang ẩn (nếu bật kiểm duyệt).
     - Lọc theo mức điểm, trạng thái phản hồi (*Tất cả / Chưa phản hồi / Đã phản hồi*) và trạng thái hiển thị (*Tất cả / Đang hiển thị / Đã ẩn*), tìm kiếm theo mã booking / tên khách / nội dung.
     - Viết / chỉnh sửa **Phản hồi chính thức** (`ReplyToReviewAsync`) — tự động gửi **thông báo In-App (`RM-022`)** tới khách hàng sở hữu đánh giá đó.
     - Kiểm duyệt **Ẩn / Hiện** đánh giá vi phạm kèm lý do bắt buộc (`IsHidden`, `HiddenReason`, `HiddenById`, `HiddenAt` — bảo toàn dữ liệu, không xóa cứng; đánh giá bị ẩn không xuất hiện trên `/hotels/:id` và không tính vào điểm trung bình công khai, `Q2`).

### 1.2. Phạm vi rõ ràng (Scope Boundaries)

- **Trong phạm vi (In-Scope):**
  - Tái sử dụng & mở rộng thực thể `BookingHotel.Reviews.Review` (`AppReviews`) và `ManagerFeedbackAppService` / `ReviewListComponent` hiện có.
  - API Khách hàng `/api/app/customer/reviews` (`[Authorize]`, Zero IDOR theo `CurrentUser.GetId()`).
  - API Công khai `/api/app/public/hotels/{hotelId}/reviews` (`[AllowAnonymous]`) và đồng bộ điểm trung bình thật vào `PublicHotelAppService`.
  - Tích hợp gửi/xem đánh giá trên `/my-bookings`, hiển thị đầy đủ trên `/hotels/:id`, đồng bộ thẻ khách sạn trên `/hotels`, và nâng cấp `/manager/reviews`.
  - Thông báo 2 chiều: Khách gửi đánh giá → `StaffNotification` tới `HotelManager` (`RM-028`); Manager phản hồi → `CustomerNotification` tới khách hàng (`RM-022`).
  - Song ngữ đầy đủ VI/EN (`vi.json`, `en.json`, `npm run sync:i18n`) và Integration Tests Backend.
- **Ngoài phạm vi (Out-of-Scope):**
  - Cho phép khách chưa từng đặt phòng hoặc đơn chưa `Completed` (`PendingPayment`, `Confirmed`, `CheckedIn`, `Cancelled`, `NoShow`) gửi đánh giá.
  - Xóa cứng đánh giá khỏi CSDL (vi phạm nguyên tắc bảo toàn dữ liệu kiểm toán).
  - Hệ thống bầu chọn *"Hữu ích / Báo cáo lạm dụng"* từ cộng đồng khách vãng lai (có thể bổ sung sau).

### 1.3. Nguyên tắc nghiệp vụ cốt lõi (Business Rules)

- **BR-001 (Đánh Giá Đã Xác Thực — Verified Stay Only & Zero IDOR):**
  - Chỉ cho phép tạo đánh giá khi `booking.GuestId == CurrentUser.GetId()` và `booking.BookingStatus == BookingStatus.Completed`.
  - Mỗi `BookingId` chỉ có tối đa **1** đánh giá hoạt động (`UX` trên `AppReviews.BookingId`).
- **BR-002 (Tính Điểm Backend-Authoritative & Validation):**
  - Cả 4 tiêu chí `CleanlinessScore`, `StaffScore`, `AmenitiesScore`, `LocationScore` bắt buộc là số nguyên trong đoạn `[1, 5]`.
  - Backend tự tính `OverallScore = Math.Round((Cleanliness + Staff + Amenities + Location) / 4.0, 1)` (tuyệt đối không tin `OverallScore` gửi từ client).
  - `Comment` bắt buộc tối thiểu `10` ký tự và tối đa `4000` ký tự (chống nội dung rỗng/whitespace).
- **BR-003 (Bảo Toàn Dữ Liệu & Cô Lập Quản Lý):**
  - Hotel Manager chỉ xem, phản hồi và kiểm duyệt đánh giá thuộc cơ sở khách sạn mình được phân công (`CheckHotelManagerAccessAsync(hotelId)`).
  - Không xóa cứng đánh giá; kiểm duyệt ẩn lưu đầy đủ `HiddenReason`, `HiddenById`, `HiddenAt` và loại trừ đánh giá ẩn khỏi mọi thống kê/danh sách công khai.
- **BR-004 (Zero Mock Data):**
  - Mọi điểm trung bình, điểm tiêu chí, phân bổ sao và số lượt đánh giá trên `/hotels`, `/hotels/:id` và `/manager/reviews` đều truy vấn trực tiếp từ `AppReviews`.
- **BR-005 (Thông Báo Non-Blocking):**
  - Sự cố phát thông báo (`RM-022`/`RM-028`) không được làm lỗi giao dịch gửi đánh giá hoặc phản hồi đánh giá.

---

## Clarifications

### Session 2026-12-21

- **Q1 (Thời hạn gửi & Quyền chỉnh sửa):** Khách hàng được gửi đánh giá trong vòng **30 ngày** kể từ thời điểm Check-out (`ActualCheckOutTime ?? CheckOutDate`) và được **chỉnh sửa tối đa 1 lần trong vòng 7 ngày** kể từ lúc gửi (`EditCount == 0 && CreationTime + 7d >= Now`, không cho xóa cứng).
- **Q2 (Mở rộng schema `AppReviews` — 1 EF Core Migration nhỏ):** Bổ sung các cột `IsAnonymous` (ẩn danh tên hiển thị), `IsHidden`, `HiddenReason`, `HiddenById`, `HiddenAt` (kiểm duyệt Ẩn/Hiện không xóa cứng), và `EditCount` / `LastEditedAt` (kiểm soát sửa 1 lần trong 7 ngày). Không kèm upload ảnh đánh giá trong đợt này.
- **Q3 (Thang điểm hiển thị công khai):** Giữ nguyên thang **5.0** (ví dụ: **`4.8 / 5`** + nhãn *Tuyệt vời / Rất tốt / Tốt / Khá / Trung bình*) — đồng nhất 100% giữa form chấm sao, trang khách hàng (`/hotels`, `/hotels/:id`, `/my-bookings`) và trang Manager (`/manager/reviews`).

---

## 2. Kịch Bản Người Dùng & Kiểm Thử (User Scenarios & Testing)

### User Story 1 — Khách Hàng Gửi Đánh Giá Cho Đơn Đã Hoàn Tất Lưu Trú (Priority: P1)

Khách hàng sau khi Check-out (`Completed`) mở `/my-bookings`, bấm **Viết đánh giá**, chấm điểm 4 tiêu chí (1–5), viết nhận xét và gửi đi.

**Kiểm thử độc lập:** Đăng nhập tài khoản khách có 1 đơn `Completed` và 1 đơn `Confirmed`. Kiểm tra đơn `Confirmed` không có nút viết đánh giá; đơn `Completed` có nút **Viết đánh giá** → chấm 4 tiêu chí `(5, 4, 5, 4)` + nhập nhận xét ≥ 10 ký tự → gửi thành công (`OverallScore = 4.5`) → đơn chuyển sang hiển thị **Đã đánh giá (4.5)**, thử gọi API gửi lần 2 cho cùng `BookingId` bị từ chối.

**Kịch bản chấp nhận:**
1. **Given** khách hàng có đơn `Completed` chưa đánh giá, **When** gửi đánh giá hợp lệ, **Then** tạo bản ghi `Review` với `OverallScore` tính tại Backend, hiển thị trạng thái đã đánh giá trên `/my-bookings` và gửi thông báo cho `HotelManager`.
2. **Given** đơn ở trạng thái `Confirmed` / `CheckedIn` / `Cancelled` hoặc thuộc khách hàng khác, **When** gọi `POST /api/app/customer/reviews`, **Then** Backend từ chối với lỗi nghiệp vụ / `403`.
3. **Given** đơn `Completed` đã có đánh giá, **When** gọi `POST /api/app/customer/reviews` lần nữa, **Then** Backend từ chối (mỗi đơn tối đa 1 đánh giá).

---

### User Story 2 — Xem Đánh Giá Thực Tế Trên `/hotels/:id` & `/hotels` (Priority: P1)

Khách truy cập (kể cả chưa đăng nhập) xem điểm đánh giá trung bình, điểm 4 tiêu chí, phân bổ sao, danh sách đánh giá có lọc/sắp xếp/phân trang và phản hồi từ khách sạn trên `/hotels/:id`, đồng thời thấy điểm trung bình thật trên thẻ khách sạn tại `/hotels`.

**Kiểm thử độc lập:** Sau khi có 2 đánh giá cho khách sạn A (4.5 và 3.5), mở `/hotels/:id` → thấy điểm trung bình thật `4.0`, tổng `2 đánh giá`, 4 thanh tiêu chí đúng trung bình, phân bổ sao khớp, lọc theo mức sao & sắp xếp theo điểm cao/thấp hoạt động đúng; mở `/hotels` → thẻ khách sạn A hiển thị `4.0 (2 đánh giá)`.

**Kịch bản chấp nhận:**
1. **Given** khách sạn có các đánh giá hợp lệ, **When** khách vãng lai mở `/hotels/:id`, **Then** hiển thị đúng điểm tổng, 4 tiêu chí, phân bổ sao, danh sách đánh giá phân trang kèm phản hồi chính thức từ khách sạn.
2. **Given** khách sạn có 1 đánh giá bị Manager ẩn kiểm duyệt, **When** truy cập `/hotels/:id` hoặc `/hotels`, **Then** đánh giá bị ẩn không xuất hiện và không tính vào điểm trung bình công khai.

---

### User Story 3 — Hotel Manager Phản Hồi & Kiểm Duyệt Đánh Giá Tại `/manager/reviews` (Priority: P1)

Hotel Manager mở `/manager/reviews` để theo dõi điểm số cơ sở phụ trách, lọc đánh giá chưa phản hồi, gửi phản hồi chính thức tới khách hàng và ẩn/hiện các đánh giá vi phạm quy định.

**Kiểm thử độc lập:** Đăng nhập `HotelManager` cơ sở A → mở `/manager/reviews` → thấy thống kê thật, lọc *Chưa phản hồi* → viết phản hồi chính thức → phản hồi xuất hiện trên `/hotels/:id` và `/my-bookings`, đồng thời khách hàng nhận thông báo In-App (`RM-022`). Bấm *Ẩn đánh giá* kèm lý do → đánh giá chuyển trạng thái Đã ẩn và biến mất khỏi trang công khai.

**Kịch bản chấp nhận:**
1. **Given** Hotel Manager phụ trách cơ sở A, **When** phản hồi đánh giá của cơ sở A, **Then** lưu `OfficialReply` + `RepliedById` + `RepliedAt` và gửi thông báo In-App tới khách hàng.
2. **Given** Hotel Manager cố phản hồi/ẩn đánh giá của cơ sở B không được phân công, **When** gọi API, **Then** bị chặn (`CrossHotelOperationForbidden` / `403`).

---

## 3. Yêu Cầu Chức Năng (Functional Requirements)

- **FR-001 (Customer Review API):** `POST /api/app/customer/reviews` (kiểm tra trong vòng 30 ngày sau Check-out), `GET /api/app/customer/reviews/my` (và gắn `HasReviewed` / `CanReview` / `Review` vào `CustomerBookingDto` trên `/my-bookings`), và `PUT /api/app/customer/reviews/{id}` (cho sửa tối đa 1 lần trong 7 ngày, `Q1`).
- **FR-002 (Public Hotel Reviews API):** `GET /api/app/public/hotels/{hotelId}/reviews` (`[AllowAnonymous]`) trả về `PublicHotelReviewSummaryDto` (thang `5.0`, `Q3`) + `PagedResultDto<PublicHotelReviewItemDto>` có lọc mức sao & sắp xếp, loại trừ `!IsHidden`; đồng bộ điểm trung bình/số lượt thật vào `PublicHotelAppService` (`GetListAsync`, `GetFeaturedAsync`, `GetDetailAsync`).
- **FR-003 (Manager Feedback Upgrade):** Nâng cấp `ManagerFeedbackAppService` & `ManagerFeedbackController`: thống kê tổng quan, lọc trạng thái phản hồi & hiển thị, phát `CustomerNotification` khi phản hồi, và API `POST /api/app/manager/feedback/reviews/{reviewId}/visibility` để Ẩn/Hiện kiểm duyệt kèm lý do (`Q2`).
- **FR-004 (Customer UI — `/my-bookings` & `/hotels/:id`):** Modal viết/xem đánh giá 4 tiêu chí trên `/my-bookings`; khu vực Đánh giá đầy đủ trên `/hotels/:id` (tổng quan, 4 tiêu chí, phân bổ sao, bộ lọc/sắp xếp, phân trang, phản hồi khách sạn).
- **FR-005 (Manager UI — `/manager/reviews`):** Nâng cấp `ReviewListComponent` chuẩn Concept Đen/Cyan (`#000000` / `#00FFFF`), 0 native `<select>`, thẻ thống kê thật, lọc, phản hồi và kiểm duyệt ẩn/hiện.
- **FR-006 (Notifications & i18n):** Phát thông báo 2 chiều (`RM-022` & `RM-028`) và đồng bộ 100% song ngữ VI/EN (`vi.json`, `en.json`, `sync:i18n`).

---

## 4. Điểm Cần Làm Rõ (Open Questions)

*Tất cả 3 câu hỏi làm rõ đã được chốt trong mục **Clarifications (Session 2026-12-21)** — sẵn sàng chuyển sang `/speckit.plan RM-033`.*

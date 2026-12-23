# Kế Hoạch Triển Khai Kỹ Thuật: Chức Năng Đánh Giá Khách Hàng (RM-033)

**Nhánh / Thư mục:** `033-customer-reviews-ratings`  
**Ngày tạo:** 2026-12-21  
**Spec:** [spec.md](./spec.md)  
**Trạng thái:** Ready for Tasks (`/speckit.tasks RM-033`)  
**Database Migrations:** **1** (`Extend_Review_Moderation_And_Edit_Fields` — bổ sung 7 cột nhỏ trên bảng `AppReviews` theo `Q1`/`Q2`)

---

## 1. Kiến Trúc & Quyết Định Kỹ Thuật

### 1.1. Áp Dụng Đúng 3 Quyết Định Clarify (`Session 2026-12-21`)
- **Q1 (Thời hạn & Chỉnh sửa):**
  - Chỉ cho phép tạo đánh giá khi `booking.GuestId == CurrentUser.GetId()`, `booking.BookingStatus == BookingStatus.Completed`, chưa có đánh giá hoạt động cho `booking.Id`, và thời gian kể từ Check-out (`booking.ActualCheckOutTime ?? booking.CheckOutDate`) ≤ **30 ngày** (`ReviewSubmissionWindowDays = 30`).
  - Cho phép khách hàng chính chủ chỉnh sửa đánh giá tối đa **1 lần** trong vòng **7 ngày** kể từ `review.CreationTime` (`EditCount == 0 && Clock.Now <= review.CreationTime.AddDays(7)`), không hỗ trợ xóa cứng.
- **Q2 (Mở rộng `Review` / `AppReviews` — 1 Migration nhỏ):**
  - Thêm 7 cột: `IsAnonymous` (`bool`), `IsHidden` (`bool`), `HiddenReason` (`string?`, max 500), `HiddenById` (`Guid?`), `HiddenAt` (`DateTime?`), `EditCount` (`int`), `LastEditedAt` (`DateTime?`) + index `IX_AppReviews_Hotel_Visible_Created (HotelId, IsHidden, CreationTime)`.
  - Không làm upload ảnh đánh giá trong đợt này.
- **Q3 (Thang điểm công khai `5.0`):**
  - Giữ nguyên thang **1.0–5.0** (`OverallScore = Math.Round((Cleanliness + Staff + Amenities + Location) / 4.0, 1)`), hiển thị dạng `4.8 / 5` kèm nhãn xếp loại (*Tuyệt vời* ≥ 4.5, *Rất tốt* ≥ 4.0, *Tốt* ≥ 3.5, *Khá* ≥ 3.0, *Trung bình* < 3.0).

### 1.2. Domain Service & Quy Tắc Nghiệp Vụ
- Tạo `ReviewDomainService` (`BookingHotel.Domain/Reviews/ReviewDomainService.cs`):
  - `ValidateScores(cleanliness, staff, amenities, location)` — bắt buộc `[1, 5]`.
  - `ValidateComment(comment)` — trim, tối thiểu `10` ký tự, tối đa `4000` ký tự.
  - `ValidateCanSubmitForBooking(booking, currentUserId, now, alreadyReviewed)` — kiểm tra chính chủ (Zero IDOR), `BookingStatus.Completed`, cửa sổ **30 ngày**, chưa đánh giá.
  - `ValidateCanEdit(review, currentUserId, now)` — chính chủ, `EditCount == 0`, trong vòng **7 ngày**, chưa bị ẩn kiểm duyệt.
  - `ComputeOverallScore(c, s, a, l)` — công thức duy nhất Backend-Authoritative.
  - `BuildHotelSummary(visibleReviews)` — tính điểm trung bình tổng, 4 tiêu chí và phân bổ 5★..1★ (làm tròn bucket `Math.Clamp((int)Math.Round(OverallScore, MidpointRounding.AwayFromZero), 1, 5)`).

### 1.3. Luồng Dữ Liệu & Thông Báo 2 Chiều
- **Customer → Backend (`CustomerReviewAppService`):**
  - Sử dụng `DataFilter.Disable<IMultiTenant>()` để đọc `Booking` của khách hàng Host ở bất kỳ Tenant nào, gán đúng `TenantId = booking.TenantId` khi tạo `Review` để `ManagerFeedbackAppService` (theo Tenant) nhìn thấy ngay!
  - Sau khi tạo thành công, phát thông báo non-blocking (`IStaffNotificationPublisher`, `StaffNotificationEventType.CustomerReviewSubmitted = 205`) tới `HotelManager` (`ActionUrl = "/manager/reviews"`).
- **Public Read (`PublicHotelReviewAppService` + `PublicHotelAppService`):**
  - `[AllowAnonymous]`, `DataFilter.Disable<IMultiTenant>()`, luôn lọc `!r.IsHidden` (và `Hotel.Status == HotelStatus.Operating`).
  - Trả về tên hiển thị: nếu `IsAnonymous` → null/cờ `isAnonymous = true` để UI hiển thị khóa song ngữ *"Khách đã lưu trú ẩn danh"*; nếu không ẩn danh → tên khách từ `Booking.GuestFullName` + avatar (nếu khách có avatar) + tên hạng phòng & tháng/năm lưu trú.
- **Manager (`ManagerFeedbackAppService` nâng cấp):**
  - Bổ sung `SetReviewVisibilityAsync(reviewId, SetReviewVisibilityDto)` (yêu cầu quyền `BookingHotelPermissions.Reviews.Reply` hoặc `.ManageComplaints`, kiểm tra `CheckHotelManagerAccessAsync(hotelId)`, bắt buộc lý do ≥ 5 ký tự khi ẩn).
  - Trong `ReplyToReviewAsync`: phát thông báo In-App non-blocking (`ICustomerNotificationPublisher`, `CustomerNotificationEventType.ReviewRepliedByHotel = 501`) tới `review.GuestId` (deep-link `/my-bookings?bookingId=...`).

---

## 2. Cấu Trúc Tệp Triển Khai

### 2.1. Backend (`BookingHotel/`)
| Layer | Tệp | Vai trò |
| --- | --- | --- |
| `Domain.Shared` | `Notifications/CustomerNotificationEventType.cs`, `Notifications/StaffNotificationEnums.cs`, `Reviews/ReviewEnums.cs` | Thêm `ReviewRepliedByHotel = 501`, `CustomerReviewSubmitted = 205`, `PublicReviewSortBy` |
| `Domain.Shared` | `Localization/BookingHotel/vi.json`, `en.json` | Khóa `Reviews:*` & khóa thông báo song ngữ VI/EN |
| `Domain` | `Reviews/Review.cs`, `Reviews/ReviewDomainService.cs`, `Notifications/CustomerNotificationDomainService.cs` | Mở rộng 7 cột & phương thức domain trên `Review`, tạo `ReviewDomainService`, map thông báo `ReviewRepliedByHotel` |
| `EntityFrameworkCore` | `BookingHotelDbContext.cs` + Migration `Extend_Review_Moderation_And_Edit_Fields` | Map 7 cột mới + index `IX_AppReviews_Hotel_Visible_Created` |
| `Application.Contracts` | `Reviews/ReviewDtos.cs`, `Reviews/ICustomerReviewAppService.cs`, `Reviews/IPublicHotelReviewAppService.cs`, `Manager/Feedback/ManagerFeedbackDtos.cs`, `Manager/Feedback/IManagerFeedbackAppService.cs` | Contract đầy đủ cho Customer, Public và Manager |
| `Application` | `Reviews/CustomerReviewAppService.cs`, `Reviews/PublicHotelReviewAppService.cs`, `Manager/Feedback/ManagerFeedbackAppService.cs`, `PublicHotels/PublicHotelAppService.cs` | Nghiệp vụ gửi/sửa đánh giá, truy vấn công khai, nâng cấp Manager phản hồi + kiểm duyệt + thông báo, nối điểm thật vào danh sách KS |
| `HttpApi` | `Controllers/Reviews/CustomerReviewController.cs`, `Controllers/Reviews/PublicHotelReviewController.cs`, `Controllers/Manager/ManagerFeedbackController.cs` | REST endpoints Customer, Public và Manager |
| `EntityFrameworkCore.Tests` | `test/BookingHotel.EntityFrameworkCore.Tests/Reviews/ReviewAppServiceTests.cs` | Integration tests: gửi đánh giá (chỉ `Completed`, 1 lần/booking, cửa sổ 30 ngày, Zero IDOR), sửa 1 lần trong 7 ngày, hiển thị công khai lọc `!IsHidden`, Manager phản hồi & ẩn/hiện |

### 2.2. Frontend (`BookingHotel/angular/src/app/`)
| Tệp | Vai trò |
| --- | --- |
| `public/services/review.service.ts` | REST client cho `/api/app/customer/reviews` & `/api/app/public/hotels/{hotelId}/reviews` |
| `public/booking/my-bookings/my-bookings.component.ts` / `.html` / `.scss` | Nút **Viết đánh giá** / **Xem & Sửa đánh giá** trên đơn `Completed`, modal `<bh-modal>` chấm 4 tiêu chí 1–5 sao + nhận xét + tùy chọn ẩn danh + xem phản hồi khách sạn |
| `public/hotels/hotel-detail/hotel-detail.component.ts` / `.html` / `.scss` | Khu vực **Đánh giá của khách hàng** (thẻ điểm thang 5.0, 4 thanh tiêu chí, phân bổ 5★..1★ bấm lọc, `<bh-searchable-select>` sắp xếp, phân trang, phản hồi chính thức từ khách sạn) |
| `admin/services/manager/manager-feedback.service.ts` | Bổ sung `setReviewVisibility`, cập nhật `ReviewDto` (thêm `isHidden`, `hiddenReason`, `isAnonymous`, `editCount`) |
| `admin/manager/feedback/review-list/review-list.component.ts` / `.html` / `.scss` | Nâng cấp giao diện chuẩn Concept Đen/Cyan, 0 native `<select>`, 4 KPI thật, lọc trạng thái phản hồi & hiển thị, modal phản hồi & modal Ẩn/Hiện kiểm duyệt kèm lý do |
| `shared/localization/fallback-localizations.ts` | Chạy `npm run sync:i18n` |

---

## 3. Kiểm Tra Hiến Pháp Dự Án

- [x] **Verified Stay Only & Zero IDOR:** Chỉ khách chính chủ của đơn `Completed` mới gửi/sửa đánh giá; Manager cô lập theo `UserHotelAssignment`.
- [x] **Zero Mock Data:** Điểm tổng, 4 tiêu chí, phân bổ sao, thống kê Manager 100% truy vấn thật từ `AppReviews`.
- [x] **Zero Native Controls:** Dùng `<bh-searchable-select>`, `<bh-modal>`, không dùng `<select>` thuần.
- [x] **Theme nhất quán:** Khách hàng Đỏ sẫm `#990000` / Đen `#000000`; Manager Đen `#000000` / Cyan `#00FFFF`.
- [x] **Song ngữ VI/EN:** Đồng bộ 100% qua `vi.json`, `en.json` và `npm run sync:i18n`.

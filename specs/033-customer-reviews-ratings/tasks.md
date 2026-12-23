# Danh Sách Công Việc (Tasks): Chức Năng Đánh Giá Khách Hàng (RM-033)

**Feature:** `033-customer-reviews-ratings`  
**Plan:** [plan.md](./plan.md) | **Spec:** [spec.md](./spec.md) | **Contracts:** [reviews-api.md](./contracts/reviews-api.md)  
**Database Migrations:** **1 (`Extend_Review_Moderation_And_Edit_Fields`)**

---

## Phase 1 — Domain, EF Core Migration, Contracts & Localization

- [x] **T001** [P] Cập nhật `BookingHotel/src/BookingHotel.Domain/Reviews/Review.cs` (thêm 7 cột `IsAnonymous`, `IsHidden`, `HiddenReason`, `HiddenById`, `HiddenAt`, `EditCount`, `LastEditedAt` + phương thức `UpdateReview`, `Hide`, `Unhide`), tạo `BookingHotel/src/BookingHotel.Domain/Reviews/ReviewDomainService.cs`, cấu hình mapping & index `IX_AppReviews_Hotel_Visible_Created` trong `BookingHotelDbContext.cs`, tạo EF Core Migration `Extend_Review_Moderation_And_Edit_Fields` và chạy `DbMigrator`.
- [x] **T002** [P] Bổ sung `ReviewEnums.cs` (`PublicReviewSortBy`), `CustomerNotificationEventType.ReviewRepliedByHotel = 501` (map trong `CustomerNotificationDomainService.cs`), `StaffNotificationEventType.CustomerReviewSubmitted = 205`; tạo `ReviewDtos.cs`, `ICustomerReviewAppService.cs`, `IPublicHotelReviewAppService.cs`, mở rộng `ManagerFeedbackDtos.cs` (`IsAnonymous`, `IsHidden`, `HiddenReason`, `HiddenAt`, `EditCount`, `LastEditedAt`, `SetReviewVisibilityDto`) và `IManagerFeedbackAppService.cs`.
- [x] **T003** [P] Bổ sung toàn bộ khóa `Reviews:*` & khóa thông báo (`CustomerNotif:ReviewReplied*`, `StaffNotif:CustomerReviewSubmitted*`) song ngữ VI/EN vào `vi.json`, `en.json` và chạy `npm run sync:i18n`.

---

## Phase 2 — Backend Application & HttpApi

- [x] **T004** Triển khai `BookingHotel/src/BookingHotel.Application/Reviews/CustomerReviewAppService.cs` (`[Authorize]`, `[RemoteService(IsEnabled = false)]`, Zero IDOR theo `CurrentUser.GetId()`, dùng `DataFilter.Disable<IMultiTenant>()` để đọc booking khách hàng & gán đúng `TenantId = booking.TenantId`):
  - `GetMyReviewsAsync`: trả danh sách đánh giá chính chủ kèm `CanEdit` (`EditCount == 0 && !IsHidden && CreationTime + 7d >= Now`) và `OfficialReply`.
  - `CreateAsync`: kiểm tra chính chủ, `BookingStatus.Completed`, cửa sổ **30 ngày** từ `ActualCheckOutTime ?? CheckOutDate`, chống trùng `BookingId`, validate 4 tiêu chí `1..5` & `Comment` `10..4000`, tính `OverallScore` tại Backend, phát `StaffNotification` (`CustomerReviewSubmitted`) non-blocking tới `HotelManager`.
  - `UpdateAsync`: kiểm tra chính chủ, `EditCount == 0`, ≤ 7 ngày, `!IsHidden`, tính lại `OverallScore`, tăng `EditCount` & ghi `LastEditedAt`.
- [x] **T005** Triển khai `BookingHotel/src/BookingHotel.Application/Reviews/PublicHotelReviewAppService.cs` (`[AllowAnonymous]`, `[RemoteService(IsEnabled = false)]`):
  - `GetHotelReviewsAsync`: lọc `!r.IsHidden`, trả `PublicHotelReviewSummaryDto` (điểm tổng thang `5.0`, 4 tiêu chí trung bình, phân bổ `5★..1★`, tổng số lượt) + `Items` phân trang có lọc `ratingBucket` & sắp xếp `Newest`/`HighestScore`/`LowestScore`, ẩn tên khi `IsAnonymous`, đính kèm hạng phòng, tháng/năm lưu trú & `OfficialReply`.
- [x] **T006** Nâng cấp `ManagerFeedbackAppService.cs` (bổ sung `SetReviewVisibilityAsync` kiểm duyệt Ẩn/Hiện kèm lý do ≥ 5 ký tự, mở rộng `GetReviewsAsync` trả các trường kiểm duyệt/ẩn danh và hỗ trợ lọc, phát `CustomerNotification` non-blocking trong `ReplyToReviewAsync`), và tạo/cập nhật 3 Controllers: `CustomerReviewController.cs`, `PublicHotelReviewController.cs`, `ManagerFeedbackController.cs`.

---

## Phase 3 — Frontend Angular (`/my-bookings`, `/hotels/:id`, `/manager/reviews`)

- [x] **T007** [P] Tạo `BookingHotel/angular/src/app/public/services/review.service.ts` (REST client cho `/api/app/customer/reviews` & `/api/app/public/hotels/{hotelId}/reviews`) và cập nhật `BookingHotel/angular/src/app/admin/services/manager/manager-feedback.service.ts` (`setReviewVisibility` + các trường mới trên `ReviewDto`).
- [x] **T008** Tích hợp gửi/xem/sửa đánh giá trên `/my-bookings` (`my-bookings.component.ts` / `.html` / `.scss`):
  - Tải `reviewService.getMyReviews()` ánh xạ theo `bookingId`.
  - Trên đơn `Completed`: hiển thị nút **Viết đánh giá** (nếu trong hạn 30 ngày & chưa đánh giá), hoặc tóm tắt điểm + nút **Xem đánh giá** / **Sửa đánh giá** (khi `canEdit == true`) kèm hiển thị phản hồi từ khách sạn.
  - Modal `<bh-modal>` chấm sao tương tác 1–5 cho 4 tiêu chí, hiển thị điểm tổng thang `5.0` trực tiếp, ô nhận xét (10–4.000 ký tự) và checkbox **Ẩn danh tên hiển thị**.
- [x] **T009** Bổ sung khu vực **Đánh giá của khách hàng** trên `/hotels/:id` (`hotel-detail.component.ts` / `.html` / `.scss`):
  - Thẻ tổng quan điểm thang `5.0` + nhãn xếp loại + tổng số lượt, 4 thanh tiến trình tiêu chí, phân bổ `5★..1★` bấm để lọc, `<bh-searchable-select>` sắp xếp (0 native `<select>`), phân trang danh sách đánh giá kèm phản hồi chính thức khách sạn, và trạng thái trung thực *"Chưa có đánh giá"* khi `totalCount === 0`.
- [x] **T010** Nâng cấp `/manager/reviews` (`review-list.component.ts` / `.html` / `.scss`) chuẩn Concept Đen `#000000` / Cyan `#00FFFF`, 0 native `<select>`:
  - 4 thẻ thống kê thật (Điểm trung bình, Tổng đánh giá, Chưa phản hồi, Đang ẩn), lọc theo điểm / trạng thái phản hồi / trạng thái hiển thị + tìm kiếm nhanh, modal Phản hồi chính thức và modal Kiểm duyệt Ẩn/Hiện kèm lý do bắt buộc.

---

## Phase 4 — Kiểm Thử & Nghiệm Thu

- [x] **T011** Viết `BookingHotel/test/BookingHotel.EntityFrameworkCore.Tests/Reviews/ReviewAppServiceTests.cs` kiểm chứng:
  - `CustomerReviewAppService`: chỉ `Completed` chính chủ trong 30 ngày mới tạo được; chống gửi trùng `BookingId`; tính đúng `OverallScore`; sửa thành công 1 lần trong 7 ngày và chặn sửa lần 2.
  - `PublicHotelReviewAppService`: tính đúng trung bình tổng, 4 tiêu chí, phân bổ sao, ẩn tên khi `IsAnonymous`, và loại trừ hoàn toàn đánh giá `IsHidden == true`.
  - `ManagerFeedbackAppService`: phản hồi & ẩn/hiện kiểm duyệt (bắt buộc lý do khi ẩn), chặn truy cập chéo cơ sở.
- [x] **T012** Kiểm chứng tuần tự (`npx ngc -p tsconfig.app.json --noEmit` → `dotnet build` → `ReviewAppServiceTests` PASS 100%), đánh dấu `[x]` toàn bộ task trong `tasks.md`, cập nhật `spec.md` → `Implemented` và `RM-033` → `xong` trong `docs/roadmap.md`.

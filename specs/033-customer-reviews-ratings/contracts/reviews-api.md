# Hợp Đồng API: Customer Reviews & Manager Feedback (`RM-033`)

---

## 1. API Khách Hàng (`CustomerReviewController`)

**Base Route:** `/api/app/customer/reviews`  
**Authorization:** `[Authorize]` — danh tính luôn lấy từ `CurrentUser.GetId()` (Zero IDOR).

| Method | Endpoint | Mô tả |
| --- | --- | --- |
| `GET` | `/api/app/customer/reviews/my` | Lấy danh sách đánh giá đã gửi của `CurrentUser` (kèm cờ `canEdit`, phản hồi khách sạn) để `/my-bookings` ánh xạ theo `BookingId` |
| `POST` | `/api/app/customer/reviews` | Tạo đánh giá mới cho `BookingId` (`Completed`, chính chủ, ≤ 30 ngày từ Check-out, 1 lần/booking, 4 tiêu chí 1–5, `Comment` 10–4000 ký tự, `IsAnonymous`), tự tính `OverallScore` và phát `StaffNotification` tới `HotelManager` |
| `PUT` | `/api/app/customer/reviews/{id:guid}` | Chỉnh sửa đánh giá chính chủ (tối đa **1 lần** trong vòng **7 ngày** kể từ lúc gửi, `EditCount == 0`, chưa bị ẩn), tính lại `OverallScore` |

---

## 2. API Công Khai (`PublicHotelReviewController`)

**Base Route:** `/api/app/public/hotels/{hotelId:guid}/reviews`  
**Authorization:** `[AllowAnonymous]`

| Method | Endpoint | Mô tả |
| --- | --- | --- |
| `GET` | `/api/app/public/hotels/{hotelId:guid}/reviews` | Query: `ratingBucket` (`1..5`), `sortBy` (`0=Newest`, `1=HighestScore`, `2=LowestScore`), `skipCount`, `maxResultCount`. Trả về `PublicHotelReviewsResultDto` gồm `Summary` (điểm tổng thang `5.0`, tổng số lượt, 4 điểm tiêu chí trung bình, phân bổ `5★..1★`) + `Items` (chỉ gồm `!IsHidden`, ẩn tên nếu `IsAnonymous`, kèm hạng phòng, tháng/năm lưu trú và `OfficialReply`). |

---

## 3. API Nâng Cấp Phía Hotel Manager (`ManagerFeedbackController`)

**Base Route:** `/api/app/manager/feedback`  
**Authorization:** `[Authorize(BookingHotelPermissions.Reviews.Default)]` + `CheckHotelManagerAccessAsync(hotelId)`

| Method | Endpoint | Mô tả |
| --- | --- | --- |
| `GET` | `/api/app/manager/feedback/reviews` | Mở rộng trả thêm `IsAnonymous`, `IsHidden`, `HiddenReason`, `HiddenAt`, `EditCount`, `LastEditedAt` (tương thích ngược query `hotelId`, `minScore`, bổ sung tùy chọn `replyStatus`, `visibility`) |
| `POST` | `/api/app/manager/feedback/reviews/{reviewId:guid}/reply` | Lưu `OfficialReply` + phát `CustomerNotification` (`ReviewRepliedByHotel`) tới khách hàng |
| `POST` | `/api/app/manager/feedback/reviews/{reviewId:guid}/visibility` | Body: `{ hotelId, isHidden, reason? }` — Ẩn/Hiện kiểm duyệt (bắt buộc lý do ≥ 5 ký tự khi `isHidden = true`), không xóa cứng |

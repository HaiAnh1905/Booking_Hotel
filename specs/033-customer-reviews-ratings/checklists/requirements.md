# Specification Quality Checklist: Chức Năng Đánh Giá Khách Hàng (RM-033)

**Purpose**: Validate specification completeness before `/speckit.clarify RM-033` & `/speckit.plan RM-033`  
**Created**: 2026-12-21  
**Feature**: [spec.md](../spec.md)

## Content Quality

- [x] Đối chiếu đầy đủ hạ tầng có sẵn trong mã nguồn (`BookingHotel.Reviews.Review` / `AppReviews` với 4 tiêu chí 1–5 & unique index `BookingId`, `BookingHotelPermissions.Reviews.*`, `ManagerFeedbackAppService`, `ReviewListComponent`).
- [x] Khép kín đủ 3 luồng: Khách hàng (`/my-bookings`), Công khai (`/hotels/:id` & đồng bộ `/hotels` `RM-036`), và Hotel Manager (`/manager/reviews`).
- [x] Tuân thủ Hiến pháp dự án: Verified Stay Only (`Completed`), Zero IDOR, Zero Mock Data, Backend-Authoritative (`OverallScore`), Zero native `<select>`, song ngữ VI/EN.

## Requirement Completeness

- [x] 3 câu hỏi làm rõ trọng tâm (thời hạn & quyền sửa đánh giá, phạm vi mở rộng schema `AppReviews`, thang điểm 5.0 vs 10.0) đã được nêu rõ trong Mục 4.
- [x] Đầy đủ Business Rules (`BR-001`–`BR-005`), User Stories (`US1`–`US3`) với tiêu chí kiểm thử độc lập, và Functional Requirements (`FR-001`–`FR-006`).

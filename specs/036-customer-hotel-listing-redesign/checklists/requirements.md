# Specification Quality Checklist: Thiết Kế Lại Trang Danh Sách Khách Sạn Khách Hàng (RM-036)

**Purpose**: Validate specification completeness before `/speckit.clarify RM-036` & `/speckit.plan RM-036`  
**Created**: 2026-12-21  
**Feature**: [spec.md](../spec.md)

## Content Quality

- [x] Bao phủ đầy đủ toàn bộ 3 nhóm yêu cầu từ người dùng: 3 mục sửa ngay (định dạng ngày gọn, sửa sticky che tiêu đề, minh bạch giá/tổng tiền/thuế phí), 4 mục cải thiện UX (phân biệt sao & đánh giá, rút gọn tên thành phố, thu gọn 3–4 tiện ích + `+N khác`, tóm tắt hạng phòng kèm giường), và 7 tính năng bổ sung (sắp xếp, wishlist, bản đồ, lọc tiện ích & chính sách).
- [x] Đối chiếu chính xác với mã nguồn hiện có (`Hotel.cs` chưa có `Latitude`/`Longitude`, `Room.BedType` có sẵn, `RatePlan` đã có `IsRefundable`/`IncludesBreakfast`/`PaymentPolicy`, `RM-033` đánh giá chưa triển khai).
- [x] Tuân thủ Hiến pháp dự án: nhận diện thương hiệu Booking Hotel (`#990000` / `#000000` / `#FFFFFF`), Zero Mock Data (không sinh điểm đánh giá giả / % giảm giá giả / số km giả), Zero native `<select>` / `<input type="date">`, song ngữ VI/EN.

## Requirement Completeness

- [x] 3 câu hỏi làm rõ trọng tâm (cơ chế lưu Wishlist, bản đồ & tọa độ/khoảng cách, hiển thị đánh giá khi chưa có `RM-033`) đã được nêu rõ trong Mục 4.
- [x] Đầy đủ Business Rules (`BR-001`–`BR-005`), User Stories (`US1`–`US3`) với tiêu chí kiểm thử độc lập, và Functional Requirements (`FR-001`–`FR-006`).

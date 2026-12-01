# Danh Sách Kiểm Tra Chất Lượng Đặc Tả: Gia Hạn Lưu Trú Tại Quầy Lễ Tân (RM-017)

**Mục đích**: Xác thực tính đầy đủ và chất lượng của tài liệu đặc tả trước khi chuyển sang bước lập kế hoạch (`/speckit.plan RM-017`).  
**Ngày cập nhật**: 2026-11-27  
**Tài liệu đặc tả**: [spec.md](./spec.md)

## Chất Lượng Nội Dung

- [x] Mục tiêu, đối tượng sử dụng và 8 nguyên tắc nghiệp vụ được trình bày rành mạch, nhất quán
- [x] Tập trung rõ ràng vào giá trị người dùng (Receptionist, Hotel Manager, Customer) và tính toàn vẹn dữ liệu
- [x] Đầy đủ 5 User Stories (US1–US5) kèm Acceptance Criteria chi tiết, kiểm thử độc lập được

## Tính Đầy Đủ Của Yêu Cầu

- [x] Không còn thẻ `[NEEDS CLARIFICATION]` — toàn bộ quy tắc nghiệp vụ (BR-001..BR-014) và yêu cầu chức năng (FR-001..FR-020) đã chốt rõ ràng:
  - Quy tắc Rate Plan (`BR-004`): Ưu tiên gói cũ, nếu hết hiệu lực bắt buộc chọn gói thay thế (không tự fallback im lặng).
  - Tách bạch Extend Stay & Payment (`BR-011`): Không tự tạo `PaymentTransaction` khi gia hạn; tính `OutstandingAmount = TotalAmount - TotalPaidAmount` dựa trên giao dịch thành công trừ hoàn tiền.
  - Quyền Check-out còn công nợ (`BR-012` / `FR-014`): Phân quyền `AllowCheckoutWithOutstandingBalance` (không cấp mặc định), bắt buộc ghi lý do & Audit Log.
  - Nhật ký kiểm toán (`FR-020`): Ghi Audit Log cho Preview, xác nhận gia hạn, chọn Rate Plan thay thế và Check-out còn công nợ.
- [x] Đầy đủ 7 tiêu chí thành công đo lường được (`SC-001`..`SC-007`)
- [x] Đầy đủ bảng trường hợp biên (13 kịch bản) và phạm vi loại trừ rõ ràng

## Phiên Làm Rõ Nghiệp Vụ (`/speckit.clarify`)

- [x] **Q1**: Thanh toán bổ sung tại quầy cho phép thu linh hoạt từng phần (`0 < Amount <= OutstandingAmount`, mặc định điền sẵn đủ công nợ)
- [x] **Q2**: Gia hạn bỏ qua CTA nhưng vẫn áp dụng CTD ngày `NewCheckOutDate`; nếu Rate Plan gốc dính CTD / tắt / xóa / thiếu thì bắt buộc chọn Rate Plan thay thế
- [x] **Q3**: Thanh toán trực tuyến trên `/my-bookings` hỗ trợ cả `CheckedIn` và `Completed` (nếu còn `OutstandingAmount > 0`)
- [x] **Q4**: Tính `TotalPaidAmount = SUM(Succeeded) - SUM(Refunded)` thuần từ `AppPaymentTransactions` + migration backfill cho Booking cũ đã `Paid` trước RM-016
- [x] **Q5**: Hiển thị Lịch sử gia hạn trong Drawer chi tiết Booking (Frontdesk & Manager) và hiển thị Audit Log trong Drawer chi tiết Booking của Manager kèm API lọc theo khách sạn

## Sẵn Sàng Chuyển Bước

- [x] Sẵn sàng lập kế hoạch kỹ thuật chi tiết (`/speckit.plan RM-017`)

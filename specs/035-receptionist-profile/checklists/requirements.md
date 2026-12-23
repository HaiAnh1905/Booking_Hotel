# Specification Quality Checklist: Trang Hồ Sơ Cá Nhân Receptionist (RM-035)

**Purpose**: Validate specification completeness before `/speckit.clarify RM-035` & `/speckit.plan RM-035`  
**Created**: 2026-12-18  
**Feature**: [spec.md](../spec.md)

## Content Quality

- [x] Phân định rõ ranh giới giữa `/frontdesk/profile` (hồ sơ cá nhân Receptionist), `/manager/profile` (hồ sơ Hotel Manager `RM-034`) và `/profile` (hồ sơ khách hàng `RM-032`).
- [x] Xác nhận đúng tên component layout thực tế `ReceptionistLayoutComponent` (`angular/src/app/admin/frontdesk/receptionist-layout/`) và route guards (`receptionistGuard`, `firstLoginPasswordChangeGuard`), ghi chú sự khác biệt tên gọi với `docs/roadmap.md`.
- [x] Xác nhận chính xác trường định danh tác nhân cho 3 KPI thật (`StayOperationAuditLog.ActorUserId`, `OperationalApprovalTicket.RequestedByStaffId`, `PaymentTransaction.ProcessedByUserId`).
- [x] Tái sử dụng 100% hạ tầng sẵn có (`IdentityUser.ExtraProperties`, `CustomerAvatarConsts`, `UserHotelAssignment`, `UserRefreshToken`, `UserAgentParser`) — 0 EF Core Migration mới.
- [x] Đảm bảo ràng buộc cơ sở quầy trực cố định 1–1 (không có branch switcher).
- [x] Tuân thủ Hiến pháp dự án: Zero Mock Data, Zero IDOR, Zero native `<select>` / `<input type="date">`, song ngữ VI/EN.

## Requirement Completeness

- [x] 3 câu hỏi làm rõ trọng tâm (Email/SĐT, cooldown 30 ngày, KPI & nút đăng xuất nhanh đổi ca) đã được nêu rõ trong Mục 4.
- [x] Đầy đủ Business Rules (`BR-001`–`BR-005`), User Stories (`US1`–`US3`) với tiêu chí kiểm thử độc lập, và Functional Requirements (`FR-001`–`FR-006`).

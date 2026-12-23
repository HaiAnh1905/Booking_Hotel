# Mô Hình Dữ Liệu: Chức Năng Đánh Giá Khách Hàng (RM-033)

**Feature:** `033-customer-reviews-ratings`  
**Database Migrations:** **1 (`Extend_Review_Moderation_And_Edit_Fields`)**

---

## 1. Bảng `AppReviews` (`BookingHotel.Reviews.Review`)

### Cột đã có sẵn (giữ nguyên 100%)
- `Id` (`Guid`, PK), `TenantId` (`Guid?`, `IMultiTenant`), `HotelId` (`Guid`), `GuestId` (`Guid`), `BookingId` (`Guid`, Unique Filtered Index `[IsDeleted] = 0`)
- `CleanlinessScore` (`int`, 1–5), `StaffScore` (`int`, 1–5), `AmenitiesScore` (`int`, 1–5), `LocationScore` (`int`, 1–5)
- `OverallScore` (`double`, 1.0–5.0, tính tại Backend)
- `Comment` (`string`, max 4000)
- `OfficialReply` (`string?`, max 4000), `RepliedById` (`Guid?`), `RepliedAt` (`DateTime?`)
- Audit `FullAuditedAggregateRoot<Guid>` (`CreationTime`, `IsDeleted`, ...)

### Cột bổ sung mới (`Q1` + `Q2`)
| Cột | Kiểu | Mặc định | Ràng buộc | Mô tả |
| --- | --- | --- | --- | --- |
| `IsAnonymous` | `bool` | `false` | Required | Ẩn tên khách hàng khi hiển thị công khai |
| `IsHidden` | `bool` | `false` | Required | Cờ ẩn kiểm duyệt bởi Hotel Manager (không xóa cứng) |
| `HiddenReason` | `string?` | `null` | MaxLength(500) | Lý do ẩn đánh giá vi phạm |
| `HiddenById` | `Guid?` | `null` | Optional | ID Manager thực hiện ẩn |
| `HiddenAt` | `DateTime?` | `null` | Optional | Thời điểm ẩn |
| `EditCount` | `int` | `0` | Required | Số lần khách đã chỉnh sửa (tối đa `1` trong 7 ngày) |
| `LastEditedAt` | `DateTime?` | `null` | Optional | Thời điểm chỉnh sửa gần nhất |

### Index bổ sung
- `IX_AppReviews_Hotel_Visible_Created` trên `(HotelId, IsHidden, CreationTime)` — tối ưu truy vấn danh sách & tổng hợp điểm công khai.

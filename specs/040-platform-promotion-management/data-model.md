# Mô Hình Dữ Liệu (Data Model): Quản Lý Ưu Đãi Toàn Nền Tảng Từ Admin System (RM-040)

**Feature:** `040-platform-promotion-management` (`RM-040`)  
**Ngày tạo:** 2026-12-22  
**EF Core Migration:** 1 Migration duy nhất — `Add_Platform_Promotions_Table` (bảng Host `AppPlatformPromotions`)

---

## 1. Thực Thể Chính: `PlatformPromotion`

- **Namespace:** `BookingHotel.Promotions`
- **Base Class:** `FullAuditedAggregateRoot<Guid>` (có sẵn `CreationTime`, `CreatorId`, `LastModificationTime`, `LastModifierId`, `IsDeleted`, `DeleterId`, `DeletionTime`, `ConcurrencyStamp`, `ExtraProperties`).
- **Multi-Tenancy:** **KHÔNG** implement `IMultiTenant` — thực thể cấp Host duy nhất, quản trị độc quyền bởi `SystemAdmin`, áp dụng toàn nền tảng (`AllPlatform`, theo `Q2: C`) và tách bạch hoàn toàn với bảng `AppPromotions` cấp cơ sở (`Q3: B`).
- **Bảng CSDL:** `AppPlatformPromotions`

### Danh Sách Trường (Columns & Constraints)

| Thuộc tính | Kiểu C# | Cấu hình EF Core / DB | Ràng buộc nghiệp vụ |
| --- | --- | --- | --- |
| `Id` | `Guid` | PK | Khóa chính ABP `GuidGenerator` |
| `Code` | `string` | `NVARCHAR(32)`, Required | Chuẩn hóa `Trim().ToUpperInvariant()`, khớp `^[A-Z0-9_-]{3,32}$`, duy nhất khi `IsDeleted = 0`; **khóa sửa khi `UsedCount > 0`** |
| `Name` | `string` | `NVARCHAR(150)`, Required | Không rỗng sau `Trim()`, độ dài `1..150` |
| `Description` | `string?` | `NVARCHAR(1000)`, Nullable | Tối đa `1000` ký tự |
| `DiscountType` | `PromotionDiscountType` | `INT`, Required | `Percentage = 1` hoặc `FixedAmount = 2`; **khóa sửa khi `UsedCount > 0`** |
| `DiscountValue` | `decimal` | `DECIMAL(18,2)`, Required | `> 0`; nếu `Percentage` thì `<= 100` |
| `MaxDiscountAmount` | `decimal?` | `DECIMAL(18,2)`, Nullable | Nếu `Percentage` & có giá trị thì `> 0`; tự ép `null` khi `FixedAmount` |
| `StartDate` | `DateTime` | `DATETIME2`, Required | Lưu phần ngày (`DateTimeKind.Unspecified`) |
| `EndDate` | `DateTime` | `DATETIME2`, Required | Bắt buộc `EndDate.Date >= StartDate.Date` |
| `MinOrderAmount` | `decimal?` | `DECIMAL(18,2)`, Nullable | Nếu có giá trị thì `>= 0` |
| `MinNights` | `int?` | `INT`, Nullable | Nếu có giá trị thì trong `[1, 30]` |
| `MaxUsageCount` | `int?` | `INT`, Nullable | `null` = không giới hạn; nếu có giá trị thì `>= 1` và `>= UsedCount` |
| `MaxUsagePerCustomer` | `int?` | `INT`, Nullable | `null` = không giới hạn; nếu có giá trị thì `>= 1` và `<= MaxUsageCount` (nếu có) |
| `UsedCount` | `int` | `INT`, Required, Default `0` | Chỉ đọc từ phía quản trị; tăng/giảm bởi luồng booking tương lai (`RM-041`) |
| `IsActive` | `bool` | `BIT`, Required, Default `true` | Bật/tắt kích hoạt thủ công |

### Chỉ Mục (Indexes)

1. **`UX_AppPlatformPromotions_Code` (Filtered Unique Index):**
   - Columns: `(Code)`
   - Unique: `true`
   - Filter: `[IsDeleted] = 0`
   - Mục đích: Đảm bảo duy nhất tuyệt đối giữa các ưu đãi nền tảng còn hiệu lực/tồn tại và cho phép tái sử dụng mã sau khi xóa mềm.
2. **`IX_AppPlatformPromotions_Active_Dates`:**
   - Columns: `(IsActive, StartDate, EndDate)`
   - Mục đích: Tối ưu truy vấn lọc trạng thái hiện hành và chuẩn bị sẵn cho truy vấn mã khả dụng phía khách hàng (`RM-041`).

---

## 2. Hành Vi Miền (Domain Methods trên `PlatformPromotion`)

- `UpdateDetails(code, name, description, discountType, discountValue, maxDiscountAmount, startDate, endDate, minOrderAmount, minNights, maxUsageCount, maxUsagePerCustomer, isActive)`:
  - Kiểm tra bất biến `UsedCount > 0`: nếu `Code` (so sánh không phân biệt hoa/thường) hoặc `DiscountType` thay đổi → ném `BusinessException("BookingHotel:PromotionImmutableFieldWhenUsed")`.
  - Cập nhật các trường hợp lệ, tự ép `MaxDiscountAmount = null` khi `DiscountType == FixedAmount`.
- `SetActive(bool isActive)`: Đảo/cập nhật cờ kích hoạt.
- `IncrementUsedCount(int delta = 1)` & `DecrementUsedCount(int delta = 1)`: Sẵn sàng cho đợt tích hợp cộng dồn khách hàng (`RM-041`, chặn sàn `>= 0`).
- `EnsureCanDelete()`: Nếu `UsedCount > 0` → ném `BusinessException("BookingHotel:PromotionInUseCannotDelete")`.

---

## 3. Chuyển Đổi Trạng Thái Tính Toán (`PromotionStatus`)

Trạng thái không lưu cột tĩnh mà được `PromotionDomainService.ComputeStatus(PlatformPromotion, platformToday)` tính trực tiếp theo ngày Việt Nam (`UTC+7`):

```text
IsActive == false                                      --> Paused (3)
else if platformToday > EndDate.Date                   --> Expired (4)
else if MaxUsageCount.HasValue && UsedCount >= Max     --> Exhausted (5)
else if platformToday < StartDate.Date                 --> Scheduled (2)
else                                                   --> Active (1)
```

---

## 4. Hằng Số & Quyền Hạn Mới

### Quyền Hạn Host-Only (`BookingHotelPermissions.PlatformPromotions`)
- `BookingHotel.PlatformPromotions` (`Default`, `MultiTenancySides.Host`)
- `BookingHotel.PlatformPromotions.Create` (`MultiTenancySides.Host`)
- `BookingHotel.PlatformPromotions.Edit` (`MultiTenancySides.Host`)
- `BookingHotel.PlatformPromotions.Delete` (`MultiTenancySides.Host`)

### Mã Lỗi Nghiệp Vụ (Tái sử dụng & Bổ sung)
- **Bổ sung mới vào `vi.json` & `en.json` (`F1`, `F2`):**
  - `BookingHotel:HostOnlyAccess` (*"Chức năng này chỉ dành cho Quản trị viên Hệ thống (Host)."* / *"This operation is restricted to System Administrators (Host only)."*)
  - `BookingHotel:PlatformPromotionCodeAlreadyExists` (*"Mã ưu đãi nền tảng \"{Code}\" đã tồn tại. Vui lòng chọn mã khác."* / *"Platform promotion code \"{Code}\" already exists. Please choose another code."*)
- **Tái sử dụng trực tiếp từ `RM-038` (đã có sẵn trong `vi.json` & `en.json`):**
  - `BookingHotel:PromotionCodeInvalid`
  - `BookingHotel:PromotionNameRequired`
  - `BookingHotel:PromotionDiscountValueInvalid`
  - `BookingHotel:PromotionMaxDiscountInvalid`
  - `BookingHotel:PromotionInvalidDateRange`
  - `BookingHotel:PromotionMinOrderInvalid`
  - `BookingHotel:PromotionMinNightsInvalid`
  - `BookingHotel:PromotionMaxUsageBelowUsedCount`
  - `BookingHotel:PromotionPerCustomerUsageInvalid`
  - `BookingHotel:PromotionPerCustomerExceedsTotalUsage`
  - `BookingHotel:PromotionImmutableFieldWhenUsed`
  - `BookingHotel:PromotionInUseCannotDelete`

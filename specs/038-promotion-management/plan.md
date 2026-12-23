# Kế Hoạch Triển Khai Kỹ Thuật: Quản Lý Chương Trình Khuyến Mãi & Mã Giảm Giá — Tạo, Sửa, Xóa Promotion (RM-038)

**Nhánh / Thư mục:** `038-promotion-management`  
**Ngày tạo:** 2026-12-21  
**Spec:** [spec.md](./spec.md)  
**Trạng thái:** Ready for Tasks (`/speckit.tasks RM-038`)  
**Database Migrations:** **1 EF Core Migration** (`Add_Promotions_Table` — tạo bảng `AppPromotions`, áp dụng qua `DbMigrator` trên Host & toàn bộ Tenant)

---

## 1. Kiến Trúc & Quyết Định Kỹ Thuật

### 1.1. Áp Dụng Đúng 3 Quyết Định Clarify (`Session 2026-12-21`)
- **Q1 (Chỉ Quản trị CRUD bên `/manager/promotions`):**
  - Toàn bộ phạm vi `RM-038` nằm trong phân hệ Quản lý cơ sở khách sạn (`/manager/promotions` + `/api/app/manager/promotions`). Không sửa thực thể `Booking` hay trang `/booking` (`RM-015`).
  - Thiết kế thực thể `Promotion` đầy đủ trường (`Code`, `DiscountType`, `DiscountValue`, `MaxDiscountAmount`, `StartDate`, `EndDate`, `MinOrderAmount`, `MinNights`, `MaxUsageCount`, `MaxUsagePerCustomer`, `UsedCount`, `ScopeType`, `TargetIdsJson`, `IsActive`) để item roadmap tiếp theo có thể tích hợp áp mã vào Checkout không cần phá schema.
- **Q2 (Phạm vi theo cơ sở khách sạn `HotelId`):**
  - `Promotion` thuộc phạm vi `HotelId` (kế thừa `FullAuditedAggregateRoot<Guid>`, `IMultiTenant`).
  - `ManagerPromotionAppService` kế thừa `ManagerAppServiceBase` (`HotelScopedAppServiceBase`), bảo vệ bằng `[Authorize(BookingHotelPermissions.Rooms.SetRates)]` (đã cấp sẵn cho `HotelManager` & `TenantAdmin`, chặn `Receptionist` & `Customer`) và kiểm tra `await CheckHotelManagerAccessAsync(hotelId)` trên mọi thao tác (Zero Cross-Hotel IDOR).
  - Không tạo màn hình `/tenant/promotions`; `TenantAdmin` quản lý theo chi nhánh đang chọn qua `PropertyContextService` giống các trang `/manager/*` khác.
- **Q3 (Bảo vệ Promotion đã phát sinh lượt dùng `UsedCount > 0`):**
  - Khi `UsedCount > 0`:
    - **Update:** Khóa cứng `Code` và `DiscountType` — nếu giá trị gửi lên khác giá trị hiện có, Backend ném `BusinessException("BookingHotel:PromotionImmutableFieldWhenUsed")`; UI hiển thị 2 trường này ở trạng thái `disabled` kèm chú thích nhỏ.
    - **Delete:** Backend chặn xóa và ném `BusinessException("BookingHotel:PromotionInUseCannotDelete")`; UI vô hiệu hóa nút Xóa kèm tooltip gợi ý chuyển sang **Tạm ngưng**.
  - Khi `UsedCount == 0`: Cho phép sửa toàn bộ trường (có kiểm tra chống trùng mã) và cho phép **Xóa mềm (`IsDeleted = true`)** qua `FullAuditedAggregateRoot`, giúp giải phóng `Code` cho khuyến mãi mới nhờ filtered unique index `WHERE [IsDeleted] = 0`.

### 1.2. Domain Model & Domain Service (`BookingHotel.Domain.Shared` + `BookingHotel.Domain`)
- **Enums & Constants** (`BookingHotel.Domain.Shared/Promotions/PromotionEnums.cs`):
  - `PromotionDiscountType`: `Percentage = 1`, `FixedAmount = 2`.
  - `PromotionScopeType`: `AllRooms = 1`, `SpecificRoomTypes = 2`, `SpecificRatePlans = 3`.
  - `PromotionStatus` (computed, không lưu cột tĩnh trong DB): `Active = 1`, `Scheduled = 2`, `Paused = 3`, `Expired = 4`, `Exhausted = 5`.
  - `PromotionConsts`: `MaxCodeLength = 32`, `MinCodeLength = 3`, `MaxNameLength = 150`, `MaxDescriptionLength = 1000`, `MaxTargetIdsJsonLength = 4000`, `MaxMinNights = 30`.
- **Entity** (`BookingHotel.Domain/Promotions/Promotion.cs`):
  - Kế thừa `FullAuditedAggregateRoot<Guid>, IMultiTenant`.
  - Lưu `TenantId`, `HotelId`, `Code`, `Name`, `Description`, `DiscountType`, `DiscountValue`, `MaxDiscountAmount`, `StartDate`, `EndDate`, `MinOrderAmount`, `MinNights`, `MaxUsageCount`, `MaxUsagePerCustomer`, `UsedCount`, `ScopeType`, `TargetIdsJson`, `IsActive`.
  - Phương thức domain `UpdateDetails(...)`, `SetActive(bool)`, `EnsureCanDelete()`.
- **Domain Service** (`BookingHotel.Domain/Promotions/PromotionDomainService.cs`):
  - `NormalizeAndValidateCode(string code)`: `Trim().ToUpperInvariant()`, kiểm tra regex `^[A-Z0-9_-]{3,32}$` -> ném `BookingHotel:PromotionCodeInvalid`.
  - `ValidateFinancialAndDateRules(...)`:
    - `Name` không rỗng (`BookingHotel:PromotionNameRequired`).
    - `DiscountValue > 0`; nếu `Percentage` thì `<= 100` (`BookingHotel:PromotionDiscountValueInvalid`).
    - `MaxDiscountAmount`: nếu `FixedAmount` thì ép về `null`; nếu `Percentage` và có nhập thì `> 0` (`BookingHotel:PromotionMaxDiscountInvalid`).
    - `EndDate.Date >= StartDate.Date` (`BookingHotel:PromotionInvalidDateRange`).
    - `MinOrderAmount`: nếu có nhập phải `>= 0` (`BookingHotel:PromotionMinOrderInvalid`).
    - `MinNights`: nếu có nhập phải trong `[1, 30]` (`BookingHotel:PromotionMinNightsInvalid`).
    - `MaxUsageCount`: nếu có nhập phải `>= 1` và `>= currentUsedCount` (`BookingHotel:PromotionMaxUsageBelowUsedCount`).
    - `MaxUsagePerCustomer`: nếu có nhập phải `>= 1`; nếu cả `MaxUsageCount` và `MaxUsagePerCustomer` cùng có giá trị thì `MaxUsagePerCustomer <= MaxUsageCount` (`BookingHotel:PromotionPerCustomerExceedsTotalUsage`).
  - `ComputeStatus(Promotion promotion, DateTime hotelToday)`: tính trạng thái động chuẩn theo thứ tự ưu tiên: `Paused` → `Expired` → `Exhausted` → `Scheduled` → `Active`.

### 1.3. Entity Framework Core & Migration (`BookingHotel.EntityFrameworkCore`)
- Thêm `public DbSet<Promotion> Promotions { get; set; }` vào `BookingHotelDbContext.cs`.
- Cấu hình bảng `AppPromotions`:
  - Độ chính xác thập phân `HasPrecision(18, 2)` cho `DiscountValue`, `MaxDiscountAmount`, `MinOrderAmount`.
  - Khóa ngoại tới `Hotel` (`OnDelete(DeleteBehavior.Restrict)`).
  - **Filtered Unique Index:** `UX_AppPromotions_Hotel_Code` trên `(HotelId, Code)` với `.IsUnique().HasFilter("[IsDeleted] = 0")` — cho phép tái sử dụng mã sau khi bản ghi cũ bị xóa mềm, và cho phép 2 cơ sở khác nhau dùng cùng mã.
  - **Query Index:** `IX_AppPromotions_Tenant_Hotel_Active_Dates` trên `(TenantId, HotelId, IsActive, StartDate, EndDate)`.
- Tạo migration `Add_Promotions_Table` và chạy `DbMigrator` (từ thư mục `src/BookingHotel.DbMigrator`) áp dụng lên Host & tất cả Tenant.

### 1.4. REST API Contract (`BookingHotel.Application.Contracts`, `Application`, `HttpApi`)
Route chuẩn: `/api/app/manager/promotions` (`ManagerPromotionController` ủy quyền tới `IManagerPromotionAppService`):
1. `GET /api/app/manager/promotions` (`GetListAsync([FromQuery] GetManagerPromotionsInput input)`):
   - Trả về `ManagerPromotionListResultDto` gồm:
     - `Summary` (`ManagerPromotionSummaryDto`: `TotalCount`, `ActiveCount`, `ScheduledCount`, `InactiveOrExpiredCount` — tính trên toàn bộ Promotion thuộc `HotelId` không bị phụ thuộc filter tìm kiếm)
     - `Items` (`List<ManagerPromotionDto>` đã lọc theo `Filter`, `Status`, `DiscountType`, phân trang `SkipCount`/`MaxResultCount`, kèm `ComputedStatus`, `TargetIds`, `TargetNames` đã resolve tên thật từ `RoomType`/`RatePlan`, `CanDelete`, `IsCodeAndTypeLocked`)
     - `TotalCount` (tổng số khớp bộ lọc).
2. `GET /api/app/manager/promotions/{id}` (`GetAsync(Guid id)`): Trả chi tiết `ManagerPromotionDto` (có kiểm tra `CheckHotelManagerAccessAsync(entity.HotelId)`).
3. `GET /api/app/manager/promotions/scope-options` (`GetScopeOptionsAsync([FromQuery] Guid hotelId)`):
   - Trả danh sách `RoomType` đang hoạt động của `hotelId` và danh sách `RatePlan` đã liên kết mở bán (`HotelRatePlan`) hoặc thuộc chuỗi để điền vào form chọn phạm vi (Zero Mock Data).
4. `POST /api/app/manager/promotions` (`CreateAsync([FromBody] CreateUpdatePromotionDto input)`): Tạo mới có kiểm tra trùng mã + xác thực phạm vi `RoomType`/`RatePlan` thuộc đúng cơ sở.
5. `PUT /api/app/manager/promotions/{id}` (`UpdateAsync(Guid id, [FromBody] CreateUpdatePromotionDto input)`): Cập nhật có kiểm tra `Q3` (`UsedCount > 0` khóa `Code` & `DiscountType`).
6. `POST /api/app/manager/promotions/{id}/toggle-active` (`ToggleActiveAsync(Guid id)`): Bật/tắt nhanh `IsActive`.
7. `DELETE /api/app/manager/promotions/{id}` (`DeleteAsync(Guid id)`): Chặn nếu `UsedCount > 0`, xóa mềm nếu `UsedCount == 0`.

### 1.5. Frontend Angular (`/manager/promotions`)
- **Service:** `BookingHotel/angular/src/app/admin/services/manager/manager-promotion.service.ts` (sử dụng ABP `RestService` với `{ skipHandleError: true }` trên mutation để hiển thị lỗi `BhToastrService` mượt mà không bị modal ABP đè lên).
- **Route & Sidebar:**
  - `manager.routes.ts`: thêm route `promotions` và alias `manager/promotions`.
  - `hotel-manager-layout.component.ts`: thêm mục menu **Khuyến mãi** (`Menu:ManagerPromotions`, icon `fa-solid fa-percent`) ngay sau `Bảng giá & Giá phòng` (`/manager/rates`).
- **Component:** `BookingHotel/angular/src/app/admin/manager/promotions/promotion-list.component.{ts,html,scss}`:
  - Tự động phản ứng khi Manager đổi cơ sở trên `PropertyContextService` (`effect()`).
  - Giao diện chuẩn *Operational Manager Console* (`#000000` / `#00FFFF` / `#FFFFFF`).
  - 4 thẻ KPI thật + thanh lọc (`keyword`, `<bh-searchable-select>` Trạng thái, `<bh-searchable-select>` Loại giảm giá, nút Xóa lọc, nút **Tạo khuyến mãi**).
  - Bảng danh sách sạch, rõ ràng: Mã code (kèm nút copy nhanh), Tên + mô tả ngắn, Mức giảm + trần tối đa, Thời gian hiệu lực (`dd/MM/yyyy – dd/MM/yyyy`), Phạm vi & điều kiện tóm tắt, Tiến độ lượt dùng (`used / max`), Badge trạng thái 5 màu rõ tương phản, cụm nút hành động (**Sửa**, **Tạm ngưng / Kích hoạt**, **Xóa**).
  - `<bh-modal>` cỡ `lg` Tạo/Sửa Promotion với ReactiveForms, nút **Sinh mã nhanh**, `<bh-searchable-select>` Loại giảm giá & Phạm vi, `<bh-date-input>` Ngày bắt đầu & Ngày kết thúc (**0 native `<select>` / `<input type="date">`**), chip chọn nhiều Hạng phòng / Gói giá, tự động disable `Code` & `DiscountType` khi sửa bản ghi có `UsedCount > 0` (`Q3`).
  - `<bh-modal>` xác nhận Xóa (`confirmVariant: 'danger'`).
  - 100% Song ngữ VI/EN (`vi.json`, `en.json`, `npm run sync:i18n`).

---

## 2. Cấu Trúc Tệp Triển Khai

### 2.1. Backend (`BookingHotel/`)
| Layer | Tệp | Thay đổi |
| --- | --- | --- |
| `Domain.Shared` | `Promotions/PromotionEnums.cs` | Tạo mới enum `PromotionDiscountType`, `PromotionScopeType`, `PromotionStatus`, `PromotionConsts` |
| `Domain.Shared` | `Localization/BookingHotel/vi.json`, `en.json` | Bổ sung `Menu:ManagerPromotions`, `Promotions:*`, và các mã lỗi `BookingHotel:Promotion*` |
| `Domain` | `Promotions/Promotion.cs` | Tạo thực thể `Promotion` (`FullAuditedAggregateRoot<Guid>`, `IMultiTenant`) |
| `Domain` | `Promotions/PromotionDomainService.cs` | Tạo Domain Service kiểm tra mã, giá trị giảm, ngày hiệu lực, hạn mức & tính `PromotionStatus` |
| `EntityFrameworkCore` | `EntityFrameworkCore/BookingHotelDbContext.cs` + `Migrations/*_Add_Promotions_Table.cs` | Thêm `DbSet<Promotion>`, cấu hình bảng `AppPromotions`, filtered unique index `(HotelId, Code)` và chạy `DbMigrator` |
| `Application.Contracts` | `Manager/Promotions/ManagerPromotionDtos.cs`, `IManagerPromotionAppService.cs` | Khai báo DTOs và interface `IManagerPromotionAppService` |
| `Application` | `Manager/Promotions/ManagerPromotionAppService.cs` | Triển khai đầy đủ CRUD, KPI, ScopeOptions, ToggleActive, kiểm tra Cross-Hotel IDOR & `Q3` |
| `HttpApi` | `Controllers/Manager/ManagerPromotionController.cs` | Expose `/api/app/manager/promotions` |
| `EntityFrameworkCore.Tests` | `Manager/ManagerPromotionAppServiceTests.cs` | Integration tests đầy đủ: Create/Update/Toggle/Delete, Duplicate Code, Soft-Delete Code Reuse, `UsedCount > 0` Locks & Delete Block (`Q3`), Cross-Hotel IDOR Block, Status Computation |

### 2.2. Frontend (`BookingHotel/angular/src/app/`)
| Tệp | Thay đổi |
| --- | --- |
| `admin/services/manager/manager-promotion.service.ts` | Tạo mới Angular service & TypeScript models gọi `/api/app/manager/promotions` |
| `admin/manager/promotions/promotion-list.component.{ts,html,scss}` | Tạo mới trang quản lý Promotion CRUD đầy đủ theo Operational Manager Console |
| `admin/manager/manager.routes.ts` | Đăng ký route `promotions` & alias `manager/promotions` |
| `admin/manager/hotel-manager-layout/hotel-manager-layout.component.ts` | Gắn mục **Khuyến mãi** lên Sidebar Manager |
| `shared/localization/fallback-localizations.ts` | Đồng bộ qua `npm run sync:i18n` |

---

## 3. Kiểm Tra Hiến Pháp Dự Án
- [x] **1 EF Core Migration duy nhất** (`Add_Promotions_Table`), không đụng vào `Booking` (`Q1`).
- [x] **Zero Mock Data & Zero Cross-Hotel IDOR:** Mọi thao tác đều qua `CheckHotelManagerAccessAsync(hotelId)` & dữ liệu thật từ DB.
- [x] **Backend-Authoritative:** Mọi quy tắc mã duy nhất, ngày hiệu lực, mức giảm, khóa khi `UsedCount > 0` (`Q3`) thực thi tại Backend.
- [x] **Zero Native Controls:** 100% `<bh-searchable-select>`, `<bh-date-input>`, `<bh-modal>`.
- [x] **Operational Manager Console Theme:** `#000000`, `#00FFFF`, `#FFFFFF`.
- [x] **100% Song ngữ VI/EN:** Không để sót bất kỳ khóa localization nào.

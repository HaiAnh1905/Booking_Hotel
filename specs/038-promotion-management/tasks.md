# Danh Sách Công Việc (Tasks): Quản Lý Chương Trình Khuyến Mãi & Mã Giảm Giá — Tạo, Sửa, Xóa Promotion (RM-038)

**Feature:** `038-promotion-management`  
**Plan:** [plan.md](./plan.md) | **Spec:** [spec.md](./spec.md)  
**Database Migrations:** **1 EF Core Migration** (`Add_Promotions_Table` — bảng `AppPromotions`, áp dụng qua `DbMigrator`)

---

## Phase 1 — Domain, EF Core Migration & Localization

- [x] **T001** [P] Tạo `BookingHotel/src/BookingHotel.Domain.Shared/Promotions/PromotionEnums.cs` định nghĩa `PromotionDiscountType` (`Percentage = 1`, `FixedAmount = 2`), `PromotionScopeType` (`AllRooms = 1`, `SpecificRoomTypes = 2`, `SpecificRatePlans = 3`), `PromotionStatus` (`Active = 1`, `Scheduled = 2`, `Paused = 3`, `Expired = 4`, `Exhausted = 5`) và `PromotionConsts`.
- [x] **T002** [P] Tạo thực thể `BookingHotel/src/BookingHotel.Domain/Promotions/Promotion.cs` (`FullAuditedAggregateRoot<Guid>`, `IMultiTenant`) và `BookingHotel/src/BookingHotel.Domain/Promotions/PromotionDomainService.cs` (chuẩn hóa & kiểm tra regex mã `^[A-Z0-9_-]{3,32}$`, kiểm tra giá trị giảm/trần tối đa/ngày hiệu lực/đơn tối thiểu/số đêm/lượt dùng và tính trạng thái `ComputeStatus`).
- [x] **T003** Cập nhật `BookingHotel/src/BookingHotel.EntityFrameworkCore/EntityFrameworkCore/BookingHotelDbContext.cs` thêm `DbSet<Promotion>` + cấu hình bảng `AppPromotions` (precision `(18,2)`, FK tới `Hotel`, filtered unique index `UX_AppPromotions_Hotel_Code` với `WHERE [IsDeleted] = 0`, index truy vấn), tạo EF Core Migration `Add_Promotions_Table` và chạy `DbMigrator` (từ `src/BookingHotel.DbMigrator`) áp dụng lên Host & toàn bộ Tenant.
- [x] **T004** [P] Bổ sung đầy đủ khóa song ngữ `Menu:ManagerPromotions`, `Promotions:*` (KPI, bộ lọc, bảng, form tạo/sửa, phạm vi áp dụng, trạng thái, modal xóa, nút sinh mã, sao chép mã, chú thích khóa `Q3`, empty state) và toàn bộ mã lỗi `BookingHotel:Promotion*` vào `vi.json`, `en.json`, sau đó chạy `npm run sync:i18n`.

---

## Phase 2 — Backend Application Service & HttpApi Controller

- [x] **T005** Tạo `BookingHotel/src/BookingHotel.Application.Contracts/Manager/Promotions/ManagerPromotionDtos.cs` và `IManagerPromotionAppService.cs` (`GetListAsync`, `GetAsync`, `GetScopeOptionsAsync`, `CreateAsync`, `UpdateAsync`, `ToggleActiveAsync`, `DeleteAsync`).
- [x] **T006** Triển khai `BookingHotel/src/BookingHotel.Application/Manager/Promotions/ManagerPromotionAppService.cs` (kế thừa `ManagerAppServiceBase`, `[Authorize(BookingHotelPermissions.Rooms.SetRates)]`, Zero Cross-Hotel IDOR qua `CheckHotelManagerAccessAsync`, tính trạng thái theo múi giờ cơ sở `Hotel.TimeZoneId`, kiểm tra trùng mã, xác thực `TargetIds` thuộc cơ sở, áp dụng chặt `Q3` khi `UsedCount > 0` khóa `Code`/`DiscountType` và chặn `Delete`) và `BookingHotel/src/BookingHotel.HttpApi/Controllers/Manager/ManagerPromotionController.cs` (`/api/app/manager/promotions`).

---

## Phase 3 — Frontend Service, Navigation & Trang `/manager/promotions`

- [x] **T007** [P] Tạo `BookingHotel/angular/src/app/admin/services/manager/manager-promotion.service.ts` với đầy đủ TypeScript DTOs/enums và các phương thức gọi `/api/app/manager/promotions` (`{ skipHandleError: true }` trên các thao tác ghi để xử lý lỗi gọn qua `BhToastrService`), đồng thời đăng ký route `promotions` & alias `manager/promotions` trong `manager.routes.ts` và gắn mục menu **Khuyến mãi (`Menu:ManagerPromotions`)** vào Sidebar `hotel-manager-layout.component.ts`.
- [x] **T008** Xây dựng `BookingHotel/angular/src/app/admin/manager/promotions/promotion-list.component.ts` / `.html` / `.scss` chuẩn *Operational Manager Console* (`#000000` / `#00FFFF` / `#FFFFFF`), tự động tải lại khi đổi cơ sở trên `PropertyContextService`:
  - 4 thẻ KPI số liệu thật (Tổng khuyến mãi, Đang diễn ra, Sắp diễn ra, Tạm ngưng / Hết hạn).
  - Thanh tìm kiếm + lọc Trạng thái (`<bh-searchable-select>`) + lọc Loại giảm giá (`<bh-searchable-select>`) + nút Xóa lọc + nút **Tạo khuyến mãi**.
  - Bảng danh sách đầy đủ: Mã (kèm nút copy), Tên & mô tả, Mức giảm & trần tối đa, Thời gian hiệu lực, Phạm vi & điều kiện tóm tắt, Lượt dùng (`UsedCount / MaxUsageCount`), Badge 5 trạng thái, cụm thao tác **Sửa**, **Tạm ngưng / Kích hoạt**, **Xóa** (vô hiệu hóa kèm tooltip khi `UsedCount > 0` theo `Q3`), phân trang, loading & empty state.
  - `<bh-modal>` cỡ `lg` Tạo/Sửa Promotion dùng ReactiveForms, nút **Sinh mã nhanh**, `<bh-searchable-select>` Loại giảm & Phạm vi, `<bh-date-input>` Ngày bắt đầu & Ngày kết thúc (**0 native `<select>` / `<input type="date">`**), chọn Hạng phòng/Gói giá thật từ `GetScopeOptionsAsync`, tự động khóa `Code` & `DiscountType` khi sửa Promotion có `UsedCount > 0`.
  - `<bh-modal>` xác nhận Xóa (`confirmVariant: 'danger'`).

---

## Phase 4 — Kiểm Thử & Nghiệm Thu

- [x] **T009** Tạo `BookingHotel/test/BookingHotel.EntityFrameworkCore.Tests/Manager/ManagerPromotionAppServiceTests.cs` kiểm thử đầy đủ: CRUD (Create, GetList + KPI + Filter, Update, ToggleActive, Soft Delete), chống trùng mã & cho phép tái sử dụng mã sau xóa mềm, kiểm tra lỗi validation (`% > 100`, `EndDate < StartDate`, `MaxUsageCount < UsedCount`), kiểm tra `Q3` (khi `UsedCount > 0`: khóa sửa `Code`/`DiscountType` và chặn `Delete`), kiểm tra Zero Cross-Hotel IDOR.
- [x] **T010** Kiểm chứng tuần tự: audit i18n xác nhận 0 khóa thiếu → `npx ngc -p tsconfig.app.json --noEmit` (0 Errors) → `dotnet build` `BookingHotel.HttpApi` & `BookingHotel.EntityFrameworkCore.Tests` (0 Errors) → `ManagerPromotionAppServiceTests` PASS 100% → cập nhật `[x]` trong `tasks.md`, `spec.md` → `Implemented` và `RM-038` → `xong` trong `docs/roadmap.md`.

# Danh Sách Công Việc (Tasks): Quản Lý Ưu Đãi Toàn Nền Tảng Từ Admin System (RM-040)

**Input:** Design documents from `BookingHotel/specs/040-platform-promotion-management/`  
**Prerequisites:** [plan.md](./plan.md), [spec.md](./spec.md), [research.md](./research.md), [data-model.md](./data-model.md), [contracts/system-promotions-api.md](./contracts/system-promotions-api.md), [quickstart.md](./quickstart.md)  
**Database Migrations:** **1 EF Core Migration** (`Add_Platform_Promotions_Table` — bảng Host `AppPlatformPromotions`, áp dụng qua `DbMigrator`)

## Quy Ước Định Dạng: `- [ ] T### [P?] [US#?] Mô tả kèm đường dẫn tệp`

- **[P]**: Có thể thực hiện song song (khác tệp, không phụ thuộc task chưa hoàn thành).
- **[US1]–[US4]**: Nhãn User Story tương ứng trong `spec.md` (Setup, Foundational và Polish không gắn nhãn story).

---

## Phase 1: Setup — Phân Quyền Host-Only & Song Ngữ i18n

**Purpose:** Khai báo nhóm quyền độc quyền cấp Host cho Admin System và bổ sung toàn bộ khóa song ngữ VI/EN trước khi xây dựng tầng miền và giao diện.

- [X] T001 [P] Thêm nhóm quyền `BookingHotelPermissions.PlatformPromotions` (`Default = "BookingHotel.PlatformPromotions"`, `Create`, `Edit`, `Delete`) trong `BookingHotel/src/BookingHotel.Domain.Shared/Permissions/BookingHotelPermissions.cs`
- [X] T002 [P] Đăng ký 4 quyền `BookingHotelPermissions.PlatformPromotions.*` với `multiTenancySide: MultiTenancySides.Host` trong `BookingHotel/src/BookingHotel.Application.Contracts/Permissions/BookingHotelPermissionDefinitionProvider.cs`
- [X] T003 [P] Cấp 4 quyền `BookingHotelPermissions.PlatformPromotions.*` cho vai trò Host `BookingHotelRoleConsts.SystemAdmin` trong `BookingHotel/src/BookingHotel.Domain/Data/BookingHotelDataSeedContributor.cs`
- [X] T004 [P] Bổ sung đầy đủ khóa song ngữ `Menu:SystemPromotions`, `Permission:PlatformPromotions`, `Permission:PlatformPromotions.Create`, `Permission:PlatformPromotions.Edit`, `Permission:PlatformPromotions.Delete`, hai mã lỗi `BookingHotel:HostOnlyAccess` (`F1`) và `BookingHotel:PlatformPromotionCodeAlreadyExists` (`F2`), cùng bộ khóa `SystemPromotions:*` (tiêu đề, badge Host & Toàn nền tảng, 4 thẻ KPI, bộ lọc, cột bảng, form tạo/sửa, nút sinh mã, sao chép mã, chú thích khóa khi `UsedCount > 0`, modal xóa, toast thành công/lỗi, empty state) vào `BookingHotel/src/BookingHotel.Domain.Shared/Localization/BookingHotel/vi.json` và `BookingHotel/src/BookingHotel.Domain.Shared/Localization/BookingHotel/en.json`

---

## Phase 2: Foundational — Thực Thể Host, Domain Service, EF Core Migration & Hợp Đồng API

**Purpose:** Hạ tầng lõi bắt buộc hoàn tất trước khi triển khai bất kỳ User Story nào (Backend + Frontend).

**⚠️ CRITICAL:** Không bắt đầu US1–US4 cho tới khi Migration `Add_Platform_Promotions_Table` và quyền Host đã áp dụng thành công qua `DbMigrator`.

- [X] T005 [P] Tạo thực thể Aggregate Root cấp Host `PlatformPromotion` (`FullAuditedAggregateRoot<Guid>`, không `IMultiTenant`, phạm vi mặc định `AllPlatform`) trong `BookingHotel/src/BookingHotel.Domain/Promotions/PlatformPromotion.cs` với đầy đủ thuộc tính (`Code` max 32, `Name` max 150, `Description` nullable max 1000, `DiscountType`, `DiscountValue`, `MaxDiscountAmount` tự ép `null` khi `FixedAmount`, `StartDate`/`EndDate` lưu phần ngày `DateTimeKind.Unspecified`, `MinOrderAmount`, `MinNights`, `MaxUsageCount`, `MaxUsagePerCustomer`, `UsedCount` default `0`, `IsActive` default `true`) cùng các phương thức `UpdateDetails(...)` (chặn đổi `Code`/`DiscountType` khi `UsedCount > 0` bằng `BookingHotel:PromotionImmutableFieldWhenUsed`), `SetActive(bool)`, `IncrementUsedCount(int)`, `DecrementUsedCount(int)` (chặn sàn `>= 0`) và `EnsureCanDelete()` (chặn xóa khi `UsedCount > 0` bằng `BookingHotel:PromotionInUseCannotDelete`)
- [X] T006 [P] Mở rộng `BookingHotel/src/BookingHotel.Domain/Promotions/PromotionDomainService.cs` trích xuất hàm dùng chung `ComputeStatusCore(bool isActive, DateTime startDate, DateTime endDate, int? maxUsageCount, int usedCount, DateTime today)` (thứ tự ưu tiên `Paused` → `Expired` → `Exhausted` → `Scheduled` → `Active`) và bổ sung overload `ComputeStatus(PlatformPromotion promotion, DateTime platformToday)` để tái sử dụng 100% logic chuẩn hóa/validate (`^[A-Z0-9_-]{3,32}$`, `Percentage` `> 0 && <= 100`, `MaxDiscountAmount > 0`, `EndDate >= StartDate`, `MinOrderAmount >= 0`, `MinNights` trong `1..30`, `MaxUsageCount >= 1 && >= currentUsedCount`, `MaxUsagePerCustomer >= 1 && <= MaxUsageCount`)
- [X] T007 Cấu hình `DbSet<PlatformPromotion> PlatformPromotions` và ánh xạ bảng `AppPlatformPromotions` trong `BookingHotel/src/BookingHotel.EntityFrameworkCore/EntityFrameworkCore/BookingHotelDbContext.cs` (`Code` required max 32, `Name` required max 150, `Description` max 1000, `DiscountValue`/`MaxDiscountAmount`/`MinOrderAmount` `HasPrecision(18, 2)`, `UsedCount` default `0`, `IsActive` default `true`, Filtered Unique Index `UX_AppPlatformPromotions_Code` trên `Code` với `.IsUnique().HasFilter("[IsDeleted] = 0")`, và Query Index `IX_AppPlatformPromotions_Active_Dates` trên `(IsActive, StartDate, EndDate)`), sau đó tạo EF Core Migration `Add_Platform_Promotions_Table` và chạy `BookingHotel.DbMigrator` áp dụng DB + seed quyền Host
- [X] T008 [P] Tạo DTOs (`GetSystemPromotionsInput`, `SystemPromotionSummaryDto`, `SystemPromotionDto`, `SystemPromotionListResultDto`, `CreateUpdateSystemPromotionDto` kèm DataAnnotations `[Required]`, `[StringLength]`, `[Range]`) trong `BookingHotel/src/BookingHotel.Application.Contracts/System/Promotions/SystemPromotionDtos.cs` và interface `ISystemPromotionAppService` (`GetListAsync`, `GetAsync`, `CreateAsync`, `UpdateAsync`, `ToggleActiveAsync`, `DeleteAsync`) trong `BookingHotel/src/BookingHotel.Application.Contracts/System/Promotions/ISystemPromotionAppService.cs`
- [X] T009 [P] Tạo Angular service `SystemPromotionService` kèm TypeScript interfaces/enums (`SystemPromotionDto`, `SystemPromotionSummaryDto`, `SystemPromotionListResultDto`, `GetSystemPromotionsInput`, `CreateUpdateSystemPromotionDto`) gọi `/api/app/system/promotions` (dùng `{ skipHandleError: true }` trên `create`/`update`/`toggleActive`/`delete`) trong `BookingHotel/angular/src/app/admin/system/services/system-promotion.service.ts`

**Checkpoint:** Nền tảng Domain, DB Migration `AppPlatformPromotions`, Permissions Host-only, Contracts và Angular Service đã sẵn sàng — có thể triển khai từng User Story.

---

## Phase 3: User Story 1 — Xem Danh Sách, Chỉ Số KPI & Lọc Ưu Đãi Nền Tảng (Priority: P1) 🎯 MVP

**Goal:** Admin System mở `/admin/promotions` từ Sidebar để xem 4 KPI thật, lọc/tìm kiếm/phân trang toàn bộ ưu đãi nền tảng với nhận diện *Platform Dark Control*, chặn tuyệt đối mọi vai trò ngoài Admin System.

**Independent Test:** Đăng nhập Admin System → mở `/admin/promotions` → thấy 4 KPI thật khớp DB, lọc theo từ khóa/trạng thái/loại giảm giá, kiểm tra trạng thái rỗng (`<bh-empty-state>`), sao chép mã nhanh; thử truy cập bằng TenantAdmin/HotelManager/Customer bị chặn 403/redirect.

- [X] T010 [US1] Triển khai phần khung bảo vệ Host-only (`[Authorize(BookingHotelPermissions.PlatformPromotions.Default)]` + `EnsureHostOnly()` kiểm tra `CurrentTenant.Id != null` ném `BookingHotel:HostOnlyAccess`), `GetListAsync` (sắp xếp mặc định `OrderByDescending(p => p.CreationTime)` để bản ghi mới luôn lên đầu bảng `F4`, tính `Summary` 4 KPI thật trên toàn bộ bản ghi không phụ thuộc filter, lọc theo `Filter`/`Status`/`DiscountType`, phân trang `SkipCount`/`MaxResultCount`, đối chiếu ngày `HotelTimeZoneHelper.GetHotelDate(Clock.Now, HotelTimeZoneHelper.DefaultTimeZoneId)`) và `GetAsync` trong `BookingHotel/src/BookingHotel.Application/System/Promotions/SystemPromotionAppService.cs`
- [X] T011 [US1] Tạo REST Controller `SystemPromotionController` (`[RemoteService(Name = "SystemPromotion")]`, `[Area("app")]`, `[Route("api/app/system/promotions")]`) mở endpoint `GET /api/app/system/promotions` và `GET /api/app/system/promotions/{id:guid}` trong `BookingHotel/src/BookingHotel.HttpApi/Controllers/System/SystemPromotionController.cs`
- [X] T012 [P] [US1] Đăng ký route `promotions` và alias `system/promotions` trong `BookingHotel/angular/src/app/admin/system/system.routes.ts` và thêm mục **Ưu đãi Nền tảng** (`route: '/admin/promotions'`, `labelKey: 'Menu:SystemPromotions'`, `icon: 'fa-solid fa-tags'`) vào `menuItems` của `BookingHotel/angular/src/app/admin/system/system-admin-layout/system-admin-layout.component.ts`
- [X] T013 [US1] Xây dựng giao diện nền danh sách `PlatformPromotionListComponent` (Standalone, `OnPush`, Signals) trong `BookingHotel/angular/src/app/admin/system/promotions/platform-promotion-list.component.ts`, `platform-promotion-list.component.html`, `platform-promotion-list.component.scss` chuẩn *Platform Dark Control* (`#000000` / `#00FFFF` / `#FFFFFF` / `#7C3AED`): Header badge Host, 4 thẻ KPI thật, thanh tìm kiếm & bộ lọc Trạng thái / Loại giảm giá bằng `<bh-searchable-select>` (0 native `<select>`), bảng danh sách (Mã kèm nút copy + badge *Toàn nền tảng*, Tên & mô tả, Mức giảm & trần tối đa, Hiệu lực `dd/MM/yyyy – dd/MM/yyyy`, Điều kiện tối thiểu, Lượt dùng `usedCount / maxUsageCount`, Badge 5 trạng thái), phân trang, `<bh-loading-spinner>` và `<bh-empty-state>`

**Checkpoint:** User Story 1 hoàn thiện độc lập — Admin System có thể điều hướng vào `/admin/promotions`, theo dõi KPI và lọc danh sách ưu đãi thật.

---

## Phase 4: User Story 2 — Tạo Mới Chương Trình Ưu Đãi Toàn Nền Tảng (Priority: P1)

**Goal:** Admin System mở hộp thoại tạo ưu đãi nền tảng, nhập/sinh mã nhanh, cấu hình chiết khấu (`%` có trần hoặc `VND`), ngày hiệu lực, điều kiện và lưu thành công với validation đầy đủ hai phía.

**Independent Test:** Mở modal Tạo mới trên `/admin/promotions`, dùng nút Sinh mã nhanh, tạo ưu đãi hợp lệ → xuất hiện đầu bảng + KPI tăng ngay; thử tạo trùng mã hoặc nhập `% > 100` / `EndDate < StartDate` → bị chặn kèm thông báo lỗi rõ ràng.

- [X] T014 [US2] Triển khai `CreateAsync` (`[Authorize(BookingHotelPermissions.PlatformPromotions.Create)]`, `EnsureHostOnly()`, chuẩn hóa mã/tên/mô tả, gọi `PromotionDomainService.ValidateRules(...)`, kiểm tra trùng mã trong `_platformPromotionRepository` ném `BookingHotel:PlatformPromotionCodeAlreadyExists` `F2`, lưu `PlatformPromotion` phạm vi `AllPlatform` và trả `SystemPromotionDto`) trong `BookingHotel/src/BookingHotel.Application/System/Promotions/SystemPromotionAppService.cs` và gắn action `[HttpPost]` trong `BookingHotel/src/BookingHotel.HttpApi/Controllers/System/SystemPromotionController.cs`
- [X] T015 [US2] Bổ sung `<bh-modal>` Tạo mới ưu đãi nền tảng (size `lg`, ReactiveForms) vào `BookingHotel/angular/src/app/admin/system/promotions/platform-promotion-list.component.ts` và `platform-promotion-list.component.html` với nút **Sinh mã nhanh** (`BH-XXXXXX`), `<bh-searchable-select>` Loại giảm giá, `<bh-date-input>` Ngày bắt đầu & Ngày kết thúc (0 native `<input type="date">`), tự ẩn/xóa `maxDiscountAmount` khi chọn `FixedAmount`, đánh dấu `<span class="text-danger">*</span>` đúng chuẩn Hiến pháp XI cho mọi trường bắt buộc, hiển thị badge phạm vi cố định *Toàn nền tảng*, và tải lại danh sách + KPI kèm `BhToastrService` sau khi lưu thành công

**Checkpoint:** User Stories 1 & 2 hoạt động hoàn chỉnh — có thể tạo mới ưu đãi nền tảng và kiểm tra ngay trên bảng danh sách & KPI.

---

## Phase 5: User Story 3 — Chỉnh Sửa & Bật/Tắt Trạng Thái Ưu Đãi Nền Tảng (Priority: P1)

**Goal:** Admin System cập nhật thông tin ưu đãi đã tạo (khóa cứng `Code` & `DiscountType` khi `UsedCount > 0`) và chuyển đổi nhanh trạng thái Hoạt động / Tạm ngưng ngay trên bảng danh sách.

**Independent Test:** Sửa ưu đãi `UsedCount = 0` đổi mã/mức giảm/ngày kết thúc thành công; sửa ưu đãi `UsedCount > 0` xác nhận `Code` và `DiscountType` bị khóa; bấm Tạm ngưng / Kích hoạt → badge trạng thái và KPI cập nhật tức thì.

- [X] T016 [US3] Triển khai `UpdateAsync` (kiểm tra `[Authorize(BookingHotelPermissions.PlatformPromotions.Edit)]`, `EnsureHostOnly()`, enforce bất biến `UsedCount > 0` khóa `Code` & `DiscountType` ném `BookingHotel:PromotionImmutableFieldWhenUsed`, kiểm tra `MaxUsageCount >= UsedCount`, kiểm tra trùng mã loại trừ `Id` hiện tại ném `BookingHotel:PlatformPromotionCodeAlreadyExists` `F2`) và `ToggleActiveAsync` (`[Authorize(BookingHotelPermissions.PlatformPromotions.Edit)]`) trong `BookingHotel/src/BookingHotel.Application/System/Promotions/SystemPromotionAppService.cs`, đồng thời gắn `[HttpPut("{id:guid}")]` và `[HttpPost("{id:guid}/toggle-active")]` trong `BookingHotel/src/BookingHotel.HttpApi/Controllers/System/SystemPromotionController.cs`
- [X] T017 [US3] Hoàn thiện chế độ **Sửa** trong `<bh-modal>` (nạp đầy đủ dữ liệu bản ghi, tự disable `code` & `discountType` kèm chú thích khi `isCodeAndTypeLocked === true`) và gắn nút hành động **Sửa** + **Tạm ngưng / Kích hoạt** trên từng dòng bảng trong `BookingHotel/angular/src/app/admin/system/promotions/platform-promotion-list.component.ts` và `platform-promotion-list.component.html`

**Checkpoint:** User Stories 1, 2 & 3 hoạt động hoàn chỉnh end-to-end.

---

## Phase 6: User Story 4 — Xóa Mềm An Toàn Ưu Đãi Nền Tảng (Priority: P1)

**Goal:** Admin System xóa mềm các ưu đãi chưa phát sinh lượt sử dụng (`UsedCount == 0`) để giải phóng mã code, đồng thời chặn tuyệt đối việc xóa ưu đãi đã sử dụng (`UsedCount > 0`).

**Independent Test:** Xóa ưu đãi `UsedCount == 0` qua hộp thoại xác nhận → biến mất khỏi bảng và tạo lại cùng mã thành công; ưu đãi `UsedCount > 0` vô hiệu hóa nút Xóa kèm tooltip gợi ý Tạm ngưng và Backend từ chối bằng `BookingHotel:PromotionInUseCannotDelete`.

- [X] T018 [US4] Triển khai `DeleteAsync` (`[Authorize(BookingHotelPermissions.PlatformPromotions.Delete)]`, `EnsureHostOnly()`, gọi `entity.EnsureCanDelete()` chặn khi `UsedCount > 0`, xóa mềm qua `_platformPromotionRepository.DeleteAsync(entity, autoSave: true)`) trong `BookingHotel/src/BookingHotel.Application/System/Promotions/SystemPromotionAppService.cs` và gắn `[HttpDelete("{id:guid}")]` trong `BookingHotel/src/BookingHotel.HttpApi/Controllers/System/SystemPromotionController.cs`
- [X] T019 [US4] Gắn nút **Xóa** (vô hiệu hóa kèm tooltip gợi ý chuyển sang *Tạm ngưng* khi `!item.canDelete`) và hộp thoại `<bh-modal>` xác nhận xóa (`confirmVariant: 'danger'`, hiển thị tên & mã ưu đãi) trong `BookingHotel/angular/src/app/admin/system/promotions/platform-promotion-list.component.ts` và `platform-promotion-list.component.html`

**Checkpoint:** Toàn bộ 4 User Stories (US1–US4) hoàn thành và kiểm thử độc lập được.

---

## Phase 7: Polish, Kiểm Thử Tự Động & Nghiệm Thu

**Purpose:** Đồng bộ audit log hệ thống, đồng bộ i18n fallback, viết Integration Tests toàn diện và chạy toàn bộ cổng kiểm tra chất lượng trước khi đánh dấu hoàn tất.

- [X] T020 [P] Bổ sung định dạng nhật ký hoạt động cho đường dẫn `/system/promotions` (`POST`/`PUT`/`DELETE`/`GET`) trong `FormatAuditAction` của `BookingHotel/src/BookingHotel.Application/System/SystemDashboardAppService.cs` để bảng Nhật ký Hệ thống trên `/admin/dashboard` hiển thị rõ nghĩa
- [X] T021 [P] Chạy `npm run sync:i18n` cập nhật `BookingHotel/angular/src/app/shared/localization/fallback-localizations.ts` và kiểm tra 0 khóa thiếu giữa `vi.json`, `en.json` và mã nguồn mới
- [X] T022 Tạo bộ Integration Tests `BookingHotel/test/BookingHotel.EntityFrameworkCore.Tests/System/SystemPromotionAppServiceTests.cs` phủ đủ kịch bản: CRUD đầy đủ + 4 KPI + bộ lọc + thứ tự `CreationTime DESC` (`F4`), chuẩn hóa mã & chống trùng mã (`BookingHotel:PlatformPromotionCodeAlreadyExists`, `F2`), xóa mềm & tái sử dụng lại mã cũ, độc lập mã với `AppPromotions` cấp khách sạn (`Q3: B`), validation biên (`% > 100`, `EndDate < StartDate`, `MaxUsageCount < UsedCount`, `MaxUsagePerCustomer > MaxUsageCount`), khóa sửa `Code`/`DiscountType` & chặn xóa khi `UsedCount > 0`, chặn ngữ cảnh Tenant (`CurrentTenant.Id != null` → `BookingHotel:HostOnlyAccess`), và kiểm chứng ma trận quyền `PlatformPromotions.*` (`F3`: `SystemAdmin` Host được cấp đủ 4 quyền, còn `Customer` Host và các vai trò `TenantAdmin`/`HotelManager`/`Receptionist` không có quyền)
- [X] T023 Chạy kiểm chứng toàn tuyến theo `quickstart.md`: `npx ngc -p tsconfig.app.json --noEmit` (0 Errors) → `dotnet build` `BookingHotel.HttpApi` & `BookingHotel.EntityFrameworkCore.Tests` (0 Errors) → `dotnet test` `SystemPromotionAppServiceTests` (100% PASS) → cập nhật trạng thái `[x]` trong `BookingHotel/specs/040-platform-promotion-management/tasks.md`, cập nhật `BookingHotel/specs/040-platform-promotion-management/spec.md` → `Implemented` và đánh dấu `RM-040` → `xong` trong `docs/roadmap.md`

---

## Dependencies & Execution Order

### Phase Dependencies
- **Phase 1 (Setup — T001–T004):** Không phụ thuộc — có thể chạy song song toàn bộ 4 task ngay lập tức.
- **Phase 2 (Foundational — T005–T009):** Phụ thuộc Phase 1 (`T007` chạy sau `T005`, `T006` và `T003` để Migration + Seed quyền hoàn tất). **Chặn toàn bộ Phase 3–6.**
- **Phase 3 (US1 — T010–T013):** Phụ thuộc Phase 2. Là **MVP** hiển thị danh sách + KPI + bảo vệ quyền Host-only.
- **Phase 4 (US2 — T014–T015):** Phụ thuộc Phase 3 (mở rộng cùng `SystemPromotionAppService`, `SystemPromotionController`, `PlatformPromotionListComponent`).
- **Phase 5 (US3 — T016–T017):** Phụ thuộc Phase 4 (tái sử dụng modal Tạo/Sửa trong `PlatformPromotionListComponent`).
- **Phase 6 (US4 — T018–T019):** Phụ thuộc Phase 3 (gắn nút Xóa & modal xác nhận vào bảng danh sách).
- **Phase 7 (Polish — T020–T023):** Phụ thuộc hoàn tất Phase 3–6 (`T020`, `T021` song song; `T022` kiểm thử toàn bộ US1–US4; `T023` xác nhận cuối cùng).

### Parallel Execution Examples
```text
# Phase 1 (chạy song song 4 tệp độc lập):
T001 (BookingHotelPermissions.cs) | T002 (BookingHotelPermissionDefinitionProvider.cs) | T003 (BookingHotelDataSeedContributor.cs) | T004 (vi.json + en.json)

# Phase 2 (song song trước khi tạo Migration T007):
T005 (PlatformPromotion.cs) | T006 (PromotionDomainService.cs) | T008 (SystemPromotionDtos.cs + ISystemPromotionAppService.cs) | T009 (system-promotion.service.ts)

# Phase 3 (US1 song song Backend & Route/Menu):
T010 + T011 (Backend GetList/Get) | T012 (system.routes.ts + system-admin-layout.component.ts)

# Phase 7 (song song trước khi chạy kiểm chứng cuối T023):
T020 (SystemDashboardAppService.cs) | T021 (sync:i18n) | T022 (SystemPromotionAppServiceTests.cs)
```

### Implementation Strategy
- **MVP First:** Hoàn tất **Phase 1 + Phase 2 + Phase 3 (US1)** để có ngay trang `/admin/promotions` bảo vệ Host-only, 4 KPI thật và danh sách có lọc.
- **Incremental Delivery:** Lần lượt bổ sung **US2 (Tạo mới)** → **US3 (Sửa & Bật/Tắt)** → **US4 (Xóa an toàn)** → **Phase 7 (Audit Log, i18n sync, Integration Tests & Verification)**.

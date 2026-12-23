# Kế Hoạch Triển Khai Kỹ Thuật: Quản Lý Ưu Đãi Toàn Nền Tảng Từ Admin System (RM-040)

**Branch:** `040-platform-promotion-management` | **Date:** 2026-12-22 | **Spec:** [spec.md](./spec.md)  
**Input:** Feature specification from `specs/040-platform-promotion-management/spec.md`  
**Database Migrations:** **1 EF Core Migration** (`Add_Platform_Promotions_Table` — tạo bảng Host `AppPlatformPromotions`, áp dụng qua `DbMigrator`)

---

## Summary

Xây dựng phân hệ quản trị vòng đời **Ưu đãi Toàn Nền tảng (`PlatformPromotion`)** dành riêng cho vai trò **Admin System (Host)** tại `/admin/promotions` (cổng *Platform Dark Control* — Sidebar `#000000`, Điểm nhấn Cyan `#00FFFF`, Nền Trắng `#FFFFFF`, Huy hiệu Host Tím chàm `#7C3AED`), hoàn thiện đầy đủ nghiệp vụ **Tạo mới, Xem/Tìm kiếm/Lọc + 4 KPI thật, Chỉnh sửa, Bật/Tắt nhanh và Xóa mềm an toàn**.

Thiết kế tuân thủ chính xác 3 quyết định đã chốt (`Q1: B`, `Q2: C`, `Q3: B`):
- **Q1 (`B`):** Chỉ thực hiện phân hệ quản trị CRUD tại cổng Admin System trong đợt `RM-040` (không sửa `Booking` hay `/booking`).
- **Q2 (`C`):** Phạm vi áp dụng cố định **Toàn bộ nền tảng (`AllPlatform`)** cho toàn bộ khách sạn trên sàn.
- **Q3 (`B`):** Tạo thực thể Host-only `PlatformPromotion` (`AppPlatformPromotions`) **tách bạch hoàn toàn** với `Promotion` cấp cơ sở (`AppPromotions`, `RM-038`), kiểm tra trùng mã độc lập trong nhóm Nền tảng và sẵn sàng cho đợt tiếp theo (`RM-041`) cộng dồn 1 mã Ưu đãi Nền tảng + 1 mã Khuyến mãi Khách sạn trên cùng một đơn đặt phòng.

---

## Technical Context

- **Language/Version:** C# / .NET 10 (Backend ABP Framework 10.7+), TypeScript Strict / Angular Standalone Components (Frontend).
- **Primary Dependencies:** ABP Framework (`Volo.Abp.Ddd.Domain`, `Volo.Abp.Authorization`, `Volo.Abp.EntityFrameworkCore`, `@abp/ng.core`), EF Core, Angular Signals & Reactive Forms, Shared UI (`<bh-modal>`, `<bh-searchable-select>`, `<bh-date-input>`, `<bh-loading-spinner>`, `<bh-empty-state>`, `BhToastrService`).
- **Storage:** SQL Server qua EF Core Code-First Migration — bảng Host mới `AppPlatformPromotions` (không `IMultiTenant`, Filtered Unique Index `UX_AppPlatformPromotions_Code` với `WHERE [IsDeleted] = 0`).
- **Testing:** xUnit + ABP EF Core Integration Tests (`BookingHotel.EntityFrameworkCore.Tests/System/SystemPromotionAppServiceTests.cs`), Angular `npx ngc -p tsconfig.app.json --noEmit`, đồng bộ i18n `npm run sync:i18n`.
- **Target Platform:** Web Application (ASP.NET Core API + Angular SPA, Desktop & Mobile responsive).
- **Project Type:** Full-stack DDD Web Application (ABP Layered Architecture + Angular SPA).
- **Performance Goals:** Tải danh sách + KPI và thao tác CRUD tức thì (< 300ms truy vấn cục bộ), hỗ trợ phân trang tới 100 bản ghi/trang.
- **Constraints:** Host-only strict authorization (`MultiTenancySides.Host` + `CurrentTenant.Id == null`), 100% Backend-Authoritative, Zero Mock Data, Zero Hardcoded Text (song ngữ VI/EN), Zero Native `<select>` / `<input type="date">`, Required Red `*` UI Standard.
- **Scale/Scope:** 1 trang quản trị mới (`/admin/promotions`), 1 thực thể Host mới (`PlatformPromotion`), 1 AppService + 1 Controller (6 REST endpoints), 1 bộ Integration Tests, đồng bộ VI/EN.

---

## Constitution Check

*GATE: Đã kiểm tra trước Phase 0 và tái kiểm tra sau Phase 1 Design.*

| Điều khoản Hiến pháp | Trạng thái | Ghi chú tuân thủ |
| --- | --- | --- |
| **I. Kiến trúc phân lớp DDD & ABP** | PASS | Tách rõ `Domain.Shared` (Permissions, Localization), `Domain` (`PlatformPromotion`, `PromotionDomainService`), `Application.Contracts` (DTOs, `ISystemPromotionAppService`), `Application` (`SystemPromotionAppService`), `EntityFrameworkCore` (`DbSet`, Mapping, Migration), `HttpApi` (`SystemPromotionController`). |
| **II. Contract-First & Bảo mật mặc định** | PASS | DTO có validation đầy đủ; phân quyền mới `BookingHotelPermissions.PlatformPromotions.*` (`MultiTenancySides.Host`) + kiểm tra `CurrentTenant.Id == null`; dùng `FullAuditedAggregateRoot<Guid>` (Soft Delete + Audit Log). |
| **III. Quản lý CSDL qua EF Core Migrations** | PASS | 1 Migration duy nhất `Add_Platform_Promotions_Table`, áp dụng bằng `BookingHotel.DbMigrator`. |
| **IV. Chuẩn hóa Frontend Angular** | PASS | Strict TypeScript, Signals, Reactive Forms, strong-typed `SystemPromotionService`, Thin Presentation Layer. |
| **V. Đa ngôn ngữ & Cấm Fixed Text** | PASS | 100% chuỗi hiển thị qua `abpLocalization` / `LocalizationService`, bổ sung đủ `vi.json` & `en.json` và chạy `npm run sync:i18n`. |
| **VI. Backend-Authoritative** | PASS | Toàn bộ kiểm tra mã, quy tắc giảm giá, ngày hiệu lực, trạng thái `ComputedStatus`, khóa khi `UsedCount > 0` và chặn xóa thực thi tại Backend. |
| **VII. Concept Màu Sắc Theo Phân Hệ** | PASS | Giao diện `/admin/promotions` tuân thủ *Platform Dark Control* (`#000000` Sidebar, `#00FFFF` Cyan, `#FFFFFF` nền, `#7C3AED` Badge Host). |
| **VIII. Tên Thương Hiệu `Booking Hotel`** | PASS | Giữ nguyên chuẩn viết tách rời `Booking Hotel` trên toàn bộ UI/i18n. |
| **X. Zero Mock Data** | PASS | 100% KPI và danh sách lấy từ DB thật; khi trống dùng `<bh-empty-state>`. |
| **XI. Đánh dấu trường bắt buộc (`*` đỏ)** | PASS | Toàn bộ nhãn bắt buộc dùng `<label class="form-label">... <span class="text-danger">*</span></label>`, không in đậm chữ nhãn. |

*Kết quả Gate:* **10/10 PASS — Không có ngoại lệ cần ghi vào Complexity Tracking.**

---

## Project Structure

### Documentation (this feature)

```text
BookingHotel/specs/040-platform-promotion-management/
├── spec.md                              # Đặc tả đã chốt (Q1: B, Q2: C, Q3: B)
├── plan.md                              # Kế hoạch triển khai kỹ thuật (tệp này)
├── research.md                          # Phase 0 — Các quyết định kiến trúc & nghiên cứu
├── data-model.md                        # Phase 1 — Thiết kế thực thể PlatformPromotion & Permissions
├── quickstart.md                        # Phase 1 — Hướng dẫn kiểm chứng tự động & E2E
├── contracts/
│   └── system-promotions-api.md         # Phase 1 — Hợp đồng REST API /api/app/system/promotions
├── checklists/
│   └── requirements.md                  # Checklist chất lượng spec (16/16 PASS)
└── tasks.md                             # Phase 2 — Tạo bởi /speckit.tasks RM-040
```

### Source Code (repository root: `BookingHotel/`)

```text
src/
├── BookingHotel.Domain.Shared/
│   ├── Permissions/
│   │   └── BookingHotelPermissions.cs                     # + PlatformPromotions (Default/Create/Edit/Delete)
│   └── Localization/BookingHotel/
│       ├── vi.json                                        # + Menu:SystemPromotions, Permission:PlatformPromotions*, SystemPromotions:*
│       └── en.json                                        # + Bản dịch tiếng Anh đầy đủ 1-1
├── BookingHotel.Domain/
│   ├── Promotions/
│   │   ├── PlatformPromotion.cs                           # [NEW] Aggregate Root cấp Host (AllPlatform, tách bạch RM-038)
│   │   └── PromotionDomainService.cs                      # + ComputeStatus(PlatformPromotion, DateTime) dùng chung logic
│   └── Data/
│       └── BookingHotelDataSeedContributor.cs             # + Cấp quyền PlatformPromotions.* cho vai trò Host SystemAdmin
├── BookingHotel.Application.Contracts/
│   ├── Permissions/
│   │   └── BookingHotelPermissionDefinitionProvider.cs    # + Đăng ký quyền Host-only MultiTenancySides.Host
│   └── System/Promotions/
│       ├── SystemPromotionDtos.cs                         # [NEW] Input/Output/Summary DTOs
│       └── ISystemPromotionAppService.cs                  # [NEW] Interface AppService
├── BookingHotel.Application/
│   └── System/Promotions/
│       └── SystemPromotionAppService.cs                   # [NEW] CRUD, KPI, ToggleActive, Host-only guard, Q3 lock
├── BookingHotel.EntityFrameworkCore/
│   ├── EntityFrameworkCore/
│   │   └── BookingHotelDbContext.cs                       # + DbSet<PlatformPromotion>, cấu hình AppPlatformPromotions + Filtered Unique Index
│   └── Migrations/
│       └── *_Add_Platform_Promotions_Table.cs             # [NEW] 1 EF Core Migration duy nhất
└── BookingHotel.HttpApi/
    └── Controllers/System/
        └── SystemPromotionController.cs                   # [NEW] REST Controller /api/app/system/promotions

test/
└── BookingHotel.EntityFrameworkCore.Tests/
    └── System/
        └── SystemPromotionAppServiceTests.cs              # [NEW] Integration Tests đầy đủ CRUD, Q3, Host-only, độc lập mã RM-038

angular/src/app/
├── admin/system/
│   ├── system.routes.ts                                   # + Route promotions & alias system/promotions
│   ├── system-admin-layout/
│   │   └── system-admin-layout.component.ts               # + Mục Sidebar Menu:SystemPromotions
│   ├── services/
│   │   └── system-promotion.service.ts                    # [NEW] Angular RestService gọi /api/app/system/promotions
│   └── promotions/
│       ├── platform-promotion-list.component.ts           # [NEW] Signals + ReactiveForms + CRUD modals
│       ├── platform-promotion-list.component.html         # [NEW] 4 KPI + bộ lọc + bảng + <bh-modal> (0 native controls)
│       └── platform-promotion-list.component.scss         # [NEW] Concept Platform Dark Control (#000000 / #00FFFF / #7C3AED)
└── shared/localization/
    └── fallback-localizations.ts                          # Cập nhật qua npm run sync:i18n
```

**Structure Decision:** Tuân thủ cấu trúc chuẩn ABP Layered Architecture + Angular Standalone Feature Modules hiện có của dự án `BookingHotel`, đặt toàn bộ mã nguồn Host mới trong namespace `System/Promotions` (Backend) và `admin/system/promotions` (Frontend) để cách ly triệt để với Portal Manager (`RM-038`).

---

## Kiến Trúc & Chi Tiết Thiết Kế Từng Tầng

### 1. Tầng Domain & Permissions
- `PlatformPromotion` (`FullAuditedAggregateRoot<Guid>`, không `IMultiTenant`):
  - Lưu trữ gọn sạch đúng phạm vi `AllPlatform` (`Q2: C`): `Code`, `Name`, `Description`, `DiscountType`, `DiscountValue`, `MaxDiscountAmount`, `StartDate`, `EndDate`, `MinOrderAmount`, `MinNights`, `MaxUsageCount`, `MaxUsagePerCustomer`, `UsedCount`, `IsActive`.
  - Phương thức domain: `UpdateDetails(...)` (thực thi khóa `Code`/`DiscountType` khi `UsedCount > 0`), `SetActive(bool)`, `IncrementUsedCount`, `DecrementUsedCount`, `EnsureCanDelete()` (chặn xóa khi `UsedCount > 0`).
- `PromotionDomainService`:
  - Tái sử dụng 100% `NormalizeAndValidateCode`, `NormalizeAndValidateName`, `NormalizeDescription`, `ValidateRules`.
  - Trích xuất hàm nội bộ `ComputeStatusCore(...)` để cả `ComputeStatus(Promotion, DateTime)` lẫn `ComputeStatus(PlatformPromotion, DateTime)` dùng cùng một logic tính 5 trạng thái (`Paused` → `Expired` → `Exhausted` → `Scheduled` → `Active`).
- `BookingHotelPermissions.PlatformPromotions`:
  - Khai báo 4 quyền `Default`, `Create`, `Edit`, `Delete` chỉ dành cho `MultiTenancySides.Host` và cấp tự động cho vai trò `SystemAdmin` trong `BookingHotelDataSeedContributor`.

### 2. Tầng Database (`BookingHotel.EntityFrameworkCore`)
- Bảng `AppPlatformPromotions` (chi tiết đầy đủ tại [data-model.md](./data-model.md)):
  - Filtered Unique Index `UX_AppPlatformPromotions_Code` trên `(Code)` với `[IsDeleted] = 0`.
  - Index `IX_AppPlatformPromotions_Active_Dates` trên `(IsActive, StartDate, EndDate)`.
- Không chỉnh sửa bảng `AppPromotions` (`RM-038`) và không chỉnh sửa bảng `AppBookings` (`RM-039`).

### 3. Tầng Application & HTTP API
- Chi tiết toàn bộ 6 endpoint & JSON payload tại [contracts/system-promotions-api.md](./contracts/system-promotions-api.md).
- Mọi phương thức trong `SystemPromotionAppService`:
  - Bắt buộc qua `[Authorize(BookingHotelPermissions.PlatformPromotions.*)]` và `EnsureHostOnly()` (`if (CurrentTenant.Id != null) throw new BusinessException("BookingHotel:HostOnlyAccess");`).
  - Xác định ngày hiện tại theo `HotelTimeZoneHelper.GetHotelDate(Clock.Now, HotelTimeZoneHelper.DefaultTimeZoneId)` (`UTC+7`).
  - Tự động bổ sung mô tả hành động đọc được cho `/api/app/system/promotions` trong `SystemDashboardAppService.FormatAuditAction` (nếu phù hợp) để nhật ký trên System Dashboard hiển thị đẹp và rõ ngữ nghĩa.

### 4. Tầng Frontend Angular (`/admin/promotions`)
- `SystemPromotionService`: gọi 6 endpoint trên `/api/app/system/promotions` với `{ skipHandleError: true }` ở các mutation (`create`, `update`, `toggleActive`, `delete`) để hiển thị lỗi bằng `BhToastrService`.
- `PlatformPromotionListComponent` (Standalone, `ChangeDetectionStrategy.OnPush`, Signals):
  - Header có badge Host Tím chàm `#7C3AED` (*Ưu đãi Toàn Nền tảng*) + nút CTA chính **Tạo ưu đãi nền tảng**.
  - 4 thẻ KPI thật từ `summary`.
  - Thanh lọc: tìm kiếm theo tên/mã, `<bh-searchable-select>` Trạng thái, `<bh-searchable-select>` Loại giảm giá, nút Xóa bộ lọc.
  - Bảng danh sách: Mã (kèm nút copy nhanh + badge **Toàn nền tảng**), Tên & mô tả, Mức giảm (kèm trần tối đa nếu `%`), Thời gian hiệu lực (`dd/MM/yyyy – dd/MM/yyyy`), Điều kiện áp dụng (đơn tối thiểu / số đêm / lượt mỗi khách), Lượt dùng (`UsedCount / MaxUsageCount` hoặc `∞`), Badge trạng thái 5 màu, Cụm nút thao tác (**Sửa**, **Tạm ngưng / Kích hoạt**, **Xóa** — tự động disable nút Xóa kèm tooltip khi `!canDelete`).
  - `<bh-modal>` cỡ `lg` Tạo / Sửa: ReactiveForms, nút **Sinh mã nhanh** (`BH-XXXXXX`), `<bh-searchable-select>` Loại giảm giá, `<bh-date-input>` Ngày bắt đầu & Ngày kết thúc, toàn bộ trường bắt buộc có `<span class="text-danger">*</span>`, tự động khóa `Code` & `DiscountType` kèm ghi chú khi sửa bản ghi có `isCodeAndTypeLocked === true`.
  - `<bh-modal>` xác nhận Xóa (`confirmVariant: 'danger'`).

---

## Complexity Tracking

*Không có vi phạm Hiến pháp nào cần ngoại lệ.*

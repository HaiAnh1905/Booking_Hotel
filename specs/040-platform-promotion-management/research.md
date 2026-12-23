# Nghiên Cứu Kỹ Thuật (Phase 0 Research): Quản Lý Ưu Đãi Toàn Nền Tảng Từ Admin System (RM-040)

**Feature:** `040-platform-promotion-management` (`RM-040`)  
**Ngày tạo:** 2026-12-22  
**Spec:** [spec.md](./spec.md)

---

## 1. Mô Hình Thực Thể: Tách Riêng `PlatformPromotion` Hay Mở Rộng `Promotion` (`RM-038`)?

- **Decision:** Tạo thực thể Aggregate Root độc lập **`PlatformPromotion : FullAuditedAggregateRoot<Guid>`** (KHÔNG implement `IMultiTenant`), lưu tại bảng Host `AppPlatformPromotions`.
- **Rationale:**
  1. Thực thể `Promotion` hiện tại (`RM-038`) implement `IMultiTenant` và có khóa ngoại bắt buộc `HotelId` (`OnDelete(DeleteBehavior.Restrict)`), cùng unique index `(HotelId, Code)`. Cho phép `HotelId = null` sẽ làm phức tạp bộ lọc đa khách thuê (`IMultiTenant`), phá vỡ tính chặt chẽ của FK và làm nhầm lẫn giữa hai cấp khuyến mãi.
  2. Theo quyết định đã chốt **`Q3: B`**, hệ thống định hướng cho phép **cộng dồn tối đa 1 mã Ưu đãi Nền tảng + 1 mã Khuyến mãi Khách sạn** trên cùng một đơn đặt phòng ở đợt tích hợp tiếp theo (`RM-041`). Tách bảng `AppPlatformPromotions` giúp `Booking` sau này lưu gọn 2 khóa ngoại độc lập (`PromotionId` + `PlatformPromotionId`) và tách biệt hoàn toàn không gian mã `Code` (kiểm tra trùng độc lập, không cản trở nhau).
  3. Theo quyết định đã chốt **`Q2: C`**, ưu đãi nền tảng cố định phạm vi `AllPlatform`, không cần các cột dư thừa `TenantId`, `HotelId`, `ScopeType`, `TargetIdsJson`.
- **Alternatives considered:**
  - *Mở rộng `Promotion` thêm `bool IsPlatform` & cho `HotelId` nullable:* Bị loại vì phải disable `IMultiTenant` ở nhiều truy vấn, tăng rủi ro lộ dữ liệu giữa Host/Tenant và kém tường minh khi cộng dồn 2 loại mã.

---

## 2. Cơ Chế Bảo Vệ Quyền Host-Only (Admin System Exclusivity)

- **Decision:** Kết hợp bảo vệ 2 lớp (Defense-in-Depth):
  1. **ABP Permission Host-Only:** Khai báo nhóm quyền mới `BookingHotelPermissions.PlatformPromotions` (`Default`, `Create`, `Edit`, `Delete`) với `multiTenancySide: MultiTenancySides.Host` trong `BookingHotelPermissionDefinitionProvider`, đồng thời cấp đầy đủ cho vai trò `SystemAdmin` trong `BookingHotelDataSeedContributor` (vai trò `admin` cấp Host tự động được ABP cấp toàn bộ quyền Host khi chạy `DbMigrator`).
  2. **Kiểm tra tường minh ngữ cảnh Host trong AppService:** Đầu mỗi phương thức của `SystemPromotionAppService`, kiểm tra `if (CurrentTenant.Id != null) throw new BusinessException("BookingHotel:HostOnlyAccess");` (nhất quán với `SystemDashboardAppService`).
  3. **Frontend Route Guard:** Gắn route `/admin/promotions` bên trong `SYSTEM_ROUTES` được bảo vệ bởi `systemAdminGuard` và `firstLoginPasswordChangeGuard`.
- **Rationale:** Đảm bảo 100% tuân thủ Hiến pháp II (Contract-First & `[Authorize]`), Hiến pháp VI (Backend-Authoritative) và nguyên tắc Non-Interference của `RM-006`: không một tài khoản Tenant Admin, Hotel Manager, Receptionist hay Customer nào có thể truy cập hoặc gọi API thành công.
- **Alternatives considered:**
  - *Chỉ dùng `[Authorize]` + kiểm tra `CurrentTenant.Id == null` không có Permission riêng:* Bị loại vì tài khoản `Customer` ở Host cũng có `CurrentTenant.Id == null`; bắt buộc phải có `[Authorize(BookingHotelPermissions.PlatformPromotions.*)]` cấp Host để chặn tuyệt đối `Customer`!

---

## 3. Tái Sử Dụng Logic Nghiệp Vụ & Múi Giờ Tham Chiếu

- **Decision:**
  - Tái sử dụng trực tiếp các hàm chuẩn hóa & kiểm tra quy tắc từ `PromotionDomainService` (`NormalizeAndValidateCode`, `NormalizeAndValidateName`, `NormalizeDescription`, `ValidateRules`).
  - Tách phần tính trạng thái vòng đời thành hàm dùng chung trong `PromotionDomainService` (`ComputeStatus(bool isActive, DateTime startDate, DateTime endDate, int? maxUsageCount, int usedCount, DateTime today)`), cung cấp overload `ComputeStatus(PlatformPromotion promotion, DateTime platformToday)` để bảo đảm thứ tự ưu tiên `Paused` → `Expired` → `Exhausted` → `Scheduled` → `Active` đồng nhất 100% giữa khuyến mãi khách sạn và ưu đãi nền tảng.
  - Sử dụng `HotelTimeZoneHelper.GetHotelDate(Clock.Now, HotelTimeZoneHelper.DefaultTimeZoneId)` (`Asia/Ho_Chi_Minh`, `UTC+7`) làm ngày hiện tại chuẩn của nền tảng.
- **Rationale:** Zero code duplication cho validation/status rules; tránh lệch ngày giữa server UTC và người vận hành tại Việt Nam.
- **Alternatives considered:**
  - *Tạo DomainService mới sao chép toàn bộ regex và quy tắc validate:* Bị loại vì trùng lặp logic, dễ lệch chuẩn khi bảo trì.

---

## 4. Chiến Lược Unique Index & Xóa Mềm Tái Sử Dụng Mã

- **Decision:** Cấu hình Filtered Unique Index `UX_AppPlatformPromotions_Code` trên cột `Code` với điều kiện `.IsUnique().HasFilter("[IsDeleted] = 0")` trong `BookingHotelDbContext` (tương đồng `UX_AppPromotions_Hotel_Code`).
- **Rationale:**
  - Chặn trùng mã ở cả tầng Application lẫn tầng CSDL (chống race condition khi 2 Admin System tạo trùng mã đồng thời).
  - Khi bản ghi chưa có lượt dùng (`UsedCount == 0`) bị xóa mềm (`IsDeleted = 1`), mã cũ được giải phóng ngay để tạo lại ưu đãi mới mà vẫn bảo toàn dấu vết kiểm toán của `FullAuditedAggregateRoot`.
- **Alternatives considered:**
  - *Xóa cứng (Hard delete):* Bị loại vì vi phạm Hiến pháp II (bảo toàn audit trail ABP Soft Delete).

---

## 5. Thiết Kế UI Cổng Admin System (`Platform Dark Control`)

- **Decision:**
  - Đặt component quản lý tại `BookingHotel/angular/src/app/admin/system/promotions/platform-promotion-list.component.{ts,html,scss}` và service tại `BookingHotel/angular/src/app/admin/system/services/system-promotion.service.ts`.
  - Kế thừa bố cục đã kiểm chứng của `RM-038` (`PromotionListComponent`) nhưng điều chỉnh sắc thái **Platform Dark Control** (`#000000` Sidebar, `#00FFFF` Cyan highlight, `#FFFFFF` nền nội dung, `#7C3AED` Host accent badge) và tinh giản hoàn toàn các phần chọn khách sạn (`PropertyContextService`) / chọn phạm vi hạng phòng & gói giá (`ScopeType`, `TargetIds`), thay bằng badge phạm vi **Toàn nền tảng** sắc nét.
  - Sử dụng 100% Shared UI: `<bh-searchable-select>`, `<bh-date-input>`, `<bh-modal>`, `<bh-loading-spinner>`, `<bh-empty-state>`, `BhToastrService` (với `{ skipHandleError: true }` trên các API mutation); mọi trường bắt buộc gắn `<span class="text-danger">*</span>` (Hiến pháp XI).
- **Rationale:** Đồng nhất UX với toàn bộ cổng Admin System, giảm tối đa độ phức tạp giao diện theo đúng `Q2: C` và tuân thủ 100% Hiến pháp IV, V, VII, X, XI.
- **Alternatives considered:**
  - *Dùng chung 1 Angular component với `RM-038` qua `if/else` mode:* Bị loại vì vi phạm nguyên tắc phân tách độc lập 4 Portal (`RM-006`) và dễ rò rỉ phụ thuộc `PropertyContextService` của Manager sang Host.

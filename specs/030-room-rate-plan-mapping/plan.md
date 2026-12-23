# Kế Hoạch Triển Khai Kỹ Thuật: Quản Lý Liên Kết Gói Giá Với Hạng Phòng (RM-030)

**Nhánh / Thư mục tính năng:** `030-room-rate-plan-mapping`  
**Ngày lập:** 2026-12-15  
**Đặc tả nguồn:** [spec.md](./spec.md)  
**Trạng thái Spec:** Clarified (`Q1`–`Q3`)  

---

## 1. Tóm Tắt Kiến Trúc (Technical Context & Architecture)

**RM-030** mở rộng trực tiếp hệ thống Quản lý Giá phòng (`RM-011`) và Gói giá chuỗi (`RM-009`), giữ nguyên kiến trúc DDD/ABP 10.7 + Angular 22 + SignalR (`RM-029`):

1. **Thực thể & CSDL (`Q3` — `MinNights` / `MaxNights`):**
   - Mở rộng `HotelRatePlan` thêm 2 cột nullable `MinNights` (`int?`) và `MaxNights` (`int?`).
   - Giữ nguyên Filtered Unique Index đã có trên `AppHotelRatePlans`: `(TenantId, HotelId, RoomTypeId, RatePlanId)` với `WHERE [IsDeleted] = 0` → hỗ trợ xóa mềm (*Unlink*) và liên kết lại (*Re-link*) an toàn tuyệt đối mà không đụng khóa trùng.
   - Tạo EF Core Migration `Add_HotelRatePlan_StayLength_Constraints` và áp dụng bằng `BookingHotel.DbMigrator` trên cả Host & Tenant DB.
   - Mở rộng `PricingAuditActionType` thêm `LinkRatePlan = 7`, `UnlinkRatePlan = 8`, `BulkMapRatePlans = 9`.
2. **Tầng Domain (`RoomPricingDomainService` & `PublicHotelDiscoveryDomainService`):**
   - **Tái sử dụng 100% `RoomPricingDomainService.ResolveBranchBasePrice(...)`** sẵn có (làm tròn bậc `1.000 VNĐ`) để đảm bảo giá trên Ma trận khớp tuyệt đối với Lịch giá (`RM-011`) và Trang đặt phòng (`RM-013`/`RM-015`).
   - Bổ sung `ValidateStayLengthConstraints(int? minNights, int? maxNights)` (`1..365`, `min <= max`) và `IsStayLengthSatisfied(int nights, int? minNights, int? maxNights)` trong `RoomPricingDomainService`.
   - Áp dụng `IsStayLengthSatisfied` trực tiếp trong `PublicHotelDiscoveryDomainService` (điểm nguồn duy nhất được cả `PublicHotelAppService` và `CustomerBookingAppService` dùng chung).
3. **Tầng Application & HttpApi (`ManagerRateAppService` / `ManagerRateController`):**
   - Bổ sung 5 endpoint tập trung dưới `/api/app/manager/rooms/pricing/mappings`:
     - `GET /mappings?hotelId=...`: lấy ma trận `RoomTypes × RatePlans`, các liên kết `HotelRatePlan` hiện có, giá hiệu lực, cờ `isCustomPrice`, `minNights`, `maxNights`, và thống kê 4 KPI.
     - `PUT /mappings/cell`: gắn mới hoặc cập nhật đơn lẻ `(hotelId, roomTypeId, ratePlanId, isActive, useAutoPrice, customBasePrice?, minNights?, maxNights?)`.
     - `DELETE /mappings/cell?hotelId=...&roomTypeId=...&ratePlanId=...`: gỡ liên kết (xóa mềm `HotelRatePlan`), bảo toàn snapshot đơn cũ (`BR-004`).
     - `POST /mappings/bulk-upsert`: gắn/cập nhật hàng loạt `roomTypeIds × ratePlanIds` với `overwriteExisting` mặc định `false` (`Q2`), trả về `createdCount`, `updatedCount`, `skippedCount`.
     - `POST /mappings/bulk-toggle`: bật hoặc tắt mở bán hàng loạt theo `roomTypeId` (cả hàng) hoặc `ratePlanId` (cả cột).
   - Mọi thao tác đều kiểm tra `CheckHotelManagerAccessAsync(hotelId)` (`UserHotelAssignment`), ghi `PricingAuditLog` và tự động phát `RealtimeEventType.HotelRatePlanUpdated` qua `PublishHotelRealtimeAsync` (`RM-029`).
4. **Thực thi `MinNights` / `MaxNights` cho Khách hàng (`Q3`):**
   - `PublicHotelAppService.GetDetailAsync`: lọc các gói giá có `HotelRatePlan` thỏa mãn `IsStayLengthSatisfied(nights, minNights, maxNights)` (khi khách tìm theo khoảng ngày) và trả thêm `MinNights`/`MaxNights` trên DTO nếu cần hiển thị.
   - `CustomerBookingAppService.CreateBookingAsync`: xác thực số đêm đặt phòng thỏa mãn `MinNights`/`MaxNights` của `HotelRatePlan`, ném `BusinessException("BookingHotel:RatePlanStayLengthNotMet")` nếu vi phạm.
5. **Giao diện 2 Tab trên `/manager/rates` (`Q1`):**
   - Nâng cấp `RatesManagementComponent` có **2 tab rõ ràng** ngay trên header:
     - **Tab 1: `Liên kết Gói giá & Hạng phòng`** (`BhRatePlanMappingMatrixComponent`): 4 thẻ KPI, thanh tìm kiếm + lọc trạng thái (`<bh-searchable-select>`), nút **Gắn hàng loạt**, bảng ma trận `Hạng phòng × Gói giá` cố định cột trái Hạng phòng, nút bật/tắt hàng loạt theo hàng/cột, modal cấu hình từng ô, modal gắn hàng loạt (mặc định `overwriteExisting = false` + checkbox ghi đè theo `Q2`), hộp thoại xác nhận gỡ liên kết (`BhConfirmService`), và nút *"Lịch giá"* chuyển thẳng sang Tab 2 chọn đúng cặp `(RoomTypeId, RatePlanId)`.
     - **Tab 2: `Lịch giá theo ngày`** (`RM-011`): giữ nguyên 100% tính năng lịch giá, ghi đè ngày, điều chỉnh hàng loạt và Audit Log hiện có.
   - Tích hợp `bindRealtimeRefresh([RealtimeModules.Pricing], ...)` trên `BhRatePlanMappingMatrixComponent` (bảo vệ modal đang mở theo `BR-004` của `RM-029`).

---

## 2. Kiểm Tra Hiến Pháp Dự Án (Constitution Check)

- **Backend-Authoritative:** 100% tính toán giá hiệu lực, kiểm tra `MinNights`/`MaxNights`, kiểm tra `UserHotelAssignment`, ghi `PricingAuditLog` và phát SignalR diễn ra tại Backend.
- **Zero Mock Data & Zero Hardcoded Text:** 100% dữ liệu thật từ DB; toàn bộ nhãn UI, tiêu đề modal, trạng thái, lỗi validate khai báo song ngữ tại `vi.json`, `en.json` và đồng bộ `fallback-localizations.ts` qua `npm run sync:i18n`.
- **Zero Native `<select>` / `<input type="date">`:** Mọi bộ lọc dùng `<bh-searchable-select>`.
- **Concept màu sắc Hotel Manager:** Tuân thủ bảng màu `#00FFFF` (Cyan) / `#000000` (Đen) / nền sáng sạch đồng nhất với `/manager/rates`.

---

## 3. Kế Hoạch Thay Đổi Chi Tiết Theo Tầng (File-Level Architecture Plan)

### 3.1. Backend — Domain, EF Core & Migration

| File mới / chỉnh sửa | Trách nhiệm |
|---|---|
| `src/BookingHotel.Domain.Shared/Rooms/PricingEnums.cs` | Bổ sung `PricingAuditActionType`: `LinkRatePlan = 7`, `UnlinkRatePlan = 8`, `BulkMapRatePlans = 9`. |
| `src/BookingHotel.Domain/Rooms/HotelRatePlan.cs` | Thêm `MinNights` (`int?`), `MaxNights` (`int?`) và cập nhật constructor. |
| `src/BookingHotel.Domain/Rooms/RoomPricingDomainService.cs` | Thêm `CalculateEffectiveRatePlanBasePrice`, `ValidateStayLengthConstraints`, `IsStayLengthSatisfied`. |
| `src/BookingHotel.EntityFrameworkCore/EntityFrameworkCore/BookingHotelDbContext.cs` | Cấu hình cột `MinNights`, `MaxNights` trên `HotelRatePlan`. |
| `src/BookingHotel.EntityFrameworkCore/Migrations/*Add_HotelRatePlan_StayLength_Constraints.cs` | EF Core Migration thêm 2 cột nullable `MinNights`, `MaxNights` vào `AppHotelRatePlans` + chạy `DbMigrator`. |

### 3.2. Backend — Application.Contracts, Application & HttpApi

| File mới / chỉnh sửa | Trách nhiệm |
|---|---|
| `src/BookingHotel.Application.Contracts/Manager/Rooms/RatePlanMappingDtos.cs` | Định nghĩa `RatePlanMappingMatrixDto`, `RatePlanMappingRoomTypeRowDto`, `RatePlanMappingPlanColDto`, `RatePlanMappingCellDto`, `UpsertRatePlanMappingCellDto`, `BulkUpsertRatePlanMappingsDto`, `BulkUpsertRatePlanMappingsResultDto`, `BulkToggleRatePlanMappingsDto`. |
| `src/BookingHotel.Application.Contracts/Manager/Rooms/IManagerRateAppService.cs` | Khai báo 5 phương thức mapping (`GetRatePlanMappingMatrixAsync`, `UpsertRatePlanMappingCellAsync`, `DeleteRatePlanMappingCellAsync`, `BulkUpsertRatePlanMappingsAsync`, `BulkToggleRatePlanMappingsAsync`). |
| `src/BookingHotel.Application/Manager/Rooms/ManagerRateAppService.cs` | Triển khai 5 phương thức mapping có kiểm tra `CheckHotelManagerAccessAsync`, `ValidateStayLengthConstraints`, ghi `PricingAuditLog` và tự động phát SignalR `HotelRatePlanUpdated`. |
| `src/BookingHotel.HttpApi/Controllers/Manager/ManagerRateController.cs` | Ánh xạ 5 REST endpoint dưới `/api/app/manager/rooms/pricing/mappings`. |
| `src/BookingHotel.Application/PublicHotels/PublicHotelAppService.cs` | Áp dụng lọc `IsStayLengthSatisfied(nights, hp.MinNights, hp.MaxNights)` khi hiển thị danh sách gói giá mở bán của hạng phòng. |
| `src/BookingHotel.Application/PublicBookings/CustomerBookingAppService.cs` | Xác thực `IsStayLengthSatisfied` trước khi tạo đơn Booking (chặn đặt nếu không đạt `MinNights`/`MaxNights`). |

### 3.3. Frontend (Angular 22)

| File mới / chỉnh sửa | Trách nhiệm |
|---|---|
| `angular/src/app/admin/services/manager/manager-rate.service.ts` | Thêm TypeScript DTOs & 5 API methods (`getMappingMatrix`, `upsertMappingCell`, `deleteMappingCell`, `bulkUpsertMappings`, `bulkToggleMappings`). |
| `angular/src/app/admin/manager/rates/components/rate-plan-mapping-matrix/rate-plan-mapping-matrix.component.ts` | Component Ma trận `Hạng phòng × Gói giá`: 4 KPI, lọc (`<bh-searchable-select>`), bảng ma trận cố định cột trái, toggle đơn/hàng/cột, modal cấu hình ô, modal gắn hàng loạt (`overwriteExisting = false` mặc định), gỡ liên kết (`BhConfirmService`), nút nhảy Lịch giá, SignalR `bindRealtimeRefresh`. |
| `angular/src/app/admin/manager/rates/rates-management.component.ts` / `.html` / `.scss` | Bổ sung thanh chuyển **2 tab** (`Liên kết Gói giá & Hạng phòng` / `Lịch giá theo ngày`) và hàm `openCalendarForMapping(roomTypeId, ratePlanId)`. |
| `src/BookingHotel.Domain.Shared/Localization/BookingHotel/{vi,en}.json` | Bổ sung toàn bộ khóa `Manager:RateMapping:*` và chạy `npm run sync:i18n`. |

---

## 4. Chiến Lược Kiểm Thử & Xác Minh (Verification Plan)

1. **Backend Unit Tests (`BookingHotel.Domain.Tests`):**
   - `RatePlanMappingDomainServiceTests`: kiểm tra `CalculateEffectiveRatePlanBasePrice` (auto positive/negative %, custom override, clamp ≥ 0), `ValidateStayLengthConstraints` (valid, `min > max`, `<= 0`, `> 365`) và `IsStayLengthSatisfied`.
2. **Frontend Unit Tests (Angular Vitest):**
   - `manager-rate.service.spec.ts` (hoặc `rate-plan-mapping-matrix.component.spec.ts`): kiểm tra gọi đúng 5 endpoint mapping và logic tính giá xem trước / filter ma trận.
3. **Migration, Build & Live Smoke Test:**
   - Chạy `dotnet ef migrations add Add_HotelRatePlan_StayLength_Constraints` & `BookingHotel.DbMigrator` (Host & Tenant).
   - `dotnet build` (`BookingHotel.HttpApi.Host`, `BookingHotel.Domain.Tests`) → **0 Errors, 0 Warnings**.
   - `dotnet test` → **100% PASS**.
   - `npx ngc -p tsconfig.app.json --noEmit` → **0 Errors**, Angular Vitest → **100% PASS**.
   - Khởi động lại `BookingHotel.HttpApi.Host` với DLL mới.

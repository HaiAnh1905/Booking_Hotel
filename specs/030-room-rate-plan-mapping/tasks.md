# Danh Sách Tác Vụ Triển Khai: Quản Lý Liên Kết Gói Giá Với Hạng Phòng (RM-030)

**Nhánh / Thư mục tính năng:** `030-room-rate-plan-mapping`  
**Đặc tả:** [spec.md](./spec.md) | **Kế hoạch:** [plan.md](./plan.md)  
**Tổng số tác vụ:** 16 tasks (`T001`–`T016`)

---

## Phase 1 — Domain, EF Core & Migration (`Q3`)

- [x] **T001** [P] Cập nhật `src/BookingHotel.Domain.Shared/Rooms/PricingEnums.cs` bổ sung `PricingAuditActionType`: `LinkRatePlan = 7`, `UnlinkRatePlan = 8`, `BulkMapRatePlans = 9`.
- [x] **T002** [P] Mở rộng `src/BookingHotel.Domain/Rooms/HotelRatePlan.cs` thêm `MinNights` (`int?`) & `MaxNights` (`int?`) và cập nhật `BookingHotelDbContext.cs`.
- [x] **T003** Mở rộng `src/BookingHotel.Domain/Rooms/RoomPricingDomainService.cs` thêm `ValidateStayLengthConstraints` và `IsStayLengthSatisfied` (tái sử dụng `ResolveBranchBasePrice` sẵn có làm nguồn tính giá duy nhất).
- [x] **T004** Tạo EF Core Migration `Add_HotelRatePlan_StayLength_Constraints` và chạy `BookingHotel.DbMigrator` cập nhật CSDL Host & Tenant.

---

## Phase 2 — Backend APIs & Customer Enforcement

- [x] **T005** [P] Tạo `src/BookingHotel.Application.Contracts/Manager/Rooms/RatePlanMappingDtos.cs` và bổ sung 5 phương thức vào `IManagerRateAppService.cs`.
- [x] **T006** [US1][US2][US3] Triển khai 5 phương thức trong `src/BookingHotel.Application/Manager/Rooms/ManagerRateAppService.cs`:
  - `GetRatePlanMappingMatrixAsync(Guid hotelId)` (4 KPI + ma trận `RoomTypes × RatePlans`)
  - `UpsertRatePlanMappingCellAsync(UpsertRatePlanMappingCellDto input)`
  - `DeleteRatePlanMappingCellAsync(Guid hotelId, Guid roomTypeId, Guid ratePlanId)` (soft delete, giữ snapshot đơn cũ)
  - `BulkUpsertRatePlanMappingsAsync(BulkUpsertRatePlanMappingsDto input)` (`overwriteExisting` mặc định `false` theo `Q2`)
  - `BulkToggleRatePlanMappingsAsync(BulkToggleRatePlanMappingsDto input)` (bật/tắt theo hàng hoặc cột)
  Tất cả đều kiểm tra `CheckHotelManagerAccessAsync`, ghi `PricingAuditLog` và phát SignalR `HotelRatePlanUpdated` (`RM-029`).
- [x] **T007** Ánh xạ 5 REST endpoint dưới `/api/app/manager/rooms/pricing/mappings` trong `src/BookingHotel.HttpApi/Controllers/Manager/ManagerRateController.cs`.
- [x] **T008** [US2] Áp dụng ràng buộc `MinNights` / `MaxNights` (`Q3`) trực tiếp trong `PublicHotelDiscoveryDomainService.cs` (tự động bao phủ cả `PublicHotelAppService` `/hotels/:id` lẫn `CustomerBookingAppService` khi tạo booking).

---

## Phase 3 — Angular Service & Ma Trận Liên Kết (`Q1`, `Q2`)

- [x] **T009** [P] Mở rộng `angular/src/app/admin/services/manager/manager-rate.service.ts` bổ sung TypeScript DTOs và 5 phương thức gọi API `/api/app/manager/rooms/pricing/mappings`.
- [x] **T010** [US1][US2][US3] Xây dựng component `angular/src/app/admin/manager/rates/components/rate-plan-mapping-matrix/rate-plan-mapping-matrix.component.ts` (standalone, OnPush):
  - 4 thẻ KPI (`Tổng cặp`, `Đang mở bán`, `Tạm tắt`, `Chưa liên kết`), thanh tìm kiếm & lọc trạng thái (`<bh-searchable-select>`, 0 thẻ `<select>` thuần).
  - Bảng Ma trận `Hạng phòng × Gói giá` cố định cột trái Hạng phòng, hiển thị giá hiệu lực, nhãn Tự động / Giá riêng, nhãn `Min–Max đêm`, nút bật/tắt nhanh, nút nhảy sang Lịch giá, và nút bật/tắt hàng loạt theo hàng/cột.
  - Modal chỉnh sửa từng ô (chế độ Tự động vs Giá riêng có xem trước giá thực, bật/tắt mở bán, `MinNights`/`MaxNights`, nút Gỡ liên kết có xác nhận `BhConfirmService`).
  - Modal **Gắn hàng loạt** (chọn nhiều Hạng phòng × nhiều Gói giá, chế độ giá Tự động / Cố định, `MinNights`/`MaxNights`, checkbox *"Ghi đè liên kết đã có"* mặc định `false` theo `Q2`).
  - Tích hợp `bindRealtimeRefresh([RealtimeModules.Pricing], ...)` (bảo vệ modal đang mở).
- [x] **T011** [US1] Nâng cấp `angular/src/app/admin/manager/rates/rates-management.component.ts` / `.html` / `.scss` sang giao diện **2 tab** (`Q1`):
  - Tab 1: `Liên kết Gói giá & Hạng phòng` (`<bh-rate-plan-mapping-matrix>`)
  - Tab 2: `Lịch giá theo ngày` (`RM-011`)
  - Hỗ trợ `openCalendarForMapping({ roomTypeId, ratePlanId })` chuyển thẳng từ ô ma trận sang Tab 2 chọn đúng cặp đó.

---

## Phase 4 — Đa Ngôn Ngữ (i18n VI/EN) & Kiểm Thử Tự Động

- [x] **T012** [P] Bổ sung toàn bộ khóa `Manager:RateMapping:*` và `BookingHotel:RatePlanStayLengthNotMet` / `BookingHotel:InvalidStayLengthConstraint` vào `vi.json` & `en.json`, sau đó chạy `npm run sync:i18n`.
- [x] **T013** [P] Viết Backend Unit Tests `test/BookingHotel.Domain.Tests/Rooms/RatePlanMappingDomainServiceTests.cs` (kiểm tra `CalculateEffectiveRatePlanBasePrice`, `ValidateStayLengthConstraints`, `IsStayLengthSatisfied`).
- [x] **T014** [P] Viết Angular Vitest Tests `angular/src/app/admin/services/manager/manager-rate.service.spec.ts` kiểm tra 5 API mapping endpoints.

---

## Phase 5 — Build, Verification & Cập Nhật Roadmap

- [x] **T015** Kiểm chứng toàn diện:
  - `dotnet build` (`BookingHotel.HttpApi.Host`, `BookingHotel.Domain.Tests`) → 0 Errors, 0 Warnings.
  - `dotnet test` (`RatePlanMappingDomainServiceTests`) → 100% PASS.
  - `npx ngc -p tsconfig.app.json --noEmit` → 0 Errors; Angular Vitest → 100% PASS.
  - Khởi động lại `BookingHotel.HttpApi.Host` trên `https://localhost:44386`.
- [x] **T016** Cập nhật `docs/roadmap.md` đánh dấu `RM-030` → `xong` kèm biên bản kiểm chứng.

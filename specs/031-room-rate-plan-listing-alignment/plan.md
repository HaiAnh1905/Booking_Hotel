# Kế Hoạch Triển Khai Kỹ Thuật: Điều Chỉnh & Đồng Bộ Danh Sách Hạng Phòng và Gói Giá Theo RM-030 (RM-031)

**Nhánh / Thư mục tính năng:** `031-room-rate-plan-listing-alignment`  
**Ngày lập:** 2026-12-15  
**Đặc tả nguồn:** [spec.md](./spec.md)  
**Trạng thái Spec:** Clarified (`Q1`–`Q2`)  

---

## 1. Tóm Tắt Kiến Trúc (Technical Context & Architecture)

**RM-031** không thay đổi schema CSDL (0 EF Core Migration mới), tập trung đồng bộ 100% logic truy vấn và hiển thị **Danh sách Hạng phòng & Gói giá** theo mô hình liên kết tường minh `HotelRatePlan` từ `RM-030`:

1. **Khách hàng (`/hotels/:id` & `/hotels`) — `PublicHotelDiscoveryDomainService` & `PublicHotelAppService` (`Q1`, `Q2`):**
   - Trong `PublicHotelDiscoveryDomainService.BuildRatePlanQuotes`:
     - Đổi `branchConfig?.IsActive ?? true` thành **chỉ nhận `branchConfig != null && branchConfig.IsActive`** (`Q1`).
     - Loại bỏ khối fallback `if (quotes.Count == 0 && roomType.BasePrice > 0m)` để tuân thủ chặt liên kết tường minh (`Q1`).
     - Giữ kiểm tra `_pricingDomainService.IsStayLengthSatisfied(stayWindow.Nights, branchConfig.MinNights, branchConfig.MaxNights)` ẩn gói không thỏa số đêm (`Q2`).
     - Bổ sung `MinNights` & `MaxNights` vào `PublicRatePlanQuoteResult` và `PublicRatePlanQuoteDto`.
   - Trong `PublicHotelAppService.GetDetailAsync`:
     - Bỏ qua các `RoomType` có `quotes.Count == 0` để ẩn hạng phòng chưa có gói giá mở bán nào khỏi danh sách đặt trên `/hotels/:id` (`Q1`).
   - Trong Angular `hotel-detail.component`: hiển thị nhãn điều kiện số đêm (`≥ X đêm` / `≤ Y đêm` / `X–Y đêm`) song ngữ VI/EN trên từng lựa chọn gói giá khi có `minNights`/`maxNights`.
2. **Tab 2 Lịch giá theo ngày (`/manager/rates`) — `ManagerRateAppService` & `RatesManagementComponent`:**
   - `ManagerRateAppService.GetPricingContextAsync`: chỉ trả về các `RatePlan` đã có bản ghi `HotelRatePlan` (`branchConfig != null`) cho `(hotelId, roomTypeId)`, đồng thời bổ sung `MinNights?` và `MaxNights?` vào `RoomRatePlanItemDto`.
   - Trong `rates-management.component.html`: hiển thị nhãn `MinNights`/`MaxNights` trên thẻ gói giá; khi `ratePlans().length === 0` hiển thị Empty State thân thiện kèm nút **1-click chuyển về Tab 1 (`activeTab.set('mappings')`)**.
3. **Danh mục Hạng phòng (`/manager/rooms`) — `ManagerRoomAppService` & `RoomListComponent`:**
   - Bổ sung `LinkedRatePlansCount` và `ActiveRatePlansCount` vào `RoomTypeDto` (resolve `IRepository<HotelRatePlan, Guid>` & `IRepository<RatePlan, Guid>` qua `LazyServiceProvider?.LazyGetService<...>()` trong `GetRoomTypesAsync` để không làm đổi chữ ký constructor của `ManagerRoomAppService` và không gãy test hiện hữu).
   - Trên `/manager/rooms`: hiển thị badge số gói giá liên kết/mở bán trên từng Hạng phòng (ví dụ `2/3 gói đang mở bán` hoặc cảnh báo nhẹ *"Chưa liên kết gói giá"*) kèm nút nhảy nhanh sang `/manager/rates`.
4. **Danh mục Gói giá Chuỗi (`/tenant/rate-plans`) — `TenantRatePlanAppService` & `TenantRatePlansComponent`:**
   - Bổ sung `LinkedHotelsCount`, `LinkedRoomTypesCount` và `ActiveMappingsCount` vào `RatePlanDto` (tính từ `_hotelRatePlanRepository` trong `GetListAsync`).
   - Trên `/tenant/rate-plans`: hiển thị thống kê gọn gàng số chi nhánh & số hạng phòng đang liên kết/mở bán trên mỗi Gói giá chuỗi.

---

## 2. Kiểm Tra Hiến Pháp Dự Án (Constitution Check)

- **Backend-Authoritative:** 100% quy tắc liên kết tường minh, lọc `MinNights`/`MaxNights` và tính số lượng liên kết diễn ra ở Backend.
- **Zero Mock Data & Zero Hardcoded Text:** 100% khóa nhãn mới khai báo song ngữ tại `vi.json`, `en.json` và đồng bộ `fallback-localizations.ts` qua `npm run sync:i18n`.
- **Zero Schema Migration:** Không thêm cột/bảng mới.
- **Zero Native `<select>` / `<input type="date">`:** Không thêm bất kỳ thẻ native nào.

---

## 3. Kế Hoạch Thay Đổi Chi Tiết Theo File

| Tầng | File chỉnh sửa | Thay đổi chính |
|---|---|---|
| **Domain** | `src/BookingHotel.Domain/PublicHotels/PublicHotelDiscoveryDomainService.cs` | Bỏ `?? true` và bỏ fallback Standard Base Rate; thêm `MinNights?`/`MaxNights?` vào `PublicRatePlanQuoteResult`. |
| **Contracts** | `src/BookingHotel.Application.Contracts/PublicHotels/PublicHotelDtos.cs` | Thêm `MinNights?`, `MaxNights?` vào `PublicRatePlanQuoteDto`. |
| **Contracts** | `src/BookingHotel.Application.Contracts/Manager/Rooms/ManagerPricingDtos.cs` | Thêm `MinNights?`, `MaxNights?` vào `RoomRatePlanItemDto`. |
| **Contracts** | `src/BookingHotel.Application.Contracts/Manager/Rooms/ManagerRoomDtos.cs` | Thêm `LinkedRatePlansCount`, `ActiveRatePlansCount` vào `RoomTypeDto`. |
| **Contracts** | `src/BookingHotel.Application.Contracts/Tenant/Rates/RatePlanDto.cs` | Thêm `LinkedHotelsCount`, `LinkedRoomTypesCount`, `ActiveMappingsCount` vào `RatePlanDto`. |
| **Application** | `src/BookingHotel.Application/PublicHotels/PublicHotelAppService.cs` | Ẩn `RoomType` có `quotes.Count == 0` trên `/hotels/:id`; map `MinNights`/`MaxNights`. |
| **Application** | `src/BookingHotel.Application/Manager/Rooms/ManagerRateAppService.cs` | `GetPricingContextAsync` chỉ trả về các gói giá đã liên kết (`branchConfig != null`) kèm `MinNights`/`MaxNights`. |
| **Application** | `src/BookingHotel.Application/Manager/Rooms/ManagerRoomAppService.cs` | Tính `LinkedRatePlansCount` & `ActiveRatePlansCount` trong `GetRoomTypesAsync`. |
| **Application** | `src/BookingHotel.Application/Tenant/Rates/TenantRatePlanAppService.cs` | Tính `LinkedHotelsCount`, `LinkedRoomTypesCount`, `ActiveMappingsCount` trong `GetListAsync`. |
| **Frontend** | `angular/src/app/public/hotels/hotel-detail/hotel-detail.component.html` + `public-hotel.service.ts` | Thêm `minNights`/`maxNights` vào DTO và hiển thị nhãn điều kiện đêm ở trên mỗi lựa chọn gói giá. |
| **Frontend** | `angular/src/app/admin/manager/rates/rates-management.component.html` + `manager-rate.service.ts` | Hiển thị `minNights`/`maxNights` trên thẻ gói giá Tab 2 + Empty State có nút nhảy nhanh sang Tab 1 khi chưa gắn gói giá. |
| **Frontend** | `angular/src/app/admin/manager/rooms/room-list/room-list.component.html` + `manager-room.service.ts` | Hiển thị badge `ActiveRatePlansCount / LinkedRatePlansCount` trên từng Hạng phòng + nút đi tới `/manager/rates`. |
| **Frontend** | `angular/src/app/admin/tenant/rates/tenant-rate-plans.component.html` + `tenant-rate-plan.service.ts` | Hiển thị thống kê số chi nhánh & hạng phòng đang liên kết trên từng Gói giá chuỗi. |
| **i18n & Tests** | `vi.json`, `en.json`, `fallback-localizations.ts`, `PublicHotelDiscoveryDomainServiceTests.cs` | Đồng bộ khóa VI/EN; cập nhật/bổ sung Unit Tests cho quy tắc liên kết tường minh `RM-031`. |

---

## 4. Chiến Lược Kiểm Thử & Xác Minh

1. Chạy `dotnet test` trên `BookingHotel.Domain.Tests`: cập nhật các test hiện hữu trong `PublicHotelDiscoveryDomainServiceTests.cs` (`Should_Fallback_To_Standard_Base_Rate_When_No_Active_RatePlans_Exist`, `Should_Flag_ExceedsMaxOccupancy_And_SoldOut_Correctly`, `Should_Validate_Rooms_And_Split_Occupancy_Per_Room`, và kiểm tra `Should_Isolate_Master_RatePlans_By_Tenant...` / `Should_Compute_MultiRoom_Total...`) từ hành vi fallback cũ sang quy tắc liên kết tường minh `RM-031` (`Q1`/`Q2`).
2. Build `BookingHotel.HttpApi.Host` → **0 Errors, 0 Warnings**, khởi động lại Backend trên `https://localhost:44386`.
3. Chạy `npm run sync:i18n` và `npx ngc -p tsconfig.app.json --noEmit` → **0 Errors**.

# Danh Sách Tác Vụ Triển Khai: Điều Chỉnh & Đồng Bộ Danh Sách Hạng Phòng và Gói Giá Theo RM-030 (RM-031)

**Nhánh / Thư mục tính năng:** `031-room-rate-plan-listing-alignment`  
**Đặc tả:** [spec.md](./spec.md) | **Kế hoạch:** [plan.md](./plan.md)  
**Tổng số tác vụ:** 12 tasks (`T001`–`T012`)

---

## Phase 1 — Backend Domain & Public Discovery Alignment (`Q1`, `Q2`)

- [x] **T001** [US1] Cập nhật `src/BookingHotel.Domain/PublicHotels/PublicHotelDiscoveryDomainService.cs`:
  - Chuyển sang quy tắc liên kết tường minh (`branchConfig != null && branchConfig.IsActive`), loại bỏ `?? true` và khối fallback Standard Base Rate (`Q1`).
  - Giữ ẩn gói giá không thỏa `IsStayLengthSatisfied` (`Q2`).
  - Thêm `MinNights?` & `MaxNights?` vào `PublicRatePlanQuoteResult`.
- [x] **T002** [US1] Cập nhật `PublicHotelDtos.cs` (`MinNights?`, `MaxNights?` trên `PublicRatePlanQuoteDto`) và `PublicHotelAppService.cs` (ẩn các `RoomType` có `quotes.Count == 0` khỏi danh sách đặt trên `/hotels/:id`, map `MinNights`/`MaxNights`; xác minh `/hotels` `GetListAsync` vẫn tính giá khởi điểm nhất quán theo các gói đã liên kết).

---

## Phase 2 — Backend Manager & Tenant Listing Statistics

- [x] **T003** [US2] Cập nhật `ManagerPricingDtos.cs` (`MinNights?`, `MaxNights?` trên `RoomRatePlanItemDto`) và `ManagerRateAppService.cs` (`GetPricingContextAsync` chỉ trả về các gói giá đã có bản ghi `HotelRatePlan` cho `(hotelId, roomTypeId)` kèm `MinNights`/`MaxNights`).
- [x] **T004** [P] [US3] Cập nhật `ManagerRoomDtos.cs` (`LinkedRatePlansCount`, `ActiveRatePlansCount` trên `RoomTypeDto`) và `ManagerRoomAppService.cs` (resolve `IRepository<HotelRatePlan, Guid>` & `IRepository<RatePlan, Guid>` qua `LazyServiceProvider?.LazyGetService<...>()` trong `GetRoomTypesAsync` để giữ nguyên chữ ký constructor).
- [x] **T005** [P] [US3] Cập nhật `RatePlanDto.cs` (`LinkedHotelsCount`, `LinkedRoomTypesCount`, `ActiveMappingsCount`) và `TenantRatePlanAppService.cs` (`GetListAsync` tính thống kê sử dụng từ `_hotelRatePlanRepository`).

---

## Phase 3 — Frontend UI Alignment (Customer, Manager Rates, Manager Rooms, Tenant Rates)

- [x] **T006** [P] [US1] Cập nhật `public-hotel.service.ts` & `hotel-detail.component.html` hiển thị nhãn điều kiện số đêm (`MinNights` / `MaxNights`) trên từng lựa chọn gói giá.
- [x] **T007** [P] [US2] Cập nhật `manager-rate.service.ts` & `rates-management.component.html` (Tab 2): hiển thị badge `MinNights`/`MaxNights` trên thẻ gói giá và hiển thị Empty State có nút 1-click chuyển sang Tab 1 (`activeTab.set('mappings')`) khi hạng phòng chưa gắn gói giá nào.
- [x] **T008** [P] [US3] Cập nhật `manager-room.service.ts` & `room-list.component.html` (`/manager/rooms`): hiển thị badge số gói giá liên kết/mở bán trên từng Hạng phòng (kèm nút lối tắt sang `/manager/rates`).
- [x] **T009** [P] [US3] Cập nhật `tenant-rate-plan.service.ts` & `tenant-rate-plans.component.html` (`/tenant/rate-plans`): hiển thị thống kê số chi nhánh & hạng phòng đang liên kết/mở bán cho từng Gói giá chuỗi.

---

## Phase 4 — Đa Ngôn Ngữ, Kiểm Thử & Xác Minh

- [x] **T010** [P] Bổ sung các khóa song ngữ VI/EN mới vào `vi.json` & `en.json` và chạy `npm run sync:i18n`.
- [x] **T011** Cập nhật & chạy `BookingHotel.Domain.Tests` (`PublicHotelDiscoveryDomainServiceTests.cs`: đổi `Should_Fallback_To_Standard_Base_Rate_When_No_Active_RatePlans_Exist` sang khẳng định `quotes.ShouldBeEmpty()` khi chưa liên kết tường minh, bổ sung dữ liệu `RatePlan` + `HotelRatePlan` cho `Should_Flag_ExceedsMaxOccupancy_And_SoldOut_Correctly` & `Should_Validate_Rooms_And_Split_Occupancy_Per_Room`, đồng thời thêm test kiểm tra ẩn gói không đạt `MinNights`/`MaxNights`).
- [x] **T012** Build `BookingHotel.HttpApi.Host` (0 Errors, 0 Warnings), chạy `npx ngc -p tsconfig.app.json --noEmit` (0 Errors), khởi động lại Backend server và cập nhật `docs/roadmap.md` (`RM-031` → `xong`).

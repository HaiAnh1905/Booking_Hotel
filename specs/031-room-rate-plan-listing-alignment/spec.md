# Đặc Tả Chức Năng: Điều Chỉnh & Đồng Bộ Danh Sách Hạng Phòng và Gói Giá Theo RM-030 (RM-031)

**Nhánh / Thư mục tính năng:** `031-room-rate-plan-listing-alignment`  
**Ngày tạo:** 2026-12-15  
**Trạng thái:** Clarified — Ready for Planning  
**Mã Roadmap:** `RM-031`  
**Wave:** Wave 1 — Vận hành nâng cao (All-in-One OTA + Integrated PMS)  
**Module:** Pricing & Discovery Alignment (`PublicHotels`, `ManagerRates`, `ManagerRooms`, `TenantRates`)  
**Priority:** P1  
**Nguồn yêu cầu:** `/speckit.specify RM-031` (dựa trên `docs/roadmap.md#RM-031`, đồng bộ toàn bộ danh sách Hạng phòng & Gói giá theo chuẩn liên kết tường minh `RM-030`)

---

## 1. Tổng quan (Overview)

### 1.1. Mục tiêu

Sau khi triển khai **RM-030 (Ma trận Liên kết Gói giá với Hạng phòng)**, hệ thống đã có cơ chế quản trị tường minh 3 trạng thái cho từng cặp `(Hạng phòng × Gói giá)`: **Chưa liên kết** (không có `HotelRatePlan`), **Đang mở bán** (`IsActive = true`), và **Tạm tắt** (`IsActive = false`) kèm điều kiện `MinNights` / `MaxNights`.

Tuy nhiên, các màn hình và dịch vụ cũ (`RM-009`, `RM-010`, `RM-011`, `RM-013`) vẫn đang vận hành theo giả định cũ (*mặc định mọi gói giá chuỗi đều tự mở bán ngầm `branchConfig?.IsActive ?? true` dù chưa từng được liên kết*), dẫn tới sự bất nhất:
- Hotel Manager vào **Tab 1 (Ma trận liên kết `RM-030`)** thấy gói giá đang ở trạng thái **Chưa liên kết** (hoặc vừa bấm **Gỡ liên kết**), nhưng khách mở `/hotels/:id` vẫn thấy gói giá đó đang mở bán.
- Vào **Tab 2 (Lịch giá theo ngày `/manager/rates`)** vẫn hiện lẫn lộn cả các gói giá chưa liên kết với trạng thái mặc định bật.
- Ở **Quản lý Buồng phòng (`/manager/rooms`)** và **Gói giá chuỗi (`/tenant/rate-plans`)**, người quản trị không biết mỗi hạng phòng đang có bao nhiêu gói giá liên kết/mở bán hay mỗi gói giá chuỗi đang được bao nhiêu cơ sở/hạng phòng sử dụng.

**RM-031** đồng bộ nhất quán toàn bộ luồng truy vấn & hiển thị **Danh sách Hạng phòng & Gói giá** trên 4 điểm chạm chính:

1. **Trang Chi tiết Khách sạn (`/hotels/:id`) & `PublicHotelDiscoveryDomainService`**:
   - Chuyển sang quy tắc **Liên kết Tường minh (Explicit Mapping Only)**: chỉ mở bán các cặp `(Hạng phòng × Gói giá)` **có bản ghi `HotelRatePlan` tồn tại và `IsActive == true`** (không tự mở bán ngầm khi `branchConfig == null`).
   - Hiển thị rõ điều kiện `MinNights` / `MaxNights` (nếu có) và chính sách gói giá (ăn sáng, hoàn hủy) trong bảng lựa chọn phòng trên `/hotels/:id` theo phong cách OTA.
   - Bổ sung phương án hiển thị rõ ràng nếu cơ sở có hạng phòng đang không có gói giá nào mở bán (hoặc lọc sạch để khách không gặp hạng phòng không đặt được).
2. **Tab Lịch giá theo ngày (`/manager/rates`, `RM-011`)**:
   - `ManagerRateAppService.GetPricingContextAsync` chỉ trả về danh sách các gói giá **đã liên kết (`HotelRatePlan` tồn tại)** cho Hạng phòng đang chọn, hiển thị rõ badge `MinNights`/`MaxNights` và chế độ giá (*Tự động* / *Giá riêng*).
   - Nếu Hạng phòng chưa được liên kết gói giá nào, hiển thị Empty State thân thiện kèm nút **Chuyển sang Tab Liên kết Gói giá (`RM-030`)** chỉ bằng 1 click.
3. **Danh mục Hạng phòng (`/manager/rooms`, `RM-010`)**:
   - Hiển thị cột/badge tóm tắt số lượng gói giá đang liên kết & đang mở bán trên từng Hạng phòng (ví dụ: `2/3 gói đang mở bán` hoặc `Chưa liên kết gói giá`), kèm nút lối tắt mở thẳng sang `/manager/rates` (Tab Ma trận Liên kết).
4. **Danh mục Gói giá Chuỗi (`/tenant/rate-plans`, `RM-009`)**:
   - Hiển thị thống kê số lượng chi nhánh & hạng phòng đang liên kết (`linkedHotelCount`, `linkedRoomTypeCount`, `activeMappingCount`) trên mỗi thẻ/dòng Gói giá chuỗi để Tenant Admin đánh giá tác động trước khi sửa hoặc ngừng mở bán.

### 1.2. Phạm vi rõ ràng (Scope Boundaries)

- **Trong phạm vi (In-Scope):**
  - Cập nhật quy tắc lọc liên kết tường minh (`branchConfig != null && branchConfig.IsActive`) trong `PublicHotelDiscoveryDomainService` (tự động bao phủ cả `PublicHotelAppService` `/hotels/:id`, `/hotels` giá thấp nhất, và `CustomerBookingAppService` `RM-015`).
  - Bổ sung `MinNights?` & `MaxNights?` vào `PublicRatePlanQuoteResult` / `PublicRoomRateOptionDto` và hiển thị nhãn rõ ràng trên `/hotels/:id`.
  - Cập nhật `ManagerRateAppService.GetPricingContextAsync` chỉ trả về các gói giá đã liên kết với Hạng phòng đang chọn (kèm `MinNights?`, `MaxNights?`, `IsCustomPrice`) + Empty State chuyển nhanh sang Tab 1 trong `rates-management.component`.
  - Bổ sung trường thống kê liên kết (`LinkedRatePlansCount`, `ActiveRatePlansCount`) vào `RoomTypeDto` (`ManagerRoomAppService`) và hiển thị trên `/manager/rooms`.
  - Bổ sung trường thống kê sử dụng (`LinkedHotelsCount`, `LinkedRoomTypesCount`, `ActiveMappingsCount`) vào `RatePlanDto` (`TenantRatePlanAppService`) và hiển thị trên `/tenant/rate-plans`.
  - Song ngữ VI/EN (`vi.json`, `en.json`, `fallback-localizations.ts`) và kiểm thử tự động Backend + Angular.
- **Ngoài phạm vi (Out-of-Scope):**
  - Thay đổi schema CSDL (0 EF Core Migration mới — tái sử dụng hoàn toàn `HotelRatePlan` từ `RM-030`).
  - Thay đổi logic đặt phòng cốt lõi, thanh toán (`RM-016`) hay công thức tính giá (`ResolveBranchBasePrice`).

### 1.3. Nguyên tắc nghiệp vụ cốt lõi (Business Rules)

- **BR-001 (Liên Kết Tường Minh — Explicit Mapping Only):**
  - Trên toàn hệ thống (Khách hàng & Quản trị giá), một gói giá chuỗi (`RatePlan`) **chỉ có hiệu lực với một Hạng phòng (`RoomType`)** khi tồn tại bản ghi `HotelRatePlan(HotelId, RoomTypeId, RatePlanId)` chưa bị xóa mềm.
  - Gói giá mới tạo ở cấp chuỗi (`RM-009`) hoặc vừa bị gỡ liên kết (`RM-030`) sẽ ở trạng thái **Chưa liên kết** tại các chi nhánh, **tuyệt đối không tự động mở bán ngầm** cho khách hàng.
- **BR-002 (Liên Kết Tường Minh & Ẩn Hạng Phòng Chưa Mở Bán — `Q1`, `Q2`):**
  - Một Hạng phòng chỉ hiển thị để khách đặt trên `/hotels/:id` khi có **≥ 1 gói giá liên kết đang mở bán (`HotelRatePlan` tồn tại & `IsActive = true`)** và thỏa điều kiện `MinNights` / `MaxNights` của số đêm khách đang tìm kiếm.
  - Không fallback sang giá tiêu chuẩn ngầm khi chưa có gói giá liên kết nào (`Q1`); các gói giá không thỏa `MinNights` / `MaxNights` được ẩn khỏi danh sách lựa chọn cho khoảng ngày đó (`Q2`).
  - Các hạng phòng chưa có gói giá mở bán nào sẽ được ẩn khỏi danh sách đặt trên `/hotels/:id` (và không tính vào giá khởi điểm của khách sạn trên `/hotels`).
- **BR-003 (Nhất Quán Tab 1 & Tab 2 tại `/manager/rates`):**
  - Tab 2 (**Lịch giá theo ngày**) chỉ hiển thị các gói giá **đã liên kết** với Hạng phòng đang chọn (bao gồm cả gói đang *Đang mở bán* và *Tạm tắt* để Manager vẫn xem/sửa được lịch giá trước khi bật mở bán lại).
  - Các gói *Chưa liên kết* chỉ được gắn mới tại Tab 1 (**Liên kết Gói giá & Hạng phòng**).
- **BR-004 (Minh Bạch Thống Kê Liên Kết ở Quản Lý Phòng & Chuỗi):**
  - Trên `/manager/rooms`: mỗi Hạng phòng hiển thị rõ `ActiveRatePlansCount / LinkedRatePlansCount` (ví dụ `2/3 gói đang mở bán`); nếu `LinkedRatePlansCount == 0` hiển thị cảnh báo nhẹ *"Chưa liên kết gói giá"* kèm nút nhảy sang `/manager/rates`.
  - Trên `/tenant/rate-plans`: mỗi Gói giá chuỗi hiển thị số chi nhánh và tổng số cặp `(Hạng phòng × Gói giá)` đang liên kết / đang mở bán trong phạm vi `CurrentTenant.Id`.

---

## Clarifications

### Session 2026-12-15

- **Q1:** Nếu một Hạng phòng chưa có gói giá nào được liên kết & bật mở bán, trang `/hotels/:id` xử lý thế nào? → **A:** Tuân thủ chặt liên kết tường minh `RM-030` — **không fallback ngầm**, chỉ mở bán các cặp đã liên kết & đang bật (`HotelRatePlan` tồn tại & `IsActive = true`), ẩn hạng phòng chưa có gói giá mở bán nào khỏi danh sách đặt trên `/hotels/:id`.
- **Q2:** Khi gói giá đã liên kết nhưng số đêm khách tìm không thỏa `MinNights` / `MaxNights`, hiển thị thế nào trên `/hotels/:id`? → **A:** **Ẩn gói giá đó** khỏi danh sách lựa chọn cho khoảng ngày đang tìm để giữ giao diện gọn sạch.

---

## 2. Kịch Bản Người Dùng & Kiểm Thử (User Scenarios & Testing)

### User Story 1 — Đồng Bộ Mở Bán Tường Minh & Hiển Thị Gói Giá Trên Trang Khách Hàng (`/hotels/:id`) (Priority: P1)

Khi khách hàng xem chi tiết khách sạn `/hotels/:id`, hệ thống chỉ hiển thị các gói giá đã được Hotel Manager liên kết và bật mở bán (`HotelRatePlan.IsActive == true`) và thỏa điều kiện `MinNights`/`MaxNights` của khoảng ngày khách đang tìm, kèm đầy đủ thông tin ăn sáng, hoàn hủy, điều kiện số đêm và giá rõ ràng.

**Lý do ưu tiên:** Đảm bảo mọi quyết định gắn/tắt/gỡ liên kết của Hotel Manager ở `RM-030` có hiệu lực thực sự 100% trên kênh bán cho khách hàng.

**Kiểm thử độc lập:** Tại `/manager/rates` (Tab 1), gỡ liên kết gói *Non-Refundable* khỏi hạng *Superior* và bật gói *Standard* (kèm `MinNights = 2`). Mở `/hotels/:id` chọn 2 đêm → *Superior* chỉ hiển thị *Standard* (có nhãn `≥ 2 đêm`), hoàn toàn không thấy *Non-Refundable*. Đổi tìm kiếm sang 1 đêm → *Standard* không còn hiển thị cho đặt 1 đêm.

**Kịch bản chấp nhận:**
1. **Given** Tenant Admin vừa tạo 1 gói giá chuỗi mới `SUMMER2026` chưa được gắn vào chi nhánh nào, **When** khách hàng mở `/hotels/:id` của chi nhánh A, **Then** gói `SUMMER2026` không xuất hiện cho tới khi Hotel Manager liên kết và bật mở bán trong `RM-030`.
2. **Given** Hotel Manager gỡ liên kết 1 gói giá tại Tab 1 `RM-030`, **When** khách hàng tải `/hotels/:id` hoặc cố gửi request tạo Booking với `ratePlanId` đó, **Then** `/hotels/:id` không hiển thị gói đó và `CustomerBookingAppService` từ chối tạo đơn.
3. **Given** gói giá liên kết có cấu hình `MinNights = 2, MaxNights = 5`, **When** khách hàng xem `/hotels/:id` với khoảng ngày 3 đêm, **Then** thẻ gói giá hiển thị rõ nhãn điều kiện `2–5 đêm` cùng thông tin ăn sáng và hoàn hủy.

---

### User Story 2 — Đồng Bộ Danh Sách Gói Giá Trên Tab Lịch Giá (`/manager/rates` — Tab 2) (Priority: P1)

Khi Hotel Manager chuyển sang **Tab 2 (Lịch giá theo ngày)** và chọn một Hạng phòng, danh sách thẻ gói giá chỉ hiển thị các gói giá **đã được liên kết** với Hạng phòng đó (không còn hiện lẫn các gói chưa liên kết). Nếu Hạng phòng chưa gắn gói giá nào, hiển thị hướng dẫn rõ ràng kèm nút 1-click quay về Tab 1 để gắn gói giá.

**Lý do ưu tiên:** Loại bỏ hoàn toàn sự nhầm lẫn giữa Tab 1 (*Chưa liên kết*) và Tab 2 (*Đang bật ngầm*).

**Kiểm thử độc lập:** Chọn Hạng phòng A (chỉ gắn 1/4 gói giá) ở Tab 2 → chỉ thấy đúng 1 gói giá đã gắn (kèm nhãn `Min–Max đêm` nếu có). Gỡ liên kết gói đó ở Tab 1 rồi quay lại Tab 2 → thấy Empty State kèm nút *"Đi tới Liên kết Gói giá"*.

**Kịch bản chấp nhận:**
1. **Given** Hạng phòng A chỉ liên kết 2 trong số 4 gói giá chuỗi (1 đang bật, 1 tạm tắt), **When** Manager mở Tab 2 chọn Hạng phòng A, **Then** chỉ hiển thị đúng 2 gói giá đó với đúng trạng thái bật/tắt, giá cơ sở và nhãn `MinNights`/`MaxNights`.
2. **Given** Hạng phòng B chưa liên kết gói giá nào, **When** Manager chọn Hạng phòng B ở Tab 2, **Then** hiển thị Empty State rõ ràng kèm nút chuyển sang Tab 1.

---

### User Story 3 — Hiển Thị Thống Kê Liên Kết Trên Danh Mục Hạng Phòng (`/manager/rooms`) & Gói Giá Chuỗi (`/tenant/rate-plans`) (Priority: P2)

Trên `/manager/rooms`, Hotel Manager nhìn thấy ngay mỗi Hạng phòng đang liên kết & mở bán bao nhiêu gói giá (và nhận diện ngay hạng phòng nào chưa gắn gói giá nào). Trên `/tenant/rate-plans`, Tenant Admin nhìn thấy mỗi Gói giá chuỗi đang được áp dụng tại bao nhiêu chi nhánh và bao nhiêu hạng phòng.

**Lý do ưu tiên:** Giúp quản lý cơ sở và quản trị chuỗi kiểm soát độ phủ mở bán ngay từ trang danh mục gốc.

**Kiểm thử độc lập:** Mở `/manager/rooms` → thấy badge số gói giá liên kết trên từng hạng phòng + nút đi tới `/manager/rates`. Mở `/tenant/rate-plans` → thấy thống kê số chi nhánh / hạng phòng đang liên kết từng gói giá.

**Kịch bản chấp nhận:**
1. **Given** Hạng phòng *Deluxe* có 2 gói đang mở bán và 1 gói tạm tắt, **When** Hotel Manager mở `/manager/rooms`, **Then** thẻ/dòng *Deluxe* hiển thị nhãn `2/3 gói đang mở bán` (song ngữ VI/EN) và nút mở nhanh `/manager/rates`.
2. **Given** Gói giá chuỗi `BB` được liên kết tại 2 chi nhánh với tổng 5 hạng phòng (4 đang bật), **When** Tenant Admin mở `/tenant/rate-plans`, **Then** hiển thị rõ số liệu `2 chi nhánh • 4/5 hạng phòng đang mở bán`.

---

### Các Trường Hợp Biên (Edge Cases)

1. **Cơ sở hiện hữu trước `RM-030` chưa có bản ghi `HotelRatePlan` nào:** Cần quy định rõ (chốt ở `/speckit.clarify`) liệu có fallback về giá gốc `RoomType.BasePrice` (Standard Rate) hay ẩn hạng phòng chưa liên kết để không làm "trắng trang" các khách sạn dữ liệu cũ.
2. **Tất cả gói giá của một hạng phòng đều bị `Tạm tắt` (`IsActive = false`):** Hạng phòng không hiển thị các gói đã tắt trên `/hotels/:id`.
3. **Thay đổi liên kết từ Tab 1 qua SignalR (`RM-029`):** Khi Manager khác thay đổi liên kết, số đếm trên `/manager/rooms`, Tab 2 `/manager/rates` và `/tenant/rate-plans` tự cập nhật đồng bộ.

---

## 3. Yêu Cầu Chức Năng (Functional Requirements)

- **FR-001 (Quy tắc Mở Bán Tường Minh tại `PublicHotelDiscoveryDomainService`):** Loại bỏ cơ chế `branchConfig?.IsActive ?? true`; chỉ tạo quote cho các `RatePlan` có `HotelRatePlan` tương ứng tồn tại (`branchConfig != null`) và `branchConfig.IsActive == true` và thỏa `IsStayLengthSatisfied`. Trả thêm `MinNights?` và `MaxNights?` trên `PublicRatePlanQuoteResult` & `PublicRoomRateOptionDto`.
- **FR-002 (Nâng Cấp Hiển Thị Gói Giá Trên `/hotels/:id`):** Hiển thị nhãn điều kiện số đêm (`≥ X đêm` / `≤ Y đêm` / `X–Y đêm`) trên từng lựa chọn gói giá trong `hotel-detail.component` khi `minNights`/`maxNights` có giá trị; đảm bảo bố cục sạch, rõ ràng, song ngữ VI/EN.
- **FR-003 (Đồng Bộ `ManagerRateAppService.GetPricingContextAsync` & Tab 2 `/manager/rates`):** Chỉ trả về các gói giá đã có bản ghi `HotelRatePlan` cho `(hotelId, roomTypeId)` kèm `MinNights?`, `MaxNights?`, `IsCustomPrice`; trên Tab 2 `rates-management.component`, hiển thị badge `MinNights`/`MaxNights` trên thẻ gói giá và hiển thị Empty State + nút chuyển sang Tab 1 khi danh sách gói giá liên kết rỗng.
- **FR-004 (Thống Kê Liên Kết Trên `/manager/rooms`):** Bổ sung `LinkedRatePlansCount` và `ActiveRatePlansCount` vào `RoomTypeDto` (`ManagerRoomAppService.GetRoomTypesAsync`) và hiển thị badge trạng thái liên kết + lối tắt `/manager/rates` trên danh sách Hạng phòng (`room-list.component`).
- **FR-005 (Thống Kê Sử Dụng Trên `/tenant/rate-plans`):** Bổ sung `LinkedHotelsCount`, `LinkedRoomTypesCount`, `ActiveMappingsCount` vào `RatePlanDto` (`TenantRatePlanAppService.GetListAsync`) và hiển thị gọn gàng trên giao diện `tenant-rate-plans.component`.
- **FR-006 (Đa Ngôn Ngữ & Kiểm Thử Tự Động):** Khai báo đầy đủ khóa song ngữ VI/EN (`vi.json`, `en.json`, `npm run sync:i18n`), cập nhật/bổ sung Unit Tests trong `BookingHotel.Domain.Tests` (xác minh gói chưa liên kết không được mở bán công khai) và Angular build/test 100% PASS.

---

## 4. Tiêu Chí Thành Công (Success Criteria)

- **SC-001:** Gói giá chuỗi chưa liên kết hoặc vừa gỡ liên kết ở `RM-030` **không bao giờ** xuất hiện để đặt mới trên `/hotels/:id` và bị chặn 100% ở `CustomerBookingAppService`.
- **SC-002:** Tab 1 (*Ma trận liên kết*) và Tab 2 (*Lịch giá theo ngày*) trên `/manager/rates` đồng bộ 100% về danh sách gói giá đã liên kết, trạng thái mở bán, giá cơ sở và `MinNights`/`MaxNights`.
- **SC-003:** `/manager/rooms` hiển thị chính xác số gói giá liên kết/mở bán cho từng hạng phòng và `/tenant/rate-plans` hiển thị chính xác độ phủ liên kết theo chi nhánh/hạng phòng.
- **SC-004:** Backend build **0 Errors, 0 Warnings**, `dotnet test` **100% PASS**, Angular `ngc --noEmit` **0 Errors**, 0 thẻ `<select>` thuần và 100% song ngữ VI/EN.

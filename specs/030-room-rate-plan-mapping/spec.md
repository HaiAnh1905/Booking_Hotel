# Đặc Tả Chức Năng: Quản Lý Liên Kết Gói Giá Với Hạng Phòng (RM-030)

**Nhánh / Thư mục tính năng:** `030-room-rate-plan-mapping`  
**Ngày tạo:** 2026-12-15  
**Trạng thái:** Clarified — Ready for Planning  
**Mã Roadmap:** `RM-030`  
**Wave:** Wave 1 — Vận hành nâng cao (All-in-One OTA + Integrated PMS)  
**Module:** Hotel Manager Pricing (`RoomType × RatePlan Mapping`)  
**Priority:** P1  
**Nguồn yêu cầu:** `/speckit.specify RM-030` (dựa trên `docs/roadmap.md#RM-030`, nối tiếp `RM-009` Gói giá chuỗi & `RM-011` Lịch giá phòng chi nhánh)

---

## 1. Tổng quan (Overview)

### 1.1. Mục tiêu

Hiện tại trong hệ thống **Booking Hotel**:
- **Tenant Admin** (`RM-009`) tạo danh mục **Gói giá chuỗi (`RatePlan`)** dùng chung cho toàn chuỗi (ví dụ: *Giá tiêu chuẩn*, *Bao gồm ăn sáng*, *Không hoàn hủy -15%*).
- **Hotel Manager** (`RM-011`) điều chỉnh giá theo ngày tại `/manager/rates`, nhưng phải **chọn từng Hạng phòng một** mới thấy danh sách gói giá đi kèm, không có cái nhìn tổng thể toàn cơ sở về việc: *Hạng phòng nào đang gắn gói giá nào? Gói giá nào chưa được liên kết? Giá cơ sở từng ô đang kế thừa tự động hay ghi đè riêng?*

**RM-030** bổ sung phân hệ **Quản lý Liên kết Gói giá với Hạng phòng (`RoomType × RatePlan Mapping Management`)** cho Portal **Hotel Manager**, cho phép:

1. **Quan sát toàn cảnh qua Ma trận `Hạng phòng × Gói giá`**: mỗi dòng là một `RoomType` của cơ sở, mỗi cột là một `RatePlan` của chuỗi, mỗi ô hiển thị rõ trạng thái (*Chưa liên kết* / *Đang mở bán* / *Tạm tắt*), giá cơ sở hiệu lực, nguồn giá (*Tự động theo %* hay *Giá riêng*) và điều kiện số đêm (`MinNights` / `MaxNights` nếu có).
2. **Thao tác đơn lẻ nhanh trên từng ô**: bấm trực tiếp vào ô `(Hạng phòng × Gói giá)` để **Liên kết mới**, **Chỉnh sửa giá cơ sở & điều kiện đêm ở**, **Bật/Tắt mở bán**, hoặc **Gỡ liên kết** (xóa mềm `HotelRatePlan`).
3. **Thao tác hàng loạt (*Bulk Mapping & Bulk Toggle*)**:
   - Gắn nhanh **1 Gói giá → nhiều/tất cả Hạng phòng** (hoặc **1 Hạng phòng → nhiều/tất cả Gói giá**) chỉ trong 1 bước, chọn cách tính giá (*Tự động theo % điều chỉnh của gói giá* hoặc *Đặt giá cố định*).
   - Bật hoặc Tắt mở bán hàng loạt theo **cả hàng** (mọi gói giá của 1 hạng phòng) hoặc **cả cột** (1 gói giá trên mọi hạng phòng của cơ sở).
4. **Đồng bộ xuyên suốt**: mọi thay đổi lập tức ghi `PricingAuditLog`, cập nhật **Lịch giá phòng (`RM-011`)**, cập nhật các lựa chọn phòng hiển thị công khai trên **Trang chi tiết khách sạn (`/hotels/:id`, `RM-013`/`RM-015`)**, và đẩy tín hiệu thời gian thực qua **SignalR (`RM-029`)**.

### 1.2. Phạm vi rõ ràng (Scope Boundaries)

- **Trong phạm vi (In-Scope):**
  - Mở rộng nhẹ thực thể `HotelRatePlan` (nếu áp dụng điều kiện đêm ở: `MinNights?`, `MaxNights?`) và chuẩn hóa quy tắc tính giá hiệu lực từ `RoomType.BasePrice`, `RatePlan.DefaultPriceAdjustmentPercent` và `HotelRatePlan.CustomBasePrice`.
  - Bộ API Backend tập trung cho Hotel Manager: lấy ma trận `Hạng phòng × Gói giá`, lưu/cập nhật liên kết đơn lẻ, gỡ liên kết đơn lẻ, gắn hàng loạt (*bulk upsert*), bật/tắt mở bán hàng loạt theo hàng/cột.
  - Ràng buộc `MinNights` / `MaxNights` (nếu được thiết lập trên `HotelRatePlan`) khi khách hàng tìm phòng và đặt phòng (`PublicHotelAppService`, `CustomerBookingAppService`).
  - Giao diện **Ma trận Liên kết Gói giá & Hạng phòng** tích hợp mượt mà trên Portal Hotel Manager (chuẩn Concept `#00FFFF` & `#000000` / nền sáng sạch), kèm bộ lọc theo hạng phòng/gói giá/trạng thái, modal chỉnh sửa ô, modal gắn hàng loạt và tự động làm mới qua SignalR (`RM-029`).
  - Đồng bộ song ngữ Việt – Anh (`vi.json`, `en.json`, `fallback-localizations.ts`) và kiểm thử tự động Backend + Angular.
- **Ngoài phạm vi (Out-of-Scope):**
  - Tạo/sửa/xóa định nghĩa **Gói giá chuỗi (`RatePlan`)** (vẫn thuộc quyền `TenantAdmin` tại `/tenant/rate-plans`, `RM-009`).
  - Chỉnh sửa giá ghi đè theo từng ngày cụ thể / giá lễ cuối tuần (vẫn do màn **Lịch giá phòng `RM-011`** đảm nhiệm; từ ô ma trận có nút đi nhanh sang Lịch giá của đúng cặp `(Hạng phòng, Gói giá)`).
  - Áp dụng mã khuyến mãi (*Promo Code / Voucher*) hay chính sách giá theo kênh OTA bên ngoài.

### 1.3. Nguyên tắc nghiệp vụ cốt lõi (Business Rules)

- **BR-001 (Định danh Duy nhất & Cô lập Chi nhánh):** Mỗi bộ ba `(HotelId, RoomTypeId, RatePlanId)` trong cùng `TenantId` chỉ có tối đa **1 bản ghi `HotelRatePlan` đang tồn tại** (chưa bị xóa mềm). Hotel Manager chỉ được xem và thao tác với `HotelId` mình được phân công (`UserHotelAssignment`), kiểm tra 100% tại Backend.
- **BR-002 (Thống nhất Công thức Giá Hiệu lực — Single Source of Truth):**
  - **Giá tự động (*Auto-derived*):** Khi `HotelRatePlan.CustomBasePrice == null`, giá cơ sở hiệu lực của liên kết được tính bằng:
    `EffectiveBasePrice = Round(RoomType.BasePrice × (1 + RatePlan.DefaultPriceAdjustmentPercent / 100))` (làm tròn nguyên VNĐ, tối thiểu `0`).
  - **Giá tùy chỉnh (*Custom Override*):** Khi `HotelRatePlan.CustomBasePrice != null`, hệ thống sử dụng trực tiếp `CustomBasePrice` (`> 0`).
  - Khi người dùng chọn quay lại chế độ *Tự động* trên 1 liên kết, Backend đặt `CustomBasePrice = null` để giá tự động bám theo `RoomType.BasePrice` mỗi khi hạng phòng đổi giá.
- **BR-003 (Chính sách Hiển thị & Mở bán Công khai):**
  - Một cặp `(Hạng phòng, Gói giá)` chỉ được mở bán công khai trên `/hotels/:id` (`RM-013`) và cho phép đặt phòng (`RM-015`) khi:
    1. Hạng phòng có ít nhất 1 phòng vật lý đang hoạt động (`Active`),
    2. Tồn tại bản ghi `HotelRatePlan` tương ứng với `IsActive == true`,
    3. `RatePlan` chưa bị xóa mềm ở cấp chuỗi,
    4. Nếu liên kết có cấu hình `MinNights` / `MaxNights`, số đêm khách tìm kiếm phải thỏa mãn `MinNights <= nights <= MaxNights`.
  - Ô ở trạng thái **Chưa liên kết** hoặc **Tạm tắt (`IsActive = false`)** sẽ không hiển thị cho khách đặt mới.
- **BR-004 (An toàn cho Đơn Đã Đặt — Snapshot Preservation):**
  - Việc **Tạm tắt mở bán (`IsActive = false`)**, **Chỉnh sửa giá cơ sở** hoặc **Gỡ liên kết (xóa mềm `HotelRatePlan`)** chỉ ảnh hưởng đến các đơn đặt phòng mới về sau; **tuyệt đối không làm thay đổi** giá hay điều kiện hoàn hủy của các Booking đã được tạo trước đó (giữ nguyên snapshot theo `RM-009` / `RM-015`).
  - Khi liên kết lại một cặp `(Hạng phòng, Gói giá)` đã từng bị gỡ trước đó, hệ thống tạo liên kết mới (hoặc khôi phục sạch) mà không gây lỗi trùng khóa.
- **BR-005 (Ràng buộc Điều kiện Số Đêm Lưu Trú):**
  - `MinNights` (nếu có) phải `>= 1` và `<= 365`.
  - `MaxNights` (nếu có) phải `>= 1` và `<= 365`, và nếu có cả hai thì bắt buộc `MinNights <= MaxNights`.
- **BR-006 (Kiểm toán & Đồng bộ Thời gian Thực):**
  - Mọi thao tác gắn mới, cập nhật giá/điều kiện, bật/tắt mở bán, gỡ liên kết (đơn lẻ hoặc hàng loạt) đều ghi nhận bản ghi `PricingAuditLog` (ghi rõ `BeforeValueJson`, `AfterValueJson`, `ActorName`, `SummaryNote`) và phát sự kiện `RealtimeEventType.HotelRatePlanUpdated` (`Module = Pricing`) qua `IRealtimeEventPublisher` (`RM-029`).

---

## Clarifications

### Session 2026-12-15

- **Q1:** Đặt màn hình Ma trận Liên kết Gói giá & Hạng phòng ở đâu trên Portal Hotel Manager? → **A:** Tích hợp thành **2 tab** trong trang **Quản lý Giá phòng (`/manager/rates`)**: Tab 1 `Liên kết Gói giá & Hạng phòng` và Tab 2 `Lịch giá theo ngày` (giữ gọn Sidebar và chuyển qua lại trực tiếp đúng cặp `(RoomTypeId, RatePlanId)`).
- **Q2:** Khi dùng **Gắn hàng loạt (`Bulk Upsert`)** gặp các ô đã có liên kết sẵn thì xử lý thế nào? → **A:** Mặc định **bỏ qua các ô đã liên kết sẵn** (`overwriteExisting = false`) để tránh ghi đè nhầm giá riêng, kèm checkbox tùy chọn *"Ghi đè liên kết đã có"* để Manager chủ động bật khi cần.
- **Q3:** Có bổ sung điều kiện số đêm lưu trú (`MinNights` / `MaxNights`) trên từng liên kết không? → **A:** **Có** — bổ sung 2 cột nullable `MinNights` và `MaxNights` trên `HotelRatePlan` (kèm EF Core Migration) và áp dụng tự động khi khách tìm phòng (`/hotels/:id`) và xác thực đặt phòng (`CustomerBookingAppService`).

---

## 2. Kịch Bản Người Dùng & Kiểm Thử (User Scenarios & Testing)

### User Story 1 — Xem Ma Trận Tổng Quan Liên Kết `Hạng Phòng × Gói Giá` (Priority: P1)

Khi Hotel Manager truy cập màn hình **Liên kết Gói giá & Hạng phòng** của cơ sở đang chọn, họ thấy ngay bảng ma trận toàn bộ các Hạng phòng (dòng) giao với các Gói giá chuỗi hiện có (cột), kèm các thẻ KPI tóm tắt (*Tổng cặp khả dĩ*, *Đang mở bán*, *Tạm tắt*, *Chưa liên kết*). Mỗi ô cho biết ngay trạng thái, giá cơ sở đang bán, chế độ giá (*Tự động* hay *Giá riêng*) và ràng buộc số đêm (nếu có).

**Lý do ưu tiên:** Giải quyết trực tiếp điểm nghẽn hiện tại khi Manager phải bấm qua từng hạng phòng rời rạc để kiểm tra gói giá nào đã mở bán.

**Kiểm thử độc lập:** Đăng nhập `HotelManager` cơ sở A (có 3 hạng phòng, chuỗi có 4 gói giá) → mở màn hình Liên kết Gói giá → thấy đủ bảng `3 × 4 = 12` ô, phân biệt rõ ô *Đang mở bán* (xanh), *Tạm tắt* (xám/cam) và *Chưa liên kết* (viền nét đứt + nút `+ Liên kết`). Chuyển Property Switcher sang cơ sở B → ma trận tải lại đúng dữ liệu cơ sở B.

**Kịch bản chấp nhận:**
1. **Given** cơ sở A có 3 hạng phòng và chuỗi có 4 gói giá (trong đó 5 cặp đang mở bán, 2 cặp tạm tắt, 5 cặp chưa liên kết), **When** Hotel Manager mở màn hình Ma trận Liên kết, **Then** KPI hiển thị đúng `12` tổng cặp, `5` đang mở bán, `2` tạm tắt, `5` chưa liên kết và bảng hiển thị đủ 12 ô với đúng giá hiệu lực.
2. **Given** Hotel Manager chọn bộ lọc trạng thái *"Chưa liên kết"* hoặc gõ tên hạng phòng/gói giá vào ô tìm kiếm, **When** lọc dữ liệu, **Then** ma trận lọc nhanh chính xác các dòng/cột phù hợp.
3. **Given** Hotel Manager bấm nút *"Xem lịch giá"* trên một ô đã liên kết, **When** điều hướng, **Then** mở sang màn **Quản lý Giá phòng (`/manager/rates`)** chọn sẵn đúng Hạng phòng & Gói giá đó.

---

### User Story 2 — Liên Kết Mới, Chỉnh Sửa Giá/Điều Kiện, Bật/Tắt & Gỡ Liên Kết Từng Ô (Priority: P1)

Hotel Manager có thể bấm trực tiếp vào một ô *Chưa liên kết* để tạo liên kết ngay (chọn giá tự động theo `% điều chỉnh` hoặc nhập giá riêng, kèm số đêm tối thiểu/tối đa tùy chọn), hoặc bấm vào ô đã liên kết để sửa giá/điều kiện, gạt công tắc bật/tắt mở bán nhanh, hoặc gỡ liên kết (có hộp thoại xác nhận).

**Lý do ưu tiên:** Là thao tác cấu hình cốt lõi hằng ngày của Hotel Manager để kiểm soát sản phẩm phòng bán ra trên OTA.

**Kiểm thử độc lập:** Bấm vào ô `(Deluxe, Gói Ăn Sáng)` đang *Chưa liên kết* → chọn chế độ giá tự động, đặt `MinNights = 2`, bấm Lưu → ô chuyển ngay sang *Đang mở bán* với giá tự tính đúng và nhãn `≥ 2 đêm`. Kiểm tra trên `/hotels/:id` với 1 đêm → không hiện gói này; đổi sang 2 đêm → hiện đúng gói giá này. Sau đó gạt tắt hoặc gỡ liên kết → `/hotels/:id` lập tức không còn hiển thị gói đó.

**Kịch bản chấp nhận:**
1. **Given** ô `(Superior, Non-Refundable -15%)` đang *Chưa liên kết* và giá gốc Superior là `1.000.000 VNĐ`, **When** Manager liên kết ở chế độ *Giá tự động*, **Then** hệ thống lưu `CustomBasePrice = null`, hiển thị giá hiệu lực `850.000 VNĐ` và ghi `PricingAuditLog`.
2. **Given** một liên kết đang mở bán có khách đã đặt 1 đơn cũ, **When** Manager bấm *Gỡ liên kết* và xác nhận, **Then** bản ghi `HotelRatePlan` bị xóa mềm, ô trở về *Chưa liên kết*, gói giá biến mất khỏi trang đặt phòng mới, nhưng đơn cũ vẫn giữ nguyên đầy đủ thông tin giá và chính sách.
3. **Given** Manager nhập `MinNights = 3`, `MaxNights = 2`, **When** bấm Lưu, **Then** cả Frontend và Backend từ chối bằng thông báo lỗi rõ ràng theo ngôn ngữ VI/EN.

---

### User Story 3 — Gắn & Bật/Tắt Liên Kết Hàng Loạt (Bulk Mapping & Bulk Toggle) (Priority: P1)

Khi chuỗi vừa ra mắt một gói giá mới (ví dụ *Ưu đãi Mùa Hè -10%*) hoặc cơ sở vừa mở thêm hạng phòng mới, Hotel Manager bấm nút **"Gắn hàng loạt"** để chọn nhiều Hạng phòng × nhiều Gói giá, chọn chế độ tính giá (*Tự động theo %* hoặc *Giá cố định*) và áp dụng một lần. Ngoài ra, Manager có thể bấm bật/tắt nhanh toàn bộ gói giá của một hạng phòng (theo hàng) hoặc bật/tắt 1 gói giá trên toàn cơ sở (theo cột).

**Lý do ưu tiên:** Tránh thao tác lặp lại thủ công hàng chục lần khi khách sạn có nhiều hạng phòng và nhiều gói giá.

**Kiểm thử độc lập:** Bấm *"Gắn hàng loạt"* → chọn 1 gói giá mới × chọn tất cả 3 hạng phòng, chế độ *Tự động theo %*, trạng thái *Mở bán* → bấm Áp dụng → cả 3 ô cùng chuyển sang *Đang mở bán* với giá tự tính theo từng hạng phòng, ghi đủ Audit Log và đẩy 1 tín hiệu SignalR cập nhật sang tab khác.

**Kịch bản chấp nhận:**
1. **Given** chuỗi có gói giá mới *Early Bird (-10%)* chưa gắn vào hạng phòng nào, **When** Manager chọn gắn hàng loạt cho 3 hạng phòng ở chế độ *Tự động*, **Then** hệ thống tạo nguyên tử 3 bản ghi `HotelRatePlan` với giá hiệu lực tính riêng theo `RoomType.BasePrice` từng hạng phòng.
2. **Given** Manager bấm nút *"Tắt tất cả"* trên tiêu đề cột của 1 gói giá, **When** xác nhận, **Then** toàn bộ các liên kết đang bật của gói giá đó tại cơ sở chuyển sang `IsActive = false` trong 1 giao dịch nguyên tử.
3. **Given** 2 tab của Hotel Manager đang mở cùng cơ sở A, **When** Tab 1 thực hiện gắn hoặc bật/tắt liên kết, **Then** Tab 2 tự động cập nhật ma trận trong ≤ 2 giây qua SignalR (`RM-029`) mà không cần F5.

---

### Các Trường Hợp Biên (Edge Cases)

1. **Cơ sở chưa có Hạng phòng hoặc Chuỗi chưa có Gói giá nào:** Hiển thị trạng thái rỗng (*Empty State*) hướng dẫn rõ nút đi tới trang tạo Hạng phòng (`/manager/rooms`) hoặc liên hệ Tenant Admin tạo Gói giá chuỗi (`/tenant/rate-plans`).
2. **Gói giá bị Tenant Admin xóa mềm trong khi Hotel Manager đang mở màn hình:** Backend bỏ qua các `RatePlan` đã xóa; nếu Manager cố thao tác trên `RatePlanId` đã xóa thì trả lỗi nghiệp vụ rõ ràng và tự làm mới ma trận.
3. **Hạng phòng có `BasePrice = 0` và gói giá có `% điều chỉnh âm`:** Đảm bảo giá hiệu lực không bao giờ âm (kẹp tối thiểu `0` và cảnh báo nếu cố mở bán giá `0`).
4. **Cố gắng thao tác chéo cơ sở / chéo Tenant:** Mọi API đều kiểm tra `hotelId` thuộc `CurrentTenant.Id` và `UserHotelAssignment`; từ chối `403 Forbidden` nếu không hợp lệ.
5. **Re-link cặp đã từng gỡ liên kết trước đó:** Nếu bản ghi cũ đang ở trạng thái soft-deleted (`IsDeleted = true`), đảm bảo tạo mới hoặc khôi phục sạch không bị lỗi Unique Index trên DB.

---

## 3. Yêu Cầu Chức Năng (Functional Requirements)

- **FR-001 (Mở rộng Thực thể `HotelRatePlan`):** Bổ sung 2 thuộc tính tùy chọn `MinNights` (`int?`) và `MaxNights` (`int?`) trên `HotelRatePlan` (kèm EF Core Migration & kiểm tra `MinNights <= MaxNights` ở tầng Domain/Application).
- **FR-002 (API Ma trận Liên kết cho Hotel Manager):** Xây dựng/mở rộng API dưới `/api/app/manager/rate-plan-mappings` (hoặc `/api/app/manager/rates/mappings`):
  - `GET /matrix?hotelId=...`: trả về toàn bộ danh sách `RoomType` của cơ sở, danh sách `RatePlan` của chuỗi, danh sách tất cả ô `HotelRatePlan` hiện có (kèm giá hiệu lực, cờ `isCustomPrice`, `minNights`, `maxNights`, `isActive`) và thống kê KPI (`totalPairs`, `activeCount`, `inactiveCount`, `unlinkedCount`).
  - `PUT /cell`: tạo mới hoặc cập nhật 1 liên kết `(hotelId, roomTypeId, ratePlanId, isActive, useAutoPrice, customBasePrice?, minNights?, maxNights?)`.
  - `DELETE /cell`: gỡ liên kết (xóa mềm) 1 cặp `(hotelId, roomTypeId, ratePlanId)`.
  - `POST /bulk-upsert`: gắn/cập nhật hàng loạt cho danh sách `roomTypeIds × ratePlanIds` (chế độ giá tự động hoặc giá cố định, `isActive`, `minNights?`, `maxNights?`, `overwriteExisting` mặc định `false` — bỏ qua ô đã có trừ khi người dùng chủ động tích ghi đè theo `Q2`).
  - `POST /bulk-toggle`: bật hoặc tắt mở bán hàng loạt theo `roomTypeId` (cả hàng) hoặc `ratePlanId` (cả cột) tại `hotelId`.
- **FR-003 (Áp dụng Ràng buộc `MinNights` / `MaxNights` ở Luồng Khách Hàng):** Cập nhật `PublicHotelAppService` (`/hotels/:id`) và `CustomerBookingAppService` (tạo booking `RM-015`) kiểm tra điều kiện số đêm của `HotelRatePlan` khi lọc/xác thực gói giá mở bán.
- **FR-004 (Kiểm toán & SignalR):** Ghi `PricingAuditLog` (bổ sung `PricingAuditActionType` phù hợp nếu cần: `LinkRatePlan`, `UnlinkRatePlan`, `BulkMapRatePlans`) và phát `RealtimeEventType.HotelRatePlanUpdated` qua `IRealtimeEventPublisher` (`RM-029`) sau mọi thao tác thành công.
- **FR-005 (Giao diện Ma trận Liên kết 2 Tab trên `/manager/rates` — `Q1`):**
  - Tích hợp **2 tab** ngay trong trang **Quản lý Giá phòng (`/manager/rates`)**: Tab **Liên kết Gói giá & Hạng phòng** và Tab **Lịch giá theo ngày (`RM-011`)** (hỗ trợ đồng bộ query param hoặc chuyển tab trực tiếp mang theo cặp `(roomTypeId, ratePlanId)` khi bấm *"Xem lịch giá"* trên một ô).
  - Hiển thị 4 thẻ KPI tổng quan, thanh tìm kiếm/lọc (`<bh-searchable-select>`, 0 thẻ `<select>` thuần), bảng Ma trận `Hạng phòng × Gói giá` cố định cột trái Hạng phòng, công tắc bật/tắt nhanh, modal chỉnh sửa ô, modal gắn hàng loạt (mặc định bỏ qua ô đã có + checkbox ghi đè theo `Q2`) và nút nhảy nhanh sang tab Lịch giá (`RM-011`) của đúng cặp đó.
  - Lắng nghe SignalR `RealtimeModules.Pricing` để tự động làm mới ma trận khi có thay đổi từ tab khác (không làm mất dữ liệu modal đang mở).
- **FR-006 (Song ngữ VI/EN & Kiểm thử Tự động):**
  - 100% nhãn UI, thông báo lỗi, tiêu đề modal, audit log summary khai báo đầy đủ trong `vi.json`, `en.json` và đồng bộ `fallback-localizations.ts` qua `npm run sync:i18n`.
  - Viết Unit/Domain Tests Backend cho công thức tính giá hiệu lực, validate `MinNights`/`MaxNights`, bulk mapping & unlink; viết Angular Vitest tests cho service/component ma trận liên kết.

---

## 4. Thực Thể Cốt Lõi (Key Entities)

- **`HotelRatePlan`**: Thực thể liên kết `Hotel × RoomType × RatePlan`, gồm `IsActive`, `CustomBasePrice?`, `PriceMultiplier`, bổ sung `MinNights?`, `MaxNights?`.
- **`RoomType`**: Hạng phòng thuộc cơ sở với `BasePrice` (nguồn giá gốc cho chế độ tự động).
- **`RatePlan`**: Gói giá chuẩn cấp chuỗi với `DefaultPriceAdjustmentPercent`, `IsRefundable`, `IncludesBreakfast`, `CancellationCutoffHours`.
- **`PricingAuditLog`**: Nhật ký kiểm toán mọi thao tác liên kết/gỡ liên kết/đổi giá.

---

## 5. Tiêu Chí Thành Công (Success Criteria)

- **SC-001:** Hotel Manager xem được toàn bộ ma trận `Hạng phòng × Gói giá` của cơ sở đang chọn trong 1 màn hình duy nhất với 100% dữ liệu thật từ Backend (Zero Mock Data).
- **SC-002:** Gắn hàng loạt 1 gói giá cho nhiều hạng phòng hoàn tất trong 1 thao tác nguyên tử (< 1 giây) và tính đúng giá hiệu lực theo từng hạng phòng.
- **SC-003:** Bật/tắt hoặc gỡ liên kết phản ánh tức thì trên trang `/hotels/:id`, Lịch giá `/manager/rates` và các tab đang mở qua SignalR (`≤ 2 giây`), đồng thời 100% không làm thay đổi giá/điều kiện của các Booking cũ.
- **SC-004:** Ràng buộc `MinNights` / `MaxNights` được thực thi thống nhất cả khi hiển thị trên `/hotels/:id` lẫn khi xác thực tạo Booking ở Backend (`CustomerBookingAppService`).
- **SC-005:** Backend build **0 Errors, 0 Warnings**, Angular `ngc --noEmit` **0 Errors**, 0 thẻ `<select>` thuần, 100% song ngữ VI/EN và toàn bộ test Backend + Angular đạt **100% PASS**.

# Đặc Tả Chức Năng: Quản Lý Chương Trình Khuyến Mãi & Mã Giảm Giá — Tạo, Sửa, Xóa Promotion (RM-038)

**Nhánh / Thư mục tính năng:** `038-promotion-management`  
**Ngày tạo:** 2026-12-21  
**Trạng thái:** Implemented (Verified 2026-12-21)  
**Mã Roadmap:** `RM-038`  
**Wave:** Wave 1 — Vận hành nâng cao (All-in-One OTA + Integrated PMS)  
**Module:** Manager Pricing & Promotions (`Promotions`, `ManagerLayout`)  
**Priority:** P1  
**Nguồn yêu cầu:** `/speckit.specify RM-038` — xây dựng chức năng **Tạo, Xem/Lọc, Chỉnh sửa, Bật/Tắt và Xóa Promotion (Chương trình khuyến mãi & Mã giảm giá)** cho phân hệ Quản lý cơ sở khách sạn (`/manager/promotions`).

---

## 1. Tổng quan (Overview)

### 1.1. Bối cảnh & Hiện trạng
Hiện tại trong hệ thống `BookingHotel`:
- Phân hệ Quản lý cơ sở khách sạn (`HotelManager` / `TenantAdmin`) đã hoàn thiện quản lý phòng (`RM-010`), bảng giá & ghi đè giá theo ngày (`RM-011`), ma trận liên kết `Hạng phòng × Gói giá` (`RM-030`, `RM-031`), dịch vụ gia tăng (`RM-024`), đơn đặt phòng, đánh giá và báo cáo.
- Tuy nhiên, hệ thống **chưa có thực thể `Promotion`**, chưa có API quản trị và chưa có màn hình `/manager/promotions` để quản lý các chương trình khuyến mãi / mã giảm giá (voucher) theo chiến dịch, mùa lễ, khách đặt sớm hay ưu đãi hạng phòng.

### 1.2. Mục tiêu của `RM-038`
Xây dựng trọn vẹn phân hệ **Quản lý Khuyến mãi & Mã giảm giá (`/manager/promotions`)** chuẩn Concept *Operational Manager Console* (**Sidebar Đen `#000000` · Điểm nhấn Cyan `#00FFFF` · Nền Trắng `#FFFFFF`**), 100% **Backend-Authoritative**, **Zero Mock Data**, **Zero Cross-Hotel IDOR** và song ngữ **VI/EN**:
1. **Tạo mới Promotion (`Create`)**: Định nghĩa đầy đủ thông tin chương trình, mã giảm giá, loại ưu đãi (`%` có trần giảm tối đa hoặc số tiền cố định `VND`), thời gian hiệu lực, điều kiện áp dụng (đơn tối thiểu, số đêm tối thiểu, giới hạn lượt dùng), phạm vi hạng phòng / gói giá.
2. **Xem, Tìm kiếm, Lọc & Theo dõi KPI (`Read / List`)**: Hiển thị danh sách khuyến mãi thuộc cơ sở đang chọn (`PropertyContextService`), 4 thẻ KPI số liệu thực tế (Tổng số, Đang diễn ra, Sắp diễn ra, Tạm ngưng / Đã hết hạn), lọc theo từ khóa/mã, trạng thái tính toán thực tế, loại giảm giá, khoảng ngày.
3. **Chỉnh sửa & Bật/Tắt trạng thái (`Update / Toggle`)**: Chỉnh sửa cấu hình Promotion an toàn theo trạng thái vòng đời, chuyển nhanh giữa Hoạt động (`Active`) và Tạm ngưng (`Paused`).
4. **Xóa Promotion an toàn (`Delete`)**: Xóa có xác nhận qua `<bh-modal>` kèm ràng buộc bảo toàn lịch sử đối soát nếu khuyến mãi đã phát sinh lượt sử dụng.

---

## 2. Câu Chuyện Người Dùng (User Stories)

### US-01: Xem danh sách & theo dõi tình trạng khuyến mãi của cơ sở (Priority: P1)
- **Là** Quản lý khách sạn (`HotelManager`) hoặc Quản trị chuỗi (`TenantAdmin`),
- **Tôi muốn** mở trang **Khuyến mãi (`/manager/promotions`)** từ Sidebar Manager để xem toàn bộ các chương trình khuyến mãi của cơ sở đang phụ trách kèm số liệu KPI và bộ lọc,
- **Để** nắm bắt nhanh chương trình nào đang chạy, sắp chạy, tạm ngưng hay đã hết hạn/hết lượt.

**Kiểm thử độc lập (Independent Test):** Đăng nhập bằng tài khoản `HotelManager` có cơ sở phụ trách, mở `/manager/promotions` -> thấy 4 KPI thật, danh sách khuyến mãi lọc đúng theo `HotelId` đang chọn; đổi cơ sở ở Property Selector -> danh sách tự động tải lại đúng dữ liệu cơ sở mới.

**Kịch bản nghiệm thu (Acceptance Scenarios):**
1. **Given** cơ sở A có 3 khuyến mãi (1 đang diễn ra, 1 sắp diễn ra, 1 tạm ngưng) và cơ sở B có 2 khuyến mãi, **When** Manager đang chọn cơ sở A truy cập `/manager/promotions`, **Then** hệ thống chỉ hiển thị 3 khuyến mãi của cơ sở A và 4 thẻ KPI khớp chính xác từng số lượng.
2. **Given** danh sách có nhiều khuyến mãi, **When** Manager nhập từ khóa tên hoặc mã `SUMMER20` và lọc theo trạng thái *Đang diễn ra*, **Then** bảng chỉ hiển thị các khuyến mãi thỏa mãn đồng thời cả hai tiêu chí.
3. **Given** cơ sở chưa có khuyến mãi nào, **When** mở trang `/manager/promotions`, **Then** hiển thị `<bh-empty-state>` kèm nút CTA **Tạo khuyến mãi đầu tiên**.

---

### US-02: Tạo mới chương trình khuyến mãi / mã giảm giá (Priority: P1)
- **Là** Quản lý khách sạn (`HotelManager`),
- **Tôi muốn** tạo mới một chương trình khuyến mãi với mã code, loại giảm giá (`%` kèm trần tối đa hoặc số tiền cố định VND), thời gian áp dụng, điều kiện đơn/đêm tối thiểu, giới hạn lượt dùng và phạm vi áp dụng (toàn cơ sở hoặc theo hạng phòng / gói giá cụ thể),
- **Để** triển khai nhanh các chiến dịch kích cầu đặt phòng cho khách sạn.

**Kiểm thử độc lập:** Mở modal/form tạo mới trên `/manager/promotions`, nhập dữ liệu hợp lệ và lưu -> Backend lưu DB thành công, danh sách và KPI cập nhật tức thì mà không cần F5.

**Kịch bản nghiệm thu:**
1. **Given** Manager mở form Tạo mới khuyến mãi, **When** nhập Mã `TET2027`, Tên *Ưu đãi Tết 2027*, Loại *Phần trăm*, Giá trị `15%`, Trần giảm tối đa `500.000 ₫`, Từ ngày `01/01/2027` đến `31/01/2027`, Đơn tối thiểu `1.500.000 ₫`, Tổng lượt tối đa `100` và bấm **Lưu**, **Then** Promotion được tạo thành công với mã chuẩn hóa in hoa `TET2027` và xuất hiện ở đầu danh sách.
2. **Given** mã `TET2027` đã tồn tại trong cùng cơ sở, **When** Manager tạo thêm khuyến mãi khác cũng có mã `tet2027`, **Then** Backend từ chối bằng `BusinessException` (`BookingHotel:PromotionCodeAlreadyExists`) và UI hiển thị thông báo lỗi rõ ràng.
3. **Given** Manager chọn Loại *Phần trăm* và nhập `120%` hoặc chọn Ngày kết thúc nhỏ hơn Ngày bắt đầu, **When** bấm **Lưu**, **Then** cả Frontend và Backend chặn lại kèm thông báo lỗi cụ thể từng trường.

---

### US-03: Chỉnh sửa & Bật/Tắt trạng thái khuyến mãi (Priority: P1)
- **Là** Quản lý khách sạn (`HotelManager`),
- **Tôi muốn** cập nhật thông tin một khuyến mãi đã tạo (như mô tả, giá trị giảm, gia hạn ngày kết thúc, tăng giới hạn lượt dùng, đổi phạm vi hạng phòng/gói giá) hoặc tạm ngưng/kích hoạt lại chỉ với 1 nút bấm,
- **Để** linh hoạt điều chỉnh chiến dịch kinh doanh theo công suất phòng thực tế.

**Kiểm thử độc lập:** Bấm nút **Sửa** trên một Promotion, thay đổi tên/ngày kết thúc/giá trị giảm và lưu -> dữ liệu sau khi tải lại trang phản ánh đúng giá trị mới; bấm nút **Tạm ngưng / Kích hoạt** -> trạng thái cập nhật ngay lập tức.

**Kịch bản nghiệm thu:**
1. **Given** một khuyến mãi chưa hết hạn đang ở trạng thái *Hoạt động*, **When** Manager bấm **Sửa**, đổi mức giảm từ `10%` thành `12%` và lưu, **Then** Backend xác thực hợp lệ, lưu thay đổi và cập nhật lại hàng tương ứng + KPI.
2. **Given** một khuyến mãi đang *Hoạt động*, **When** Manager bấm **Tạm ngưng**, **Then** `IsActive` chuyển thành `false`, badge trạng thái đổi sang *Tạm ngưng* và KPI *Đang diễn ra* giảm đi 1.
3. **Given** một khuyến mãi đã hết hạn (`EndDate < hôm nay`), **When** Manager bấm **Sửa** và gia hạn `EndDate` sang tương lai đồng thời bật hoạt động, **Then** trạng thái hiển thị tự động tính lại thành *Đang diễn ra* hoặc *Sắp diễn ra*.

---

### US-04: Xóa khuyến mãi an toàn & bảo toàn dữ liệu (Priority: P1)
- **Là** Quản lý khách sạn (`HotelManager`),
- **Tôi muốn** xóa các chương trình khuyến mãi tạo nhầm, bản nháp hoặc không còn nhu cầu sử dụng,
- **Để** danh sách khuyến mãi luôn gọn gàng, sạch sẽ mà không làm hỏng dữ liệu đối soát lịch sử.

**Kiểm thử độc lập:** Bấm nút **Xóa** trên một khuyến mãi, xác nhận trong `<bh-modal>` -> khuyến mãi bị xóa khỏi danh sách, KPI giảm tương ứng và không thể truy cập lại qua API chi tiết.

**Kịch bản nghiệm thu:**
1. **Given** một khuyến mãi chưa từng được sử dụng (`UsedCount == 0`), **When** Manager bấm **Xóa** và xác nhận trên modal, **Then** Backend xóa (soft-delete) thành công và UI gỡ khỏi danh sách kèm toast xác nhận.
2. **Given** một khuyến mãi đã phát sinh lượt sử dụng (`UsedCount > 0`), **When** Manager cố gắng xóa, **Then** Backend từ chối bằng `BookingHotel:PromotionInUseCannotDelete` và UI vô hiệu hóa nút Xóa kèm tooltip gợi ý chuyển sang **Tạm ngưng** (theo `Q3`).
3. **Given** Manager cơ sở A gửi request `PUT`/`DELETE` vào `PromotionId` thuộc cơ sở B (không được phân công), **When** Backend xử lý, **Then** trả lỗi `BookingHotel:CrossHotelOperationForbidden` (Zero Cross-Hotel IDOR).

---

### Ngoài phạm vi đợt `RM-038` (Out of Scope — Theo `Q1`, `Q2`)
- **Áp dụng mã khuyến mãi phía Khách hàng (`/booking`, `RM-015`):** Sẽ tách sang item roadmap riêng sau khi hoàn tất phân hệ quản trị CRUD Promotion này (`Q1`). Mô hình `Promotion` vẫn thiết kế đầy đủ các trường (`Code`, `DiscountType`, `DiscountValue`, `MaxDiscountAmount`, `MinOrderAmount`, `MinNights`, `MaxUsageCount`, `MaxUsagePerCustomer`, `UsedCount`, `ScopeType`, `TargetIdsJson`) để sẵn sàng tích hợp không cần phá cấu trúc.
- **Quản lý Promotion cấp chuỗi (`/tenant/promotions`):** Không nằm trong phạm vi `RM-038` (`Q2`). Promotion được quản lý tập trung theo từng cơ sở khách sạn (`HotelId`) tại `/manager/promotions` (cả `HotelManager` và `TenantAdmin` đều thao tác theo chi nhánh đang chọn trên Property Selector).

---

## 3. Yêu Cầu Chức Năng (Functional Requirements)

### FR-01: Phân quyền, Cô lập Cơ sở & Điều hướng
- **Sidebar & Route:**
  - Đăng ký tuyến đường `/manager/promotions` (và alias `/manager/manager/promotions`) trong `MANAGER_ROUTES`, bảo vệ bởi `hotelManagerGuard` và `firstLoginPasswordChangeGuard`.
  - Thêm mục **Khuyến mãi (`Menu:ManagerPromotions`)** vào menu Sidebar của `HotelManagerLayoutComponent` (icon `fa-solid fa-percent` hoặc `fa-solid fa-ticket`, đặt ngay sau `Bảng giá & Giá phòng` `/manager/rates`).
- **Backend Authorization & Zero Cross-Hotel IDOR:**
  - `ManagerPromotionAppService` kế thừa `HotelScopedAppServiceBase`, yêu cầu vai trò `HotelManager` / `TenantAdmin` (đồng bộ `hotelManagerGuard`).
  - Mọi thao tác `GetList`, `Get`, `Create`, `Update`, `ToggleActive`, `Delete` bắt buộc kiểm tra `CheckHotelAccessAsync(hotelId)` theo `UserHotelAssignment` (hoặc `TenantAdmin` trong cùng Tenant).
  - **Phạm vi (`Q2`):** Promotion thuộc phạm vi từng **cơ sở khách sạn (`HotelId`)** và được quản lý duy nhất tại `/manager/promotions` (không tạo màn hình `/tenant/promotions`).

### FR-02: Mô hình Dữ liệu & Trường Thông Tin `Promotion`
Mỗi bản ghi `Promotion` (kế thừa `FullAuditedAggregateRoot<Guid>`, `IMultiTenant`) gồm các trường cốt lõi:
- `HotelId` (`Guid`): Cơ sở khách sạn sở hữu khuyến mãi.
- `Code` (`string`, tối đa 32 ký tự): Mã khuyến mãi — tự chuẩn hóa `Trim().ToUpperInvariant()`, chỉ cho phép chữ không dấu `A-Z`, số `0-9`, gạch ngang `-`, gạch dưới `_` (regex `^[A-Z0-9_-]{3,32}$`); **duy nhất (Unique Index)** trong cùng cơ sở (lọc theo `IsDeleted = false`).
- `Name` (`string`, tối đa 150 ký tự): Tên chương trình khuyến mãi.
- `Description` (`string?`, tối đa 1000 ký tự): Mô tả chi tiết / ghi chú điều kiện.
- `DiscountType` (`PromotionDiscountType` enum):
  - `Percentage = 1` (Giảm theo phần trăm `%`)
  - `FixedAmount = 2` (Giảm số tiền cố định `VND`)
- `DiscountValue` (`decimal(18,2)`): Giá trị giảm (`> 0`; nếu `Percentage` thì `<= 100`).
- `MaxDiscountAmount` (`decimal(18,2)?`): Mức giảm tối đa (tùy chọn khi `DiscountType == Percentage`, nếu nhập phải `> 0`; tự xóa về `null` khi `FixedAmount`).
- `StartDate` (`DateTime` — ngày bắt đầu hiệu lực, tính theo ngày).
- `EndDate` (`DateTime` — ngày kết thúc hiệu lực, bắt buộc `>= StartDate`).
- `MinOrderAmount` (`decimal(18,2)?`): Giá trị đơn tối thiểu để áp dụng (tùy chọn, nếu nhập `>= 0`).
- `MinNights` (`int?`): Số đêm lưu trú tối thiểu (tùy chọn, nếu nhập từ `1` đến `30`).
- `MaxUsageCount` (`int?`): Tổng lượt sử dụng tối đa toàn chương trình (tùy chọn; `null` = không giới hạn; nếu nhập phải `>= 1` và khi sửa không được nhỏ hơn `UsedCount`).
- `MaxUsagePerCustomer` (`int?`): Giới hạn lượt sử dụng tối đa mỗi khách hàng (tùy chọn; `null` = không giới hạn; nếu nhập phải `>= 1`).
- `UsedCount` (`int`, mặc định `0`): Tổng lượt đã sử dụng thực tế (chỉ đọc từ phía Manager, chỉ thay đổi bởi hệ thống booking).
- `ScopeType` (`PromotionScopeType` enum):
  - `AllRooms = 1` (Áp dụng toàn cơ sở)
  - `SpecificRoomTypes = 2` (Giới hạn theo các Hạng phòng `RoomType` được chọn)
  - `SpecificRatePlans = 3` (Giới hạn theo các Gói giá `RatePlan` được chọn)
- `TargetIdsJson` (`string?` hoặc bảng con liên kết): Danh sách `Guid` các `RoomType` hoặc `RatePlan` áp dụng (bắt buộc có ≥ 1 phần tử khi `ScopeType != AllRooms`, và phải thuộc đúng `HotelId` / `TenantId` của cơ sở).
- `IsActive` (`bool`, mặc định `true`): Cờ bật/tắt thủ công.

### FR-03: Trạng Thái Hiển Thị Tính Toán Tự Động (Computed Lifecycle Status)
Trạng thái hiển thị (`PromotionStatus`) được Backend tính toán nhất quán theo ngày hiện tại theo múi giờ cơ sở (`Hotel.TimeZoneId`) và các thuộc tính thật:
1. `Paused`: khi `IsActive == false`.
2. `Expired`: khi `IsActive == true` và `hotelToday > EndDate.Date`.
3. `Exhausted`: khi `IsActive == true` và `MaxUsageCount.HasValue && UsedCount >= MaxUsageCount.Value`.
4. `Scheduled` (*Sắp diễn ra*): khi `IsActive == true` và `hotelToday < StartDate.Date`.
5. `Active` (*Đang diễn ra*): khi `IsActive == true`, `StartDate.Date <= hotelToday <= EndDate.Date` và chưa hết lượt.

### FR-04: Nghiệp vụ Tạo, Sửa, Bật/Tắt & Xóa (Backend-Authoritative)
- **Tạo mới (`POST /api/app/manager/promotions`)**:
  - Chuẩn hóa `Code`, kiểm tra định dạng regex & chống trùng mã trong phạm vi cơ sở (`BookingHotel:PromotionCodeAlreadyExists`).
  - Xác thực `DiscountType`/`DiscountValue`/`MaxDiscountAmount`, `EndDate >= StartDate`, `MinOrderAmount`, `MinNights`, `MaxUsageCount`, `MaxUsagePerCustomer`.
  - Nếu `ScopeType == SpecificRoomTypes`, xác thực toàn bộ `RoomTypeId` thuộc đúng `HotelId`; nếu `ScopeType == SpecificRatePlans`, xác thực toàn bộ `RatePlanId` tồn tại hợp lệ trong chuỗi/cơ sở.
- **Chỉnh sửa (`PUT /api/app/manager/promotions/{id}`)**:
  - Xác thực toàn bộ ràng buộc tương tự Tạo mới (chống trùng `Code` với bản ghi khác cùng cơ sở).
  - Ràng buộc `MaxUsageCount` không được nhỏ hơn `UsedCount` hiện tại (`BookingHotel:PromotionMaxUsageBelowUsedCount`).
  - **Bảo vệ bản ghi đã sử dụng (`Q3`):** Khi `UsedCount > 0`, **khóa cứng `Code` và `DiscountType`** — nếu client gửi giá trị khác hiện tại, Backend từ chối bằng `BookingHotel:PromotionImmutableFieldWhenUsed` và UI đặt `readonly`/`disabled` hai trường này trên form Sửa. Các trường khác (`Name`, `Description`, `DiscountValue`, `MaxDiscountAmount`, `StartDate`, `EndDate`, `MinOrderAmount`, `MinNights`, `MaxUsageCount`, `MaxUsagePerCustomer`, `ScopeType`, `TargetIds`, `IsActive`) vẫn cho phép điều chỉnh an toàn.
- **Bật / Tắt nhanh (`POST /api/app/manager/promotions/{id}/toggle-active`)**:
  - Chuyển đổi trạng thái `IsActive` và trả về DTO đã cập nhật trạng thái tính toán mới nhất.
- **Xóa (`DELETE /api/app/manager/promotions/{id}`) (`Q3`)**:
  - Nếu `UsedCount > 0`: Backend **chặn xóa** và ném `BusinessException("BookingHotel:PromotionInUseCannotDelete")`; UI vô hiệu hóa nút Xóa kèm tooltip gợi ý dùng thao tác **Tạm ngưng**.
  - Nếu `UsedCount == 0`: Thực hiện **xóa mềm (`IsDeleted = true`)** qua `FullAuditedAggregateRoot`, nhờ đó mã `Code` cũ có thể được tái sử dụng cho khuyến mãi mới.

### FR-05: Giao diện Quản Lý `/manager/promotions` (Operational Manager Console)
- **Concept màu sắc:** Đồng bộ tuyệt đối với các trang Manager (`#000000`, `#00FFFF`, `#FFFFFF`, bảng sắc nét, badge trạng thái rõ tương phản).
- **4 Thẻ KPI thật** (trả từ Backend):
  1. Tổng số khuyến mãi
  2. Đang diễn ra (`Active`)
  3. Sắp diễn ra (`Scheduled`)
  4. Tạm ngưng / Hết hạn (`Paused` + `Expired` + `Exhausted`)
- **Thanh lọc & Tìm kiếm:**
  - Ô tìm kiếm theo tên hoặc mã khuyến mãi.
  - Lọc theo Trạng thái (`<bh-searchable-select>` — **0 native `<select>`**).
  - Lọc theo Loại giảm giá (`<bh-searchable-select>`).
  - Nút **Tạo khuyến mãi** nổi bật (CTA chính).
- **Bảng danh sách Promotion:**
  - Cột: Mã & Tên chương trình (kèm nút copy nhanh mã), Mức giảm giá (ví dụ `15% (tối đa 500.000 ₫)` hoặc `200.000 ₫`), Thời gian hiệu lực (`dd/MM/yyyy – dd/MM/yyyy`), Phạm vi & Điều kiện tóm tắt (Toàn cơ sở / X hạng phòng / đơn tối thiểu / số đêm), Lượt sử dụng (`UsedCount / MaxUsageCount` hoặc `UsedCount / ∞`), Trạng thái (Badge màu phân biệt), Thao tác (**Sửa**, **Tạm ngưng / Kích hoạt**, **Xóa**).
  - Hỗ trợ phân trang, trạng thái tải (`<bh-loading-spinner>`) và trạng thái rỗng (`<bh-empty-state>`).
- **Modal Tạo / Sửa (`<bh-modal>` size `lg`)**:
  - Form ReactiveForms có validation tức thì theo từng trường.
  - Chọn ngày bắt đầu & kết thúc bằng `<bh-date-input>` (**0 native `<input type="date">`**).
  - Chọn loại giảm giá, phạm vi áp dụng bằng `<bh-searchable-select>`, và danh sách checkbox/chip chọn Hạng phòng / Gói giá khi chọn phạm vi giới hạn.
  - Tiện ích nút **Sinh mã nhanh** (Generate random readable code, ví dụ `PROMO-XXXXXX`) cạnh ô nhập Mã khuyến mãi.
- **Modal Xác nhận Xóa (`<bh-modal>` confirmVariant `'danger'`)**: hiển thị tên + mã khuyến mãi sắp xóa.

---

## 4. Yêu Cầu Phi Chức Năng & Ràng Buộc Hiến Pháp

- **Backend-Authoritative:** Mọi quy tắc kiểm tra mã trùng, khoảng ngày, giới hạn mức giảm, quyền truy cập cơ sở, trạng thái tính toán và điều kiện xóa đều thực thi tại Backend (Domain/Application layer).
- **Zero Mock Data:** Toàn bộ KPI, danh sách khuyến mãi, danh mục Hạng phòng & Gói giá trong modal tạo/sửa đều lấy từ DB thật.
- **Zero Cross-Hotel IDOR:** Mọi endpoint đều kiểm tra `CheckHotelAccessAsync(hotelId)` từ `HotelScopedAppServiceBase`.
- **Zero Native Controls:** Toàn bộ dropdown dùng `<bh-searchable-select>`, ngày dùng `<bh-date-input>`, hộp thoại dùng `<bh-modal>`.
- **Song ngữ 100% VI/EN:** Mọi nhãn UI, trạng thái, thông báo lỗi `BusinessException` đều khai báo đầy đủ trong `vi.json`, `en.json` và đồng bộ qua `npm run sync:i18n`.

---

## 5. Trường Hợp Biên (Edge Cases)

1. **Đổi cơ sở khách sạn trên Property Selector (Manager Topbar):** Khi Manager quản lý nhiều chi nhánh chuyển từ cơ sở A sang cơ sở B, `/manager/promotions` phải tự động làm mới KPI, danh sách khuyến mãi và danh sách Hạng phòng/Gói giá dùng cho form tạo/sửa theo `HotelId` mới.
2. **Trùng mã không phân biệt hoa/thường và khoảng trắng:** Nhập `" summer26 "` khi đã tồn tại `"SUMMER26"` trong cùng cơ sở phải bị từ chối vì cùng mã chuẩn hóa `"SUMMER26"`; tuy nhiên cơ sở B khác `HotelId` vẫn có thể tạo mã `"SUMMER26"` độc lập (nếu phạm vi là theo cơ sở).
3. **Tái sử dụng mã của khuyến mãi đã xóa:** Nếu khuyến mãi cũ mã `SALE10` đã bị xóa mềm (`IsDeleted = true`), Manager được phép tạo lại khuyến mãi mới với mã `SALE10` (filtered unique index `WHERE IsDeleted = 0`).
4. **Chuyển loại giảm giá khi sửa:** Đổi từ `Percentage` (có `MaxDiscountAmount = 500000`) sang `FixedAmount` -> Backend tự động xóa `MaxDiscountAmount = null` để tránh dữ liệu dư thừa.
5. **Thay đổi múi giờ khách sạn:** Mốc `Đang diễn ra` / `Sắp diễn ra` / `Đã hết hạn` được so sánh theo ngày hiện tại của múi giờ cơ sở (`HotelTimeZoneHelper.GetHotelNow(Clock.Now, hotel.TimeZoneId).Date`).

---

## 6. Tiêu Chí Thành Công (Success Criteria)

- **SC-001:** Hotel Manager có thể tạo mới, chỉnh sửa, bật/tắt và xóa Promotion trên `/manager/promotions` hoàn chỉnh trong dưới 1 phút với 0 lỗi giao diện và 0 dữ liệu giả.
- **SC-002:** 100% quy tắc validation nghiệp vụ (mã duy nhất, định dạng mã, `% <= 100`, `EndDate >= StartDate`, `MaxUsageCount >= UsedCount`, Zero Cross-Hotel IDOR) được kiểm chứng bằng Integration Tests Backend (`PASS` 100%).
- **SC-003:** Giao diện `/manager/promotions` biên dịch Angular `ngc --noEmit` đạt 0 lỗi, 0 khóa i18n thô trên cả tiếng Việt và tiếng Anh, tuân thủ 100% Concept Operational Manager Console (`#000000` / `#00FFFF`) và Shared UI.

---

## 7. Quyết Định Đã Chốt (Clarifications — 2026-12-21)

| Mã | Chủ đề | Quyết định đã chốt |
| --- | --- | --- |
| **Q1** | Phạm vi tích hợp phía Khách hàng | **Chỉ làm Quản trị CRUD Promotion bên `/manager/promotions` trước**; tách luồng Khách hàng nhập & áp mã khuyến mãi trên `/booking` sang item roadmap sau. |
| **Q2** | Phạm vi cấp quản lý | **Theo từng cơ sở khách sạn (`HotelId`)** tại `/manager/promotions`; cả `HotelManager` và `TenantAdmin` đều thao tác theo chi nhánh đang chọn trên Property Selector (không làm `/tenant/promotions`). |
| **Q3** | Chính sách sửa & xóa khi `UsedCount > 0` | **Khóa sửa `Code` & `DiscountType`** (`BookingHotel:PromotionImmutableFieldWhenUsed`), **chặn Xóa** (`BookingHotel:PromotionInUseCannotDelete`, UI vô hiệu hóa nút Xóa & gợi ý Tạm ngưng); chỉ cho **Xóa mềm (`IsDeleted = true`)** khi `UsedCount == 0`. |

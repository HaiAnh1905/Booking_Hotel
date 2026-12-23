# Đặc Tả Chức Năng: Áp Dụng Mã Giảm Giá & Khuyến Mãi Phía Khách Hàng (RM-039)

**Nhánh / Thư mục tính năng:** `039-customer-promotion-application`  
**Ngày tạo:** 2026-12-21  
**Trạng thái:** Implemented (Verified 2026-12-21)  
**Mã Roadmap:** `RM-039`  
**Wave:** Wave 1 — Vận hành nâng cao (All-in-One OTA + Integrated PMS)  
**Module:** Customer Booking Checkout & Promotions (`PublicBookings`, `Promotions`, `Payments`)  
**Priority:** P1  
**Nguồn yêu cầu:** `/speckit.specify RM-039` — kết nối trực tiếp hệ thống `Promotion` (`RM-038`) vào luồng đặt phòng phía Khách hàng (`/booking`, `/booking/confirmation/:id`, `/my-bookings`), xác thực điều kiện & tính tiền giảm thời gian thực tại Backend, lưu snapshot bất biến trên `Booking` và đồng bộ `UsedCount` an toàn đồng thời.

---

## 1. Tổng quan (Overview)

### 1.1. Bối cảnh & Hiện trạng

Sau `RM-038`, hệ thống đã có hoàn chỉnh tầng dữ liệu và quản trị khuyến mãi bên Hotel Manager (`/manager/promotions`):

- Thực thể **`Promotion`** (`AppPromotions`, gắn `HotelId`, `TenantId`, `Code`, `Name`, `DiscountType`, `DiscountValue`, `MaxDiscountAmount`, `StartDate`, `EndDate`, `MinOrderAmount`, `MinNights`, `MaxUsageCount`, `MaxUsagePerCustomer`, `UsedCount`, `ScopeType`, `TargetIdsJson`, `IsActive`).
- Quy tắc bảo toàn đối soát `Q3`: khi `UsedCount > 0` sẽ tự động khóa `Code`/`DiscountType` và chặn xóa.

Tuy nhiên, ở phía **Khách hàng (`/booking`, `RM-015`)**, khách hàng **chưa thể nhập hoặc chọn mã giảm giá** khi đặt phòng, tổng tiền thanh toán chưa trừ ưu đãi, `Booking` chưa lưu thông tin khuyến mãi và `Promotion.UsedCount` vẫn chưa được tăng thực tế từ các đơn đặt phòng.

### 1.2. Mục tiêu của `RM-039`

Hoàn thiện luồng **Áp dụng Mã giảm giá & Khuyến mãi phía Khách hàng** chuẩn Concept Khách hàng (**Đỏ sẫm `#990000` · Đen `#000000` · Nền Trắng `#FFFFFF`**), 100% **Backend-Authoritative**, **Zero Mock Data**, chống **Race Condition** và song ngữ **VI/EN**:

1. **Kiểm tra & xem trước mức giảm thời gian thực trên `/booking`:** Khách hàng nhập mã (hoặc chọn từ danh sách gợi ý theo `Q1`) → Backend kiểm tra đủ 9 điều kiện thực tế và trả về `OriginalTotalAmount`, `DiscountAmount`, `FinalTotalAmount` ngay lập tức.
2. **Tự động tái kiểm tra khi thay đổi ngữ cảnh đơn:** Khi khách đổi ngày nhận–trả phòng hoặc đổi gói giá ngay trên `/booking`, hệ thống tự động thẩm định lại mã đang áp (cập nhật tiền giảm mới hoặc tự gỡ mã kèm thông báo lý do nếu không còn đủ điều kiện).
3. **Chốt giảm giá nguyên tử khi tạo Booking (`CreateAsync`):** Backend tái thẩm định trong vùng khóa đồng thời + transaction, lưu snapshot bất biến (`PromotionId`, `PromotionCode`, `OriginalTotalAmount`, `DiscountAmount`, `TotalAmount`) trên `Booking`, đồng bộ `ExpectedPaymentAmount` sang thanh toán VNPay / mô phỏng (`RM-016`) & `Folio` (`RM-024`), và tăng `Promotion.UsedCount` (+1).
4. **Minh bạch xuyên suốt vòng đời đơn:** Hiển thị rõ mã khuyến mãi + số tiền đã giảm trên trang **Xác nhận đặt phòng (`/booking/confirmation/:id`)**, **Đơn đặt phòng của tôi (`/my-bookings`)**, **Chi tiết đơn bên Lễ tân / Manager** và **Email xác nhận (`RM-023`)**.

---

## 2. Câu Chuyện Người Dùng (User Stories)

### US-01: Nhập hoặc chọn mã giảm giá & xem ngay tổng tiền sau giảm trên `/booking` (Priority: P1)

- **Là** Khách hàng (`Customer`) đang điền thông tin đặt phòng tại `/booking`,
- **Tôi muốn** nhập mã khuyến mãi (hoặc chọn từ các ưu đãi đang khả dụng của khách sạn) và bấm **Áp dụng**,
- **Để** thấy rõ số tiền được giảm, giá gốc bị gạch ngang và tổng tiền thực tế phải thanh toán trước khi xác nhận đặt phòng.

**Kiểm thử độc lập (Independent Test):** Mở `/booking` cho một khách sạn đang có Promotion `SUMMER20` (giảm 15%, tối đa 500.000 ₫), nhập `summer20` và bấm **Áp dụng** → thẻ Tóm tắt giá cập nhật hiển thị `Giá phòng gốc`, dòng `Giảm giá (SUMMER20): -X ₫` và `Tổng thanh toán` mới chính xác tuyệt đối; bấm **Gỡ mã** → khôi phục nguyên giá gốc.

**Kịch bản nghiệm thu (Acceptance Scenarios):**

1. **Given** khách sạn A có Promotion `SUMMER20` (`Percentage = 15%`, `MaxDiscountAmount = 500.000 ₫`, đang `Active`), đơn có tổng giá gốc `4.000.000 ₫`, **When** Khách hàng nhập `summer20` và bấm **Áp dụng**, **Then** Backend chuẩn hóa `SUMMER20`, tính mức giảm `min(4.000.000 * 15%, 500.000) = 500.000 ₫` và UI hiển thị tổng thanh toán `3.500.000 ₫`.
2. **Given** khách hàng nhập mã sai, mã của khách sạn khác, mã đã hết hạn, tạm ngưng, hết lượt dùng, chưa đủ giá trị đơn tối thiểu, chưa đủ số đêm tối thiểu hoặc không khớp Hạng phòng/Gói giá, **When** bấm **Áp dụng**, **Then** Backend từ chối kèm thông báo lỗi song ngữ chính xác lý do và giữ nguyên tổng tiền gốc.
3. **Given** khách hàng đã áp mã `MIN3NIGHTS` (yêu cầu ≥ 3 đêm) cho đơn 3 đêm, **When** khách đổi ngày lưu trú trên `/booking` xuống còn 2 đêm, **Then** hệ thống tự động thẩm định lại, gỡ mã không còn hợp lệ và thông báo rõ lý do cho khách.

---

### US-02: Chốt đơn đặt phòng với mã giảm giá an toàn đồng thời & thanh toán đúng số tiền sau giảm (Priority: P1)

- **Là** Khách hàng đã áp dụng mã giảm giá hợp lệ ở bước Đặt phòng,
- **Tôi muốn** bấm **Xác nhận đặt phòng** để hệ thống tạo đơn đúng số tiền sau giảm và chuyển sang thanh toán (nếu gói trả trước) đúng mức đã trừ ưu đãi,
- **Để** đảm bảo quyền lợi giảm giá được ghi nhận chắc chắn, không sai lệch số tiền khi thanh toán.

**Kiểm thử độc lập:** Hoàn tất đặt phòng với mã `SUMMER20` → kiểm tra DB thấy `Booking.PromotionId`, `Booking.PromotionCode == "SUMMER20"`, `Booking.OriginalTotalAmount`, `Booking.DiscountAmount`, `Booking.TotalAmount == OriginalTotalAmount - DiscountAmount`, `Promotion.UsedCount` tăng thêm 1, và cổng thanh toán nhận đúng `TotalAmount` sau giảm.

**Kịch bản nghiệm thu:**

1. **Given** Promotion còn đúng 1 lượt (`UsedCount = 9`, `MaxUsageCount = 10`), **When** Khách hàng xác nhận đặt phòng hợp lệ, **Then** đơn được tạo với số tiền đã giảm, `Promotion.UsedCount` tăng thành `10`, và khách thứ 2 cố áp cùng mã sẽ bị từ chối bằng `BookingHotel:PromotionExhausted`.
2. **Given** Promotion giới hạn `MaxUsagePerCustomer = 1`, **When** cùng một Khách hàng (`GuestId`) đã đặt 1 đơn sử dụng mã đó và cố đặt đơn thứ 2 dùng lại mã, **Then** Backend chặn bằng `BookingHotel:PromotionCustomerLimitReached`.
3. **Given** Quản lý vừa bấm **Tạm ngưng** Promotion trong lúc Khách đang ở bước Review (`/booking`), **When** Khách bấm **Xác nhận đặt phòng**, **Then** Backend tái thẩm định trong `CreateAsync` và từ chối ngay (`BookingHotel:PromotionNotActive`), không tạo đơn sai giá.
4. **Given** request bị bấm đúp với cùng `IdempotencyKey`, **When** `CreateAsync` chạy lại, **Then** trả về đơn đã tạo và **không** tăng `Promotion.UsedCount` lần thứ 2.

---

### US-03: Xem minh bạch chi tiết mã giảm giá sau khi đặt phòng (Priority: P1)

- **Là** Khách hàng đã đặt phòng có áp mã khuyến mãi,
- **Tôi muốn** nhìn thấy mã khuyến mãi, giá gốc, số tiền được giảm và tổng tiền thực trả trên trang **Xác nhận đặt phòng (`/booking/confirmation/:id`)** và **Đơn đặt phòng của tôi (`/my-bookings`)**,
- **Để** dễ dàng đối chiếu khi thanh toán hoặc làm thủ tục nhận phòng tại khách sạn.

**Kịch bản nghiệm thu:**

1. **Given** đơn đặt phòng có `PromotionCode = "SUMMER20"`, `OriginalTotalAmount = 4.000.000 ₫`, `DiscountAmount = 500.000 ₫`, `TotalAmount = 3.500.000 ₫`, **When** mở `/booking/confirmation/:id` và `/my-bookings`, **Then** hiển thị đầy đủ mã `SUMMER20`, mức giảm `-500.000 ₫` và tổng tiền `3.500.000 ₫`.
2. **Given** đơn đặt phòng không áp mã khuyến mãi (`DiscountAmount == 0`), **When** mở các màn hình trên, **Then** không hiển thị dòng giảm giá dư thừa.

---

## 3. Yêu Cầu Chức Năng (Functional Requirements)

### FR-01: Mở rộng thực thể `Booking` (1 EF Core Migration)

Bổ sung các cột bất biến trên thực thể `Booking` (`AppBookings`):

- `PromotionId` (`Guid?`, nullable — FK/index không cascade tới `AppPromotions` để bảo toàn lịch sử ngay cả khi cấu hình thay đổi).
- `PromotionCode` (`string?`, tối đa 32 ký tự — snapshot mã khuyến mãi tại thời điểm đặt).
- `OriginalTotalAmount` (`decimal(18,2)` — tổng giá phòng gốc trước giảm; với dữ liệu cũ trước migration hoặc đơn không áp mã, quy ước bằng `TotalAmount` khi trả DTO nếu bằng 0).
- `DiscountAmount` (`decimal(18,2)`, mặc định `0` — số tiền thực tế được giảm bởi Promotion).
- `TotalAmount` giữ nguyên ý nghĩa là **tổng tiền thực trả sau giảm giá** (`OriginalTotalAmount - DiscountAmount`), nhờ đó toàn bộ các phân hệ phụ thuộc (`BookingPaymentAppService`, `Folio`, `ManagerBooking`, `Frontdesk`, Báo cáo doanh thu) kế thừa chính xác số tiền thực thu mà không bị sai lệch công nợ!
- Index bổ sung: `IX_AppBookings_Promotion_Guest` trên `(PromotionId, GuestId)` có filter `[PromotionId] IS NOT NULL AND [IsDeleted] = 0` để đếm nhanh số lượt đã dùng của từng khách (`MaxUsagePerCustomer`).

### FR-02: Logic Thẩm Định & Tính Tiền Giảm Tại Backend (`PromotionDomainService`)

Xây dựng phương thức chuẩn hóa `EvaluateAndCalculateDiscount(...)` trên `PromotionDomainService` kiểm tra tuần tự 9 điều kiện:

1. Promotion tồn tại, chưa xóa mềm, thuộc đúng `HotelId` (`BookingHotel:PromotionNotFound`).
2. `IsActive == true` (`BookingHotel:PromotionNotActive`).
3. Ngày hiện tại theo múi giờ khách sạn (`HotelTimeZoneHelper.GetHotelNow(Clock.Now, hotel.TimeZoneId).Date`) nằm trong `[StartDate.Date, EndDate.Date]` — nếu `< StartDate.Date` báo `BookingHotel:PromotionNotStarted`, nếu `> EndDate.Date` báo `BookingHotel:PromotionExpired`.
4. `MaxUsageCount`: nếu có giá trị và `UsedCount >= MaxUsageCount` → `BookingHotel:PromotionExhausted`.
5. `MaxUsagePerCustomer`: đếm số đơn `Booking` hợp lệ (tính theo `Q2`) có `PromotionId == promo.Id && GuestId == currentUserId`; nếu `>= MaxUsagePerCustomer` → `BookingHotel:PromotionCustomerLimitReached`.
6. `ScopeType`:
   - `SpecificRoomTypes`: `roomTypeId` phải nằm trong `TargetIds` (`BookingHotel:PromotionNotApplicableToRoomType`).
   - `SpecificRatePlans`: `ratePlanId` phải có giá trị và nằm trong `TargetIds` (`BookingHotel:PromotionNotApplicableToRatePlan`).
7. `MinNights`: nếu có giá trị và `nights < MinNights` → `BookingHotel:PromotionMinNightsNotMet` (kèm `{MinNights}`).
8. `MinOrderAmount`: nếu có giá trị và `originalTotalAmount < MinOrderAmount` → `BookingHotel:PromotionMinOrderNotMet` (kèm `{MinOrderAmount}`).
9. Công thức tính tiền giảm (`Math.Round(..., 0, MidpointRounding.AwayFromZero)` theo VND):
   - `Percentage`: `rawDiscount = Math.Round(originalTotalAmount * (DiscountValue / 100m), 0, MidpointRounding.AwayFromZero)`; nếu `MaxDiscountAmount.HasValue` thì `discount = Math.Min(rawDiscount, MaxDiscountAmount.Value)`.
   - `FixedAmount`: `discount = Math.Round(DiscountValue, 0, MidpointRounding.AwayFromZero)`.
   - **Giới hạn tổng thanh toán tối thiểu (`Q3`):** Giá trị thanh toán cuối cùng `finalTotalAmount = originalTotalAmount - discount` bắt buộc phải `>= 10.000 ₫` (`PromotionConsts.MinPayableAmountAfterDiscount = 10_000m`). Nếu `finalTotalAmount < 10_000m`, Backend từ chối bằng `BookingHotel:PromotionFinalAmountBelowMinimum` (giữ tương thích cổng thanh toán VNPay và tránh đơn `0 ₫` bất thường).

### FR-03: API Phía Khách Hàng (`CustomerBookingController` / `CustomerBookingAppService`)

Tất cả endpoint đều tuân thủ `EnsureCustomerOnlyForBooking()` (chỉ tài khoản `Customer` thuần túy):

- **`POST /api/app/customer-bookings/preview-promotion`** (`PreviewPromotionAsync(PreviewCustomerPromotionInput input)`):
  - Input: `HotelId`, `RoomTypeId`, `RatePlanId`, `CheckInDate`, `CheckOutDate`, `Adults`, `Children`, `Rooms`, `PromotionCode`.
  - Backend tự tính lại báo giá thực tế (`EvaluateSelectionAsync`) + thẩm định mã qua `PromotionDomainService` → trả về `CustomerPromotionPreviewDto`: `PromotionId`, `Code`, `Name`, `DiscountType`, `DiscountValue`, `MaxDiscountAmount`, `OriginalTotalAmount`, `DiscountAmount`, `FinalTotalAmount`, `ExpectedPaymentAmount`.
- **Gợi ý danh sách mã khả dụng trên `/booking` (`Q1`):**
  - Trả về danh sách `AvailablePromotions` (`List<CustomerAvailablePromotionDto>`) ngay trong `CustomerBookingCheckoutContextDto` (từ `PrepareAsync`), liệt kê toàn bộ các Promotion thuộc `HotelId` đang thỏa mãn đồng thời 9 điều kiện + ngưỡng thanh toán tối thiểu `>= 10.000 ₫` (`Q3`) cho lựa chọn phòng/gói giá/ngày/khách hàng hiện tại, kèm số tiền tiết kiệm dự kiến (`EstimatedDiscountAmount`), sắp xếp theo mức giảm cao nhất trước.
  - Khách hàng có thể bấm **Áp dụng** 1 chạm ngay trên thẻ mã gợi ý hoặc tự nhập mã thủ công vào ô nhập mã.
- **Tích hợp vào `CreateAsync(CreateCustomerBookingInput input)`:**
  - Bổ sung trường tùy chọn `string? PromotionCode` trên `CreateCustomerBookingInput`.
  - Trong vùng khóa chống xung đột (`IStayInventoryLockProvider`) + transaction:
    - Nếu có `PromotionCode`, tái thẩm định toàn bộ 9 điều kiện trên giá mới nhất; tính `DiscountAmount` & `FinalTotalAmount`.
    - So sánh `ExpectedTotalAmount` của client với `FinalTotalAmount` (chênh lệch ≥ 1 ₫ → `BookingHotel:PriceChangedDuringCheckout`).
    - Lưu `PromotionId`, `PromotionCode`, `OriginalTotalAmount`, `DiscountAmount`, `TotalAmount = FinalTotalAmount`, `ExpectedPaymentAmount = CalculateExpectedPaymentAmount(FinalTotalAmount, paymentPolicy)`.
    - Tăng `Promotion.IncrementUsedCount(1)` và lưu trong cùng transaction.
- **Hoàn lượt dùng khi hủy đơn / quá hạn thanh toán (`Q2`):**
  - Khi đơn đặt phòng có `PromotionId.HasValue` chuyển sang `BookingStatus.Cancelled` (qua `CustomerBookingAppService.CancelAsync`, `ManagerBookingAppService.CancelAsync`, hoặc `PendingPaymentExpirationWorker.CancelExpiredPendingPaymentsAsync`) hoặc `BookingStatus.Rejected` (`ManagerBookingAppService.RejectAsync`), hệ thống tự động gọi `Promotion.DecrementUsedCount(1)` (chặn sàn `>= 0`) trong cùng transaction.
  - Khi kiểm tra `MaxUsagePerCustomer`, chỉ đếm các `Booking` có `PromotionId == promo.Id && GuestId == currentUserId && BookingStatus != BookingStatus.Cancelled && BookingStatus != BookingStatus.Rejected` → giải phóng tức thì hạn mức cho khách hàng khi đơn bị hủy/quá hạn.

### FR-04: Hiển Thị Trên Giao Diện Khách Hàng (`/booking`, `/booking/confirmation/:id`, `/my-bookings`)

- **Trang `/booking` (`BookingCheckoutComponent`):**
  - Thêm hộp **Mã giảm giá / Khuyến mãi** trong cột tóm tắt đơn (trước khối Tổng tiền) với ô nhập mã tự viết hoa, nút **Áp dụng** (có trạng thái loading), nút **Gỡ mã** khi đã áp, hiển thị chip mã đang áp kèm tên chương trình & số tiền tiết kiệm.
  - Khối Tổng thanh toán hiển thị rõ: `Giá gốc` (gạch ngang nhẹ khi có giảm), `Giảm giá (CODE)` màu xanh lá (`-X ₫`), và `Tổng thanh toán` màu đỏ sẫm `#990000` nổi bật.
  - Khi đổi ngày lưu trú (`applyNewDates`) hoặc đổi gói giá (`selectRatePlan`), tự động gọi lại `previewPromotion` cho mã đang áp: nếu vẫn hợp lệ → cập nhật mức giảm mới; nếu không còn hợp lệ → tự gỡ mã và hiển thị toast/cảnh báo giải thích lý do.
  - Tại Bước 2 (Review), hiển thị rõ tóm tắt mã khuyến mãi & tiền giảm trước khi bấm Xác nhận.
- **Trang `/booking/confirmation/:id` & `/my-bookings`:**
  - Hiển thị chip mã khuyến mãi (`PromotionCode`) + dòng `Giá gốc` / `Giảm giá (-X ₫)` cạnh tổng tiền khi `DiscountAmount > 0`.

---

## 4. Yêu Cầu Phi Chức Năng & Ràng Buộc Hiến Pháp

- **Backend-Authoritative:** Frontend tuyệt đối không tự tính giảm giá để gửi lên tạo đơn; mọi số tiền giảm đều do `PromotionDomainService` + `CustomerBookingAppService` tính toán lại từ DB.
- **Customer-Only Enforcement:** Tuân thủ nghiêm quy tắc chỉ tài khoản `Customer` thuần túy mới được gọi `preview-promotion` và `CreateAsync`.
- **Concurrency Safety:** Tăng `Promotion.UsedCount` nằm trong transaction có khóa chống race condition, đảm bảo không bao giờ vượt `MaxUsageCount` và không cộng trùng khi retry `IdempotencyKey`.
- **Zero Mock Data & 100% Song ngữ VI/EN:** Đồng bộ đầy đủ `vi.json`, `en.json` và `npm run sync:i18n`.

---

## 5. Trường Hợp Biên (Edge Cases)

1. **Khách đổi ngày hoặc đổi gói giá sau khi đã áp mã:** Tự động gọi lại `preview-promotion` với tiêu chí mới; nếu mã không còn đạt `MinNights`/`MinOrderAmount`/phạm vi gói giá → tự gỡ mã và thông báo rõ lý do để khách không bị bất ngờ ở bước xác nhận.
2. **Quản lý sửa hoặc tạm ngưng Promotion giữa lúc khách đang điền form:** `CreateAsync` luôn đọc bản ghi `Promotion` mới nhất từ DB và kiểm tra lại toàn bộ điều kiện + so khớp `ExpectedTotalAmount` trước khi chốt đơn.
3. **Khách nhập mã có khoảng trắng hoặc chữ thường (`" summer26 "`):** Chuẩn hóa tự động thành `"SUMMER26"`.
4. **Hết hạn thanh toán `PendingPayment` hoặc bấm đúp nút Xác nhận:** Idempotency đảm bảo không trừ lượt 2 lần; hoàn lượt (nếu chọn ở `Q2`) không bao giờ đẩy `UsedCount` xuống dưới `0`.

---

## 6. Tiêu Chí Thành Công (Success Criteria)

- **SC-001:** Khách hàng nhập/áp mã hợp lệ trên `/booking` nhận kết quả tính giảm giá chính xác tức thì, chốt đơn lưu đầy đủ `PromotionId`/`PromotionCode`/`OriginalTotalAmount`/`DiscountAmount`/`TotalAmount` và thanh toán online (nếu trả trước) đúng số tiền sau giảm.
- **SC-002:** 100% quy tắc kiểm tra điều kiện (mã sai, hết hạn, tạm ngưng, hết lượt tổng, vượt lượt/khách, sai hạng phòng/gói giá, thiếu đêm, thiếu giá trị đơn, idempotency, hoàn lượt theo `Q2`) đều có Integration Tests Backend PASS 100%.
- **SC-003:** Angular biên dịch `ngc --noEmit` đạt 0 lỗi, 0 khóa i18n thô trên cả tiếng Việt và tiếng Anh.

---

## 7. Quyết Định Đã Chốt (Clarifications — 2026-12-21)

| Mã | Chủ đề | Quyết định đã chốt |
| --- | --- | --- |
| **Q1** | Gợi ý mã khả dụng trên `/booking` | **Có cả ô tự nhập mã thủ công VÀ danh sách gợi ý các mã đang khả dụng** (trả kèm trong `PrepareAsync`, sắp xếp theo mức tiết kiệm cao nhất) để khách bấm chọn ngay 1 chạm. |
| **Q2** | Hoàn lượt dùng khi hủy đơn / hết hạn thanh toán | **Tự động hoàn 1 lượt `UsedCount` (`Math.Max(0, UsedCount - 1)`)** và không tính đơn `Cancelled` / `Rejected` vào hạn mức `MaxUsagePerCustomer` khi khách hủy, quản lý hủy/từ chối hoặc hết hạn `PendingPayment`. |
| **Q3** | Giới hạn khi `FixedAmount` ≥ tổng đơn | **Chặn không cho tổng thanh toán cuối cùng nhỏ hơn `10.000 ₫`** (`BookingHotel:PromotionFinalAmountBelowMinimum`) để giữ tương thích tuyệt đối với cổng thanh toán VNPay và tránh đơn `0 ₫`. |

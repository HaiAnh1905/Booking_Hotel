# Kế Hoạch Triển Khai Kỹ Thuật: Áp Dụng Mã Giảm Giá & Khuyến Mãi Phía Khách Hàng (RM-039)

**Nhánh / Thư mục:** `039-customer-promotion-application`  
**Ngày tạo:** 2026-12-21  
**Spec:** [spec.md](./spec.md)  
**Trạng thái:** Ready for Tasks (`/speckit.tasks RM-039`)  
**Database Migrations:** **1 EF Core Migration** (`Add_Booking_Promotion_Fields` — bổ sung 4 cột snapshot khuyến mãi + filtered index trên `AppBookings`, áp dụng qua `DbMigrator` trên Host & toàn bộ Tenant)

---

## 1. Kiến Trúc & Quyết Định Kỹ Thuật

### 1.1. Áp Dụng Đúng 3 Quyết Định Clarify (`Session 2026-12-21`)
- **Q1 (Ô tự nhập mã + Danh sách gợi ý mã khả dụng trên `/booking`):**
  - Mở rộng `CustomerBookingCheckoutContextDto` (trả từ `PrepareAsync`) thêm `List<CustomerAvailablePromotionDto> AvailablePromotions`.
  - Backend tự động quét các `Promotion` thuộc `HotelId`, kiểm tra đầy đủ 9 điều kiện + ngưỡng tối thiểu `>= 10.000 ₫` (`Q3`) cho ngữ cảnh phòng/gói giá/ngày/khách hàng hiện tại, tính sẵn `EstimatedDiscountAmount` và sắp xếp giảm dần theo mức tiết kiệm cao nhất.
  - Trên `/booking`, khách có thể bấm **Áp dụng** 1 chạm từ danh sách gợi ý hoặc nhập mã thủ công vào ô nhập mã.
- **Q2 (Tự động hoàn 1 lượt `UsedCount` & giải phóng hạn mức `MaxUsagePerCustomer` khi hủy/hết hạn):**
  - Thêm phương thức `Promotion.DecrementUsedCount(int delta = 1)` (chặn sàn `Math.Max(0, UsedCount - delta)`).
  - Gọi hoàn 1 lượt `UsedCount` trong cùng transaction khi chuyển trạng thái đơn có `PromotionId.HasValue` sang `Cancelled` / `Rejected` tại 4 điểm:
    1. `CustomerBookingAppService.CancelAsync` (khách tự hủy đơn)
    2. `PendingPaymentExpirationWorker.CancelExpiredPendingPaymentsAsync` (quá hạn thanh toán `PendingPayment`)
    3. `ManagerBookingAppService` (quản lý hủy/từ chối đơn)
    4. `FrontdeskReservationAppService` (lễ tân hủy đơn chờ thanh toán/xác nhận)
  - Khi kiểm tra `MaxUsagePerCustomer`, chỉ đếm các `Booking` có `PromotionId == promo.Id && GuestId == currentUserId && BookingStatus != BookingStatus.Cancelled && BookingStatus != BookingStatus.Rejected`.
- **Q3 (Tổng thanh toán cuối cùng bắt buộc `>= 10.000 ₫`):**
  - Khai báo hằng số `PromotionConsts.MinPayableAmountAfterDiscount = 10_000m`.
  - Trong `PromotionDomainService.EvaluateAndCalculateDiscount(...)`: sau khi tính `discountAmount`, nếu `originalTotalAmount - discountAmount < PromotionConsts.MinPayableAmountAfterDiscount`, ném `BusinessException("BookingHotel:PromotionFinalAmountBelowMinimum")`.

### 1.2. Domain & EF Core (`BookingHotel.Domain.Shared`, `Domain`, `EntityFrameworkCore`)
- **`PromotionConsts` (`PromotionEnums.cs`):** thêm `public const decimal MinPayableAmountAfterDiscount = 10_000m;`.
- **`Promotion.cs`:** thêm `public void DecrementUsedCount(int delta = 1)` (an toàn không bao giờ `< 0`).
- **`PromotionDomainService.cs`:**
  - Thêm `PromotionEvaluationResult` (`Promotion`, `OriginalTotalAmount`, `DiscountAmount`, `FinalTotalAmount`).
  - Thêm `EvaluateAndCalculateDiscount(Promotion? promotion, Guid hotelId, Guid roomTypeId, Guid? ratePlanId, int nights, decimal originalTotalAmount, DateTime hotelToday, int customerUsedCount)`:
    - Kiểm tra tuần tự đủ 9 điều kiện + ngưỡng `>= 10.000 ₫` (`Q3`), ném mã lỗi `BookingHotel:Promotion*` song ngữ rõ ràng cho từng nguyên nhân.
  - Thêm `TryEvaluateDiscount(...)` (không throw) để dùng khi lọc danh sách `AvailablePromotions` trong `PrepareAsync` (`Q1`).
- **`Booking.cs` & `BookingHotelDbContext.cs`:**
  - Bổ sung 4 cột snapshot bất biến trên `Booking`:
    - `Guid? PromotionId`
    - `string? PromotionCode` (`MaxLength(32)`)
    - `decimal OriginalTotalAmount` (`HasPrecision(18, 2)`)
    - `decimal DiscountAmount` (`HasPrecision(18, 2)`, default `0`)
  - `Booking.TotalAmount` vẫn giữ là **tổng thanh toán cuối cùng sau giảm** (`OriginalTotalAmount - DiscountAmount`) → tự động khớp 100% với VNPay (`RM-016`), `Folio` (`RM-024`), Báo cáo & Quản lý công nợ.
  - Bổ sung index: `IX_AppBookings_Promotion_Guest` trên `(PromotionId, GuestId)` với `.HasFilter("[PromotionId] IS NOT NULL AND [IsDeleted] = 0")`.
  - Tạo EF Core Migration `Add_Booking_Promotion_Fields` và chạy `DbMigrator` trên Host & toàn bộ Tenant.

### 1.3. Backend Application & HttpApi (`CustomerBookingAppService`, `CustomerBookingController`, Cancel/Expiration Workers)
- **`CustomerBookingDtos.cs`:**
  - Thêm `CustomerAvailablePromotionDto` (`Id`, `Code`, `Name`, `Description`, `DiscountType`, `DiscountValue`, `MaxDiscountAmount`, `EndDate`, `EstimatedDiscountAmount`, `FinalTotalAmount`).
  - Thêm `PreviewCustomerPromotionInput` & `CustomerPromotionPreviewDto`.
  - Mở rộng `CustomerBookingCheckoutContextDto` thêm `List<CustomerAvailablePromotionDto> AvailablePromotions`.
  - Mở rộng `CreateCustomerBookingInput` thêm `string? PromotionCode`.
  - Mở rộng `CustomerBookingSummaryDto` & `CustomerBookingDetailDto` thêm `PromotionCode`, `OriginalTotalAmount`, `DiscountAmount`.
- **`ICustomerBookingAppService` & `CustomerBookingController`:**
  - Bổ sung `POST /api/app/customer-bookings/preview-promotion` (`PreviewPromotionAsync`, kiểm tra `EnsureCustomerOnlyForBooking()`).
- **`CustomerBookingAppService`:**
  - Inject `IRepository<Promotion, Guid>? promotionRepository` và `PromotionDomainService? promotionDomainService` (optional DI để không làm vỡ bất kỳ constructor test cũ nào, nhưng luôn được ABP autofac tự động resolve trong runtime & integration tests).
  - `PrepareAsync`: tính `AvailablePromotions` (`Q1`) cho đúng `hotel`, `roomType`, `ratePlan`, `nights`, `quote.TotalPayableAmount`, `currentUserId`.
  - `PreviewPromotionAsync`: tính live quote qua `EvaluateSelectionAsync` + kiểm tra mã qua `EvaluateAndCalculateDiscount` + tính lại `ExpectedPaymentAmount`.
  - `CreateAsync`: trong vùng lock + transaction:
    - Nếu `PromotionCode` được truyền lên: tái thẩm định Promotion mới nhất trong DB (`EnsureCustomerOnlyForBooking()` đã chặn non-customer), tính `DiscountAmount` & `FinalTotalAmount`, so sánh `ExpectedTotalAmount` với `FinalTotalAmount`, lưu `PromotionId`, `PromotionCode`, `OriginalTotalAmount = quote.TotalPayableAmount`, `DiscountAmount`, `TotalAmount = FinalTotalAmount`, `ExpectedPaymentAmount`, và gọi `promotion.IncrementUsedCount(1)` + `_promotionRepository.UpdateAsync(promotion)` (chỉ khi không phải replay `IdempotencyKey`).
    - Nếu không có mã: lưu `OriginalTotalAmount = quote.TotalPayableAmount`, `DiscountAmount = 0`, `TotalAmount = quote.TotalPayableAmount`.
  - `CancelAsync`: khi hủy thành công đơn có `PromotionId.HasValue` → hoàn `Promotion.DecrementUsedCount(1)` (`Q2`).
- **`PendingPaymentExpirationWorker`, `ManagerBookingAppService`, `FrontdeskReservationAppService`:**
  - Khi hủy/từ chối đơn có `PromotionId.HasValue` → hoàn `Promotion.DecrementUsedCount(1)` trong cùng transaction (`Q2`).

### 1.4. Frontend Angular (`/booking`, `/booking/confirmation/:id`, `/my-bookings`)
- **`customer-booking.models.ts` & `customer-booking.service.ts`:**
  - Cập nhật DTO models + thêm `previewPromotion(input)` (`POST /api/app/customer-bookings/preview-promotion`, `{ skipHandleError: true }`).
- **`booking-checkout.component.{ts,html,scss}`:**
  - Thêm khối **Mã giảm giá / Khuyến mãi** trong cột tóm tắt đơn (ngay trước khối Tổng tiền) với:
    - Ô nhập mã tự viết hoa + nút **Áp dụng** (có loading spinner) + lỗi inline rõ ràng.
    - Chip mã đang áp dụng (hiển thị `Code`, tên chương trình, số tiền giảm `-X ₫` và nút **Gỡ mã**).
    - Danh sách gợi ý các mã khả dụng (`ctx.availablePromotions`, `Q1`) với tên, mã, số tiền tiết kiệm dự kiến và nút **Chọn ngay** 1 chạm.
  - Cập nhật khối Tổng tiền & bước Review (`step() === 'review'`): hiển thị `Giá gốc` (gạch ngang khi có giảm), `Giảm giá (CODE)` màu xanh lá (`-X ₫`), `Tổng thanh toán` màu đỏ `#990000` và `Số tiền cần thanh toán ngay` (nếu trả trước) theo `effectiveExpectedPaymentAmount()`.
  - Cập nhật `confirmBooking()` gửi `promotionCode` + `expectedTotalAmount = effectiveFinalTotalAmount()`.
  - Khi đổi ngày (`applyNewDates`) hoặc đổi gói giá (`switchRatePlan`), tự động gọi lại `previewPromotion` cho mã đang áp: cập nhật mức giảm mới nếu vẫn hợp lệ, hoặc tự gỡ mã kèm toast giải thích lý do nếu không còn đạt điều kiện.
- **`booking-confirmation.component.html` & `my-bookings.component.html`:**
  - Hiển thị chip `PromotionCode` + dòng `Giá gốc` / `Giảm giá (-X ₫)` khi `discountAmount > 0`.
- **Song ngữ VI/EN:** Thêm toàn bộ khóa `BookingHotel:Promotion*` (lỗi áp mã) và `CustomerBooking:Promo*` vào `vi.json`, `en.json` và chạy `npm run sync:i18n`.

---

## 2. Cấu Trúc Tệp Triển Khai

### 2.1. Backend (`BookingHotel/`)
| Layer | Tệp | Thay đổi |
| --- | --- | --- |
| `Domain.Shared` | `Promotions/PromotionEnums.cs`, `Localization/BookingHotel/vi.json`, `en.json` | Thêm `MinPayableAmountAfterDiscount = 10_000m` & khóa song ngữ áp mã phía khách hàng |
| `Domain` | `Promotions/Promotion.cs`, `Promotions/PromotionDomainService.cs`, `Bookings/Booking.cs` | Thêm `DecrementUsedCount`, `EvaluateAndCalculateDiscount`, `TryEvaluateDiscount`, 4 cột snapshot khuyến mãi trên `Booking` |
| `EntityFrameworkCore` | `BookingHotelDbContext.cs` + `Migrations/*_Add_Booking_Promotion_Fields.cs` | Cấu hình cột & filtered index `IX_AppBookings_Promotion_Guest`, chạy `DbMigrator` |
| `Application.Contracts` | `PublicBookings/Dtos/CustomerBookingDtos.cs`, `PublicBookings/ICustomerBookingAppService.cs` | Thêm DTOs preview/available promotions & trường `PromotionCode`/`OriginalTotalAmount`/`DiscountAmount` |
| `Application` | `PublicBookings/CustomerBookingAppService.cs`, `Payments/PendingPaymentExpirationWorker.cs`, `Manager/Bookings/ManagerBookingAppService.cs`, `Frontdesk/FrontdeskReservationAppService.cs` | Tích hợp `PrepareAsync`, `PreviewPromotionAsync`, `CreateAsync` (atomic `UsedCount++`), và hoàn lượt `UsedCount--` (`Q2`) |
| `HttpApi` | `Controllers/PublicBookings/CustomerBookingController.cs` | Thêm `[HttpPost("preview-promotion")]` |
| `Application.Tests` / `EntityFrameworkCore.Tests` | `PublicBookings/CustomerBookingPromotionTests.cs` | Kiểm thử đầy đủ 9 điều kiện, `AvailablePromotions` (`Q1`), `UsedCount++` + Idempotency, hoàn lượt khi hủy (`Q2`), ngưỡng tối thiểu `10.000 ₫` (`Q3`) |

### 2.2. Frontend (`BookingHotel/angular/src/app/`)
| Tệp | Thay đổi |
| --- | --- |
| `public/models/customer-booking.models.ts` | Thêm `CustomerAvailablePromotionDto`, `PreviewCustomerPromotionInput`, `CustomerPromotionPreviewDto`, mở rộng Checkout/Summary/Detail DTOs |
| `public/services/customer-booking.service.ts` | Thêm `previewPromotion(input)` |
| `public/booking/booking-checkout/booking-checkout.component.{ts,html,scss}` | Hộp nhập mã + danh sách mã gợi ý (`Q1`), tính lại tổng tiền & tự tái thẩm định khi đổi ngày/gói giá, gửi `promotionCode` khi tạo đơn |
| `public/booking/booking-confirmation/booking-confirmation.component.html` | Hiển thị mã khuyến mãi & số tiền giảm trên trang Xác nhận |
| `public/booking/my-bookings/my-bookings.component.html` | Hiển thị mã khuyến mãi & số tiền giảm trên Đơn đặt phòng của tôi |
| `shared/localization/fallback-localizations.ts` | Đồng bộ qua `npm run sync:i18n` |

---

## 3. Kiểm Tra Hiến Pháp Dự Án
- [x] **1 EF Core Migration duy nhất** (`Add_Booking_Promotion_Fields`) áp dụng qua `DbMigrator`.
- [x] **Backend-Authoritative & Concurrency-Safe:** Không tin số tiền giảm từ client; tăng/hoàn `UsedCount` trong transaction có khóa.
- [x] **Customer-Only Enforcement:** Chỉ tài khoản `Customer` thuần túy được áp mã & đặt phòng.
- [x] **Zero Mock Data & 100% Song ngữ VI/EN:** Không để sót bất kỳ khóa localization nào.

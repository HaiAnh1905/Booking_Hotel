# Danh Sách Công Việc (Tasks): Áp Dụng Mã Giảm Giá & Khuyến Mãi Phía Khách Hàng (RM-039)

**Feature:** `039-customer-promotion-application`  
**Plan:** [plan.md](./plan.md) | **Spec:** [spec.md](./spec.md)  
**Database Migrations:** **1 EF Core Migration** (`Add_Booking_Promotion_Fields` — bổ sung 4 cột snapshot khuyến mãi + filtered index trên `AppBookings`, áp dụng qua `DbMigrator`)

---

## Phase 1 — Domain, Booking Schema Migration & Localization

- [x] **T001** [P] Cập nhật `PromotionConsts` (`PromotionEnums.cs`: thêm `MinPayableAmountAfterDiscount = 10_000m`), `Promotion.cs` (thêm `DecrementUsedCount(int delta = 1)`), và `PromotionDomainService.cs` (thêm `PromotionEvaluationResult`, `EvaluateAndCalculateDiscount(...)` kiểm tra đủ 9 điều kiện + ngưỡng `>= 10.000 ₫` theo `Q3`, và `TryEvaluateDiscount(...)`).
- [x] **T002** Cập nhật `Booking.cs` và `BookingHotelDbContext.cs` thêm `PromotionId`, `PromotionCode`, `OriginalTotalAmount`, `DiscountAmount` + filtered index `IX_AppBookings_Promotion_Guest`, tạo EF Core Migration `Add_Booking_Promotion_Fields` và chạy `DbMigrator` (từ `src/BookingHotel.DbMigrator`) áp dụng lên Host & toàn bộ Tenant.
- [x] **T003** [P] Bổ sung đầy đủ khóa song ngữ `BookingHotel:PromotionNotFound` / `PromotionNotActive` / `PromotionNotStarted` / `PromotionExpired` / `PromotionExhausted` / `PromotionCustomerLimitReached` / `PromotionNotApplicableToRoomType` / `PromotionNotApplicableToRatePlan` / `PromotionMinNightsNotMet` / `PromotionMinOrderNotMet` / `PromotionFinalAmountBelowMinimum` và `CustomerBooking:Promo*` vào `vi.json`, `en.json`, rồi chạy `npm run sync:i18n`.

---

## Phase 2 — Backend Customer Booking API & Usage Release (`Q1`–`Q3`)

- [x] **T004** Cập nhật `CustomerBookingDtos.cs` & `ICustomerBookingAppService.cs` thêm `CustomerAvailablePromotionDto`, `PreviewCustomerPromotionInput`, `CustomerPromotionPreviewDto`, mở rộng `CustomerBookingCheckoutContextDto` (`AvailablePromotions`), `CreateCustomerBookingInput` (`PromotionCode`), `CustomerBookingSummaryDto` & `CustomerBookingDetailDto` (`PromotionCode`, `OriginalTotalAmount`, `DiscountAmount`), và khai báo `PreviewPromotionAsync`.
- [x] **T005** Triển khai trong `CustomerBookingAppService.cs` & `CustomerBookingController.cs`:
  - `PrepareAsync`: tính và trả danh sách `AvailablePromotions` sắp xếp theo mức tiết kiệm cao nhất (`Q1`).
  - `PreviewPromotionAsync` (`POST /api/app/customer-bookings/preview-promotion`, kiểm tra `EnsureCustomerOnlyForBooking()`).
  - `CreateAsync`: tái thẩm định mã trong vùng lock + transaction, tính `DiscountAmount`/`FinalTotalAmount`, so sánh `ExpectedTotalAmount`, lưu snapshot lên `Booking`, tính lại `ExpectedPaymentAmount`, và tăng `Promotion.IncrementUsedCount(1)` (không tăng trùng khi replay `IdempotencyKey`).
  - Trả `PromotionCode`, `OriginalTotalAmount`, `DiscountAmount` trong `BuildBookingDetailDtoAsync`, `BuildBookingDetailFromSnapshot` và `GetMyBookingsAsync`.
- [x] **T006** Triển khai hoàn lượt `Promotion.DecrementUsedCount(1)` (`Q2`) khi đơn có `PromotionId.HasValue` chuyển sang `Cancelled` / `Rejected` tại:
  - `CustomerBookingAppService.CancelAsync`
  - `PendingPaymentExpirationWorker.CancelExpiredPendingPaymentsAsync`
  - `ManagerBookingAppService` (hủy / từ chối đơn)
  - `FrontdeskReservationAppService` (lễ tân hủy đơn)

---

## Phase 3 — Frontend Checkout, Confirmation & My Bookings UI

- [x] **T007** [P] Cập nhật `public/models/customer-booking.models.ts` và `public/services/customer-booking.service.ts` (thêm DTOs khuyến mãi và phương thức `previewPromotion` với `{ skipHandleError: true }`).
- [x] **T008** Cập nhật `public/booking/booking-checkout/booking-checkout.component.{ts,html,scss}`:
  - Thêm hộp **Mã khuyến mãi** (ô nhập mã tự viết hoa + nút Áp dụng + thông báo lỗi inline + chip mã đang áp kèm nút Gỡ mã).
  - Hiển thị danh sách gợi ý các mã khả dụng (`ctx.availablePromotions`, `Q1`) với số tiền tiết kiệm dự kiến & nút **Chọn ngay** 1 chạm.
  - Cập nhật cột Tóm tắt giá và Bước 2 (Review) hiển thị `Giá gốc` (gạch ngang khi có giảm), `Giảm giá (CODE)` màu xanh lá và `Tổng thanh toán` / `Cần thanh toán ngay` sau giảm; gửi `promotionCode` & `expectedTotalAmount` sau giảm khi `confirmBooking()`.
  - Tự động tái kiểm tra mã khi đổi ngày (`applyNewDates`) hoặc đổi gói giá (`switchRatePlan`), tự gỡ mã kèm thông báo nếu không còn hợp lệ.
- [x] **T009** [P] Cập nhật `public/booking/booking-confirmation/booking-confirmation.component.html` và `public/booking/my-bookings/my-bookings.component.html` hiển thị chip mã khuyến mãi (`PromotionCode`), giá gốc và số tiền đã giảm (`-X ₫`) khi `discountAmount > 0`.

---

## Phase 4 — Kiểm Thử & Nghiệm Thu

- [x] **T010** Tạo `BookingHotel/test/BookingHotel.EntityFrameworkCore.Tests/PublicBookings/CustomerBookingPromotionTests.cs` kiểm thử đầy đủ: `PrepareAsync` trả `AvailablePromotions` (`Q1`), `PreviewPromotionAsync` & `CreateAsync` tính giảm đúng `%` có trần & `FixedAmount`, lưu snapshot & tăng `UsedCount` (không cộng trùng khi replay `IdempotencyKey`), kiểm tra các lỗi điều kiện (hết hạn, tạm ngưng, sai hạng phòng, thiếu đêm, thiếu đơn tối thiểu, vượt lượt tổng/khách, tổng sau giảm `< 10.000 ₫` theo `Q3`), và hoàn lượt `UsedCount` + giải phóng `MaxUsagePerCustomer` khi hủy đơn (`Q2`). Sau đó kiểm chứng tuần tự: audit i18n (`ALL_KEYS_FOUND`) → Angular `ngc --noEmit` (0 Errors) → `dotnet build` (0 Errors) → `CustomerBookingPromotionTests` + `CustomerBookingAppServiceTests` PASS 100% → cập nhật `tasks.md`, `spec.md` → `Implemented` và `RM-039` → `xong` trong `docs/roadmap.md`.

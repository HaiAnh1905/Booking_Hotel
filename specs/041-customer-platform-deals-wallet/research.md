# Nghiên Cứu Kỹ Thuật (Phase 0 Research): Nhận Ưu Đãi Nền Tảng, Ví Voucher & Cộng Dồn Khi Đặt Phòng (RM-041)

**Feature:** `041-customer-platform-deals-wallet` (`RM-041`)  
**Ngày tạo:** 2026-12-22  
**Spec:** [spec.md](./spec.md)

---

## 1. Kiến Trúc Lưu Trữ Ví Ưu Đãi & Snapshot Đối Soát Trên `Booking`

- **Decision:** Thực hiện **1 EF Core Migration duy nhất** (`Add_Customer_Claimed_Promotions_And_Booking_Platform_Fields`) gồm 2 phần:
  1. Tạo bảng Host `AppCustomerClaimedPromotions` cho thực thể mới `CustomerClaimedPromotion : CreationAuditedEntity<Guid>` (KHÔNG implement `IMultiTenant`, giống `CustomerFavoriteHotel` của `RM-036` và `PlatformPromotion` của `RM-040`), có Unique Index `(UserId, PlatformPromotionId)` chống nhận trùng ở tầng CSDL.
  2. Mở rộng bảng `AppBookings` thêm 3 cột bất biến (`PlatformPromotionId`, `PlatformPromotionCode`, `PlatformDiscountAmount` mặc định `0`) và Filtered Index `IX_AppBookings_PlatformPromotion_Guest` (`[PlatformPromotionId] IS NOT NULL AND [IsDeleted] = 0`).
- **Rationale:**
  - Tách bạch tuyệt đối 2 khoản giảm giá trên `Booking`: `DiscountAmount` (do Khách sạn tài trợ, `RM-038`/`RM-039`) và `PlatformDiscountAmount` (do Nền tảng **Booking Hotel** tài trợ, `RM-040`/`RM-041`), phục vụ trực tiếp đối soát tài chính Platform ↔ Hotel (`Q2: Custom`).
  - `Booking.TotalAmount` giữ nguyên ngữ nghĩa là **số tiền thực trả cuối cùng** (`OriginalTotalAmount - DiscountAmount - PlatformDiscountAmount`), đảm bảo toàn bộ phân hệ thanh toán VNPay/mô phỏng (`RM-016`), `Folio` (`RM-024`), công nợ Lễ tân và báo cáo hoạt động khớp 100% không phải sửa logic kế toán hiện có.
- **Alternatives considered:**
  - *Gộp chung giảm giá Khách sạn và Nền tảng vào một cột `DiscountAmount`:* Bị loại vì mất khả năng tách bạch đối soát tài chính giữa Platform và Hotel (vi phạm trực tiếp yêu cầu `Q2: Custom`).

---

## 2. Cơ Chế Bắt Buộc Nhận Vào Ví Trước Khi Dùng (`Q1: B`) & Không Trừ `UsedCount` Khi Nhận (`Q3: A`)

- **Decision:**
  - Endpoint `POST /api/app/public/platform-promotions/{id}/claim` kiểm tra `PlatformPromotion` tồn tại, `IsActive == true`, chưa hết hạn (`platformToday <= EndDate.Date`), chưa hết lượt (`MaxUsageCount == null || UsedCount < MaxUsageCount`) và tài khoản là `Customer`. Nếu đã có bản ghi `(CurrentUser.Id, platformPromotionId)` → trả về bản ghi hiện có (idempotent, `AlreadyClaimed = true`); nếu chưa có → chèn mới vào `AppCustomerClaimedPromotions` và **KHÔNG tăng `PlatformPromotion.UsedCount`**.
  - Tại `PrepareAsync` trên `/booking`, hệ thống chỉ truy vấn các `PlatformPromotion` nằm trong `AppCustomerClaimedPromotions` của `CurrentUser.Id` để trả về danh sách `ClaimedPlatformPromotions`.
  - Tại `PreviewPromotionAsync` và `CreateAsync`, trước khi tính giảm giá nền tảng, Backend bắt buộc kiểm tra `_claimedPromotionRepository.AnyAsync(c => c.UserId == currentUserId && c.PlatformPromotionId == platformPromo.Id)` — nếu chưa có thì ném `BusinessException("BookingHotel:PlatformPromotionNotClaimed")`.
- **Rationale:** Thực thi nghiêm ngặt `Q1: B` ở cả tầng giao diện lẫn máy chủ (Zero Bypass), đồng thời đảm bảo `Q3: A` tránh tình trạng người dùng gom mã giữ chỗ mà không đặt phòng.

---

## 3. Công Thức Cộng Dồn Nối Tiếp & Kiểm Tra `MinOrderAmount` Trên Giá Gốc (`Q2: Custom`)

- **Decision:** Mở rộng `PromotionDomainService` thêm phương thức `EvaluatePlatformDiscount(...)` và `TryEvaluatePlatformDiscount(...)` thực hiện đúng 4 bước nối tiếp:
  1. `HotelDiscount`: tính trên `OriginalTotalAmount` (nếu có mã Khách sạn, `MinOrderAmount` kiểm tra trên `OriginalTotalAmount`).
  2. `AfterHotel = OriginalTotalAmount - HotelDiscount`.
  3. `PlatformDiscount`:
     - Kiểm tra `MinOrderAmount` của mã Nền tảng trên **`OriginalTotalAmount`** (giá gốc trước khi giảm bất kỳ mã nào).
     - Nếu `Percentage`: `Math.Round(AfterHotel * (DiscountValue / 100m), 0, MidpointRounding.AwayFromZero)`, áp trần `MaxDiscountAmount` nếu có.
     - Nếu `FixedAmount`: `Math.Round(DiscountValue, 0, MidpointRounding.AwayFromZero)`.
  4. `FinalAmount = AfterHotel - PlatformDiscount`:
     - Nếu `FinalAmount < 10_000m`: **KHÔNG tự cắt voucher**; ném `BookingHotel:PromotionStackFinalAmountBelowMinimum` khi đang kết hợp 2 mã (`HotelDiscount > 0`) hoặc `BookingHotel:PromotionFinalAmountBelowMinimum` khi chỉ dùng 1 mã.
- **Rationale:** Kiểm soát chính xác chi phí tài trợ của nền tảng trên phần giá trị còn lại sau giảm giá khách sạn, tránh làm mất điều kiện `MinOrderAmount` của mã nền tảng, và giữ tương thích tuyệt đối với ngưỡng tối thiểu `10.000 ₫` của cổng thanh toán VNPay.

---

## 4. Tương Thích Ngược API Checkout (`PreviewPromotionAsync` & `CreateAsync`)

- **Decision:** Mở rộng trực tiếp `PreviewCustomerPromotionInput`, `CustomerPromotionPreviewDto`, `CreateCustomerBookingInput`, `CustomerBookingCheckoutContextDto` và `CustomerBookingSummaryDto` bằng các trường **tùy chọn** (`PlatformPromotionCode`, `PlatformDiscountAmount`, `AfterHotelAmount`, `ClaimedPlatformPromotions`...) thay vì thay đổi chữ ký các trường cũ của `RM-039`.
  - `PreviewPromotionAsync` chấp nhận 3 chế độ trong cùng 1 lời gọi: chỉ `PromotionCode` (Khách sạn), chỉ `PlatformPromotionCode` (Nền tảng), hoặc cả hai cùng lúc (cộng dồn nối tiếp).
  - Hoàn lượt `PlatformPromotion.DecrementUsedCount(1)` được tích hợp song song tại đúng 4 luồng hủy/từ chối/quá hạn của hệ thống (`CustomerBookingAppService`, `PendingPaymentExpirationWorker`, `ManagerBookingAppService`, `FrontdeskReservationAppService`).
- **Rationale:** Giữ 100% tương thích ngược với toàn bộ bài test và luồng đặt phòng `RM-039` hiện có, chỉ cần 1 round-trip duy nhất mỗi lần khách thay đổi mã Khách sạn hoặc mã Nền tảng trên `/booking`.

---

## 5. Trải Nghiệm Giao Diện Phía Khách Hàng (`Q3: A`)

- **Decision:**
  - Tạo trang chuyên biệt `/deals` (`CustomerDealsComponent`) có 2 tab **Săn ưu đãi** (`tab=discover`) và **Ví ưu đãi của tôi** (`tab=wallet`), gắn lối tắt **Ưu đãi** trên Header `CustomerLayoutComponent`, mobile drawer và lối tắt **Ví ưu đãi của tôi** trong dropdown tài khoản.
  - Bổ sung khối **Ưu đãi Toàn Nền tảng** trên `HomeComponent` (`/`) hiển thị tối đa 4 ưu đãi nổi bật thật (tự ẩn gọn nếu chưa có ưu đãi nào đang mở — Zero Mock Data) kèm nút 1 chạm **Nhận ưu đãi** và nút **Xem tất cả** sang `/deals`.
  - Nâng cấp `BookingCheckoutComponent` (`/booking`), `BookingConfirmationComponent` (`/booking/confirmation/:id`) và `MyBookingsComponent` (`/my-bookings`) tách bạch rõ 2 khu vực/dòng: **Giảm giá Khách sạn** và **Ưu đãi Nền tảng**.
- **Rationale:** Đáp ứng trọn vẹn `Q3: A`, tuân thủ Concept Khách hàng `#990000` / `#000000` / `#FFFFFF`, Zero Mock Data, Zero Native Controls và 100% song ngữ VI/EN.

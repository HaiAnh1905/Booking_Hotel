# Hợp Đồng Giao Diện API (REST Contracts): Nhận Ưu Đãi Nền Tảng, Ví Voucher & Cộng Dồn Checkout (RM-041)

---

## Phần A — Customer Platform Deals & Voucher Wallet API

**Base Route:** `/api/app/public/platform-promotions`  
**Controller:** `CustomerPlatformPromotionController` (`[RemoteService(Name = "CustomerPlatformPromotion")]`, `[Area("app")]`)  
**AppService:** `ICustomerPlatformPromotionAppService` / `CustomerPlatformPromotionAppService`

### 1. Danh Sách Ưu Đãi Toàn Nền Tảng Đang Mở / Sắp Mở
- **Endpoint:** `GET /api/app/public/platform-promotions`
- **Auth:** `[AllowAnonymous]` (nếu đã đăng nhập `Customer`, tự động đính kèm trạng thái `isClaimed`, `claimedAt`, `customerUsedCount`, `isCustomerLimitReached`).
- **Query Parameters:** `take` (`int?`, tùy chọn — ví dụ `take=4` cho khối nổi bật Trang chủ).
- **Response (`200 OK` — `List<PublicPlatformPromotionDto>`):**
  ```json
  [
    {
      "id": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
      "code": "BHSALE10",
      "name": "Siêu Sale Booking Hotel 10%",
      "description": "Áp dụng toàn bộ khách sạn trên Booking Hotel",
      "discountType": 1,
      "discountValue": 10,
      "maxDiscountAmount": 300000,
      "startDate": "2026-12-20T00:00:00",
      "endDate": "2027-01-31T00:00:00",
      "minOrderAmount": 1000000,
      "minNights": 1,
      "maxUsageCount": 500,
      "usedCount": 12,
      "remainingUsageCount": 488,
      "maxUsagePerCustomer": 2,
      "computedStatus": 1,
      "isClaimed": true,
      "claimedAt": "2026-12-22T03:00:00Z",
      "customerUsedCount": 0,
      "isCustomerLimitReached": false,
      "canClaim": false
    }
  ]
  ```
- **Quy tắc lọc:** Chỉ trả các `PlatformPromotion` có `IsActive == true` và `platformToday <= EndDate.Date` và chưa hết lượt (`MaxUsageCount == null || UsedCount < MaxUsageCount`), sắp xếp `Active` trước `Scheduled`, sau đó mới nhất trước.

### 2. Bấm "Nhận Ưu Đãi" Lưu Vào Ví Cá Nhân (`Q1: B`, `Q3: A`)
- **Endpoint:** `POST /api/app/public/platform-promotions/{id:guid}/claim`
- **Auth:** `[Authorize]` + kiểm tra chỉ tài khoản `Customer` thuần túy (chặn nhân sự nội bộ bằng `BookingHotel:CustomerOnlyDealsAction`).
- **Behavior:**
  - Xác thực ưu đãi tồn tại, `IsActive == true`, `platformToday <= EndDate.Date`, chưa hết lượt (`BookingHotel:PlatformPromotionCannotClaim`).
  - Kiểm tra trùng `(CurrentUser.Id, id)`: nếu chưa có → chèn mới `CustomerClaimedPromotion` (**không tăng `UsedCount`**); nếu đã có → trả về trạng thái `alreadyClaimed: true` mà không chèn trùng.
- **Response (`200 OK` — `ClaimPlatformPromotionResultDto`):**
  ```json
  {
    "platformPromotionId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
    "code": "BHSALE10",
    "alreadyClaimed": false,
    "claimedAt": "2026-12-22T03:05:00Z"
  }
  ```

### 3. Xem Ví Ưu Đãi Của Tôi (My Voucher Wallet)
- **Endpoint:** `GET /api/app/public/platform-promotions/my-wallet`
- **Auth:** `[Authorize]` + `Customer` (Zero IDOR theo `CurrentUser.GetId()`).
- **Query Parameters:** `status` (`CustomerWalletVoucherStatus?`: `1=Available`, `2=Used`, `3=ExpiredOrExhausted`).
- **Response (`200 OK` — `CustomerVoucherWalletDto`):**
  ```json
  {
    "totalCount": 3,
    "availableCount": 1,
    "usedCount": 1,
    "expiredOrExhaustedCount": 1,
    "items": [
      {
        "claimId": "...",
        "platformPromotionId": "...",
        "code": "BHSALE10",
        "name": "Siêu Sale Booking Hotel 10%",
        "description": "...",
        "discountType": 1,
        "discountValue": 10,
        "maxDiscountAmount": 300000,
        "startDate": "2026-12-20T00:00:00",
        "endDate": "2027-01-31T00:00:00",
        "minOrderAmount": 1000000,
        "minNights": 1,
        "maxUsageCount": 500,
        "usedCount": 12,
        "remainingUsageCount": 488,
        "maxUsagePerCustomer": 2,
        "customerUsedCount": 0,
        "computedStatus": 1,
        "walletStatus": 1,
        "claimedAt": "2026-12-22T03:05:00Z"
      }
    ]
  }
  ```

---

## Phần B — Mở Rộng Checkout Stacking API (`/api/app/customer-bookings`)

Tất cả endpoint dưới đây kế thừa `EnsureCustomerOnlyForBooking()` và tương thích ngược 100% với `RM-039`:

### 1. `POST /api/app/customer-bookings/prepare`
Bổ sung trên `CustomerBookingCheckoutContextDto`:
- `claimedPlatformPromotions` (`List<CustomerClaimedCheckoutPromotionDto>`): **chỉ liệt kê các ưu đãi nền tảng khách đã nhận vào Ví (`Q1: B`)** đang bật & chưa hết hạn/hết lượt, kèm `isEligible`, `ineligibleReasonCode`, `estimatedDiscountAmount` (ước tính trên `OriginalTotalAmount`), `claimedAt`, `customerUsedCount`, `maxUsagePerCustomer`.

### 2. `POST /api/app/customer-bookings/preview-promotion`
- **Input (`PreviewCustomerPromotionInput`):**
  - `promotionCode` (`string?`, tùy chọn — mã Khuyến mãi Khách sạn)
  - `platformPromotionCode` (`string?`, tùy chọn — mã Ưu đãi Nền tảng đã nhận trong Ví)
  - *(Ít nhất 1 trong 2 mã phải được gửi.)*
- **Calculation (`Q2: Custom`):**
  1. `hotelDiscount = calc(originalTotalAmount)` (kiểm tra `MinOrderAmount` trên `originalTotalAmount`).
  2. `afterHotelAmount = originalTotalAmount - hotelDiscount`.
  3. Xác thực khách đã nhận `platformPromotionCode` vào Ví (`Q1: B` → `BookingHotel:PlatformPromotionNotClaimed`); kiểm tra `MinOrderAmount` của mã Nền tảng trên **`originalTotalAmount`**; tính `platformDiscount = calc(afterHotelAmount)`.
  4. `finalTotalAmount = afterHotelAmount - platformDiscount`. Nếu `< 10_000m` → chặn (`BookingHotel:PromotionStackFinalAmountBelowMinimum` khi dùng cả 2 mã, hoặc `BookingHotel:PromotionFinalAmountBelowMinimum` khi dùng 1 mã).
- **Output (`CustomerPromotionPreviewDto`):** Giữ nguyên các trường cũ + bổ sung `afterHotelAmount`, `platformPromotionId`, `platformCode`, `platformName`, `platformDiscountType`, `platformDiscountValue`, `platformMaxDiscountAmount`, `platformDiscountAmount`, `totalDiscountAmount`.

### 3. `POST /api/app/customer-bookings` (`CreateAsync`)
- Bổ sung `platformPromotionCode` (`string?`) trên `CreateCustomerBookingInput`.
- Thực hiện lại trọn bộ 4 bước tính nối tiếp trong khóa `IStayInventoryLockProvider` + transaction, kiểm tra `ExpectedTotalAmount == finalTotalAmount`, lưu riêng `DiscountAmount` (Khách sạn) và `PlatformDiscountAmount` (Nền tảng) trên `Booking`, tăng `UsedCount` (+1) cho cả `Promotion` và `PlatformPromotion` được áp dụng.
- Trả về `CustomerBookingDetailDto` (kế thừa `CustomerBookingSummaryDto`) có thêm `platformPromotionCode` và `platformDiscountAmount`.

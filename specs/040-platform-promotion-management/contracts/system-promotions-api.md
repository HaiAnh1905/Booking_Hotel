# Hợp Đồng Giao Diện API (REST Contract): System Platform Promotions (RM-040)

**Base Route:** `/api/app/system/promotions`  
**Controller:** `SystemPromotionController` (`[RemoteService(Name = "SystemPromotion")]`, `[Area("app")]`)  
**AppService:** `ISystemPromotionAppService` / `SystemPromotionAppService`  
**Authorization:**
- Class-level: `[Authorize(BookingHotelPermissions.PlatformPromotions.Default)]`
- Action-level: `.Create` (POST), `.Edit` (PUT, POST toggle-active), `.Delete` (DELETE)
- Host-Only Guard: Mọi action kiểm tra `CurrentTenant.Id == null` (nếu không → `BusinessException("BookingHotel:HostOnlyAccess")`).

---

## 1. Lấy Danh Sách & Chỉ Số KPI Ưu Đãi Nền Tảng

- **Endpoint:** `GET /api/app/system/promotions`
- **Permission:** `BookingHotel.PlatformPromotions`
- **Query Parameters (`GetSystemPromotionsInput`):**
  - `filter` (`string?`): Từ khóa tìm theo `Code`, `Name` hoặc `Description` (không phân biệt hoa/thường).
  - `status` (`PromotionStatus?`): `1=Active`, `2=Scheduled`, `3=Paused`, `4=Expired`, `5=Exhausted`.
  - `discountType` (`PromotionDiscountType?`): `1=Percentage`, `2=FixedAmount`.
  - `skipCount` (`int`, default `0`).
  - `maxResultCount` (`int`, default `10`, max `100`).
- **Response (`200 OK` — `SystemPromotionListResultDto`):**
  ```json
  {
    "summary": {
      "totalCount": 4,
      "activeCount": 1,
      "scheduledCount": 1,
      "inactiveOrExpiredCount": 2
    },
    "totalCount": 1,
    "items": [
      {
        "id": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
        "code": "BHSALE20",
        "name": "Siêu Sale Hè 2027",
        "description": "Áp dụng cho mọi khách sạn trên Booking Hotel",
        "discountType": 1,
        "discountValue": 20,
        "maxDiscountAmount": 500000,
        "startDate": "2027-06-01T00:00:00",
        "endDate": "2027-06-30T00:00:00",
        "minOrderAmount": 1000000,
        "minNights": 2,
        "maxUsageCount": 500,
        "maxUsagePerCustomer": 2,
        "usedCount": 0,
        "isActive": true,
        "computedStatus": 2,
        "canDelete": true,
        "isCodeAndTypeLocked": false,
        "creationTime": "2026-12-22T02:15:00Z",
        "lastModificationTime": null
      }
    ]
  }
  ```
- **Ghi chú:** `summary` luôn tính trên **toàn bộ** ưu đãi nền tảng chưa bị xóa (không bị ảnh hưởng bởi `filter`/`status`/`discountType`), trong khi `totalCount` là số lượng bản ghi khớp bộ lọc để phân trang.

---

## 2. Xem Chi Tiết 1 Ưu Đãi Nền Tảng

- **Endpoint:** `GET /api/app/system/promotions/{id:guid}`
- **Permission:** `BookingHotel.PlatformPromotions`
- **Response (`200 OK`):** `SystemPromotionDto`
- **Errors:** `404 Not Found` nếu không tồn tại hoặc đã xóa mềm; `403 Forbidden` nếu không phải System Admin Host.

---

## 3. Tạo Mới Ưu Đãi Nền Tảng

- **Endpoint:** `POST /api/app/system/promotions`
- **Permission:** `BookingHotel.PlatformPromotions.Create`
- **Request Body (`CreateUpdateSystemPromotionDto`):**
  ```json
  {
    "code": "BHSALE20",
    "name": "Siêu Sale Hè 2027",
    "description": "Áp dụng cho mọi khách sạn trên Booking Hotel",
    "discountType": 1,
    "discountValue": 20,
    "maxDiscountAmount": 500000,
    "startDate": "2027-06-01",
    "endDate": "2027-06-30",
    "minOrderAmount": 1000000,
    "minNights": 2,
    "maxUsageCount": 500,
    "maxUsagePerCustomer": 2,
    "isActive": true
  }
  ```
- **Response (`200 OK`):** `SystemPromotionDto`
- **Business Errors (`403` / `400`):** `BookingHotel:HostOnlyAccess`, `BookingHotel:PromotionCodeInvalid`, `BookingHotel:PlatformPromotionCodeAlreadyExists`, `BookingHotel:PromotionNameRequired`, `BookingHotel:PromotionDiscountValueInvalid`, `BookingHotel:PromotionMaxDiscountInvalid`, `BookingHotel:PromotionInvalidDateRange`, `BookingHotel:PromotionMinOrderInvalid`, `BookingHotel:PromotionMinNightsInvalid`, `BookingHotel:PromotionMaxUsageBelowUsedCount`, `BookingHotel:PromotionPerCustomerUsageInvalid`, `BookingHotel:PromotionPerCustomerExceedsTotalUsage`.

---

## 4. Chỉnh Sửa Ưu Đãi Nền Tảng

- **Endpoint:** `PUT /api/app/system/promotions/{id:guid}`
- **Permission:** `BookingHotel.PlatformPromotions.Edit`
- **Request Body:** `CreateUpdateSystemPromotionDto`
- **Response (`200 OK`):** `SystemPromotionDto`
- **Business Errors bổ sung:**
  - `BookingHotel:PromotionImmutableFieldWhenUsed`: khi `UsedCount > 0` mà client đổi `Code` hoặc `DiscountType`.
  - `BookingHotel:PromotionMaxUsageBelowUsedCount`: khi `MaxUsageCount < UsedCount`.

---

## 5. Bật / Tắt Nhanh Trạng Thái Kích Hoạt

- **Endpoint:** `POST /api/app/system/promotions/{id:guid}/toggle-active`
- **Permission:** `BookingHotel.PlatformPromotions.Edit`
- **Request Body:** Không có.
- **Response (`200 OK`):** `SystemPromotionDto` (với `isActive` đã đảo và `computedStatus` tính mới nhất).

---

## 6. Xóa Mềm An Toàn Ưu Đãi Nền Tảng

- **Endpoint:** `DELETE /api/app/system/promotions/{id:guid}`
- **Permission:** `BookingHotel.PlatformPromotions.Delete`
- **Response (`204 No Content` / `200 OK`):** Void.
- **Business Errors:**
  - `BookingHotel:PromotionInUseCannotDelete`: khi `UsedCount > 0`.

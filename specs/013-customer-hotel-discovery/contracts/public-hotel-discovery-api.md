# API & UI Contracts: Customer Hotel Discovery Portal (RM-013)

**Feature**: `013-customer-hotel-discovery` (`RM-013`)  
**Base Route**: `/api/app/public/hotels`  
**Authorization**: `[AllowAnonymous]` (accessible by both anonymous visitors and authenticated users)  
**Controller**: `PublicHotelController` (`BookingHotel.HttpApi/Controllers/PublicHotels/PublicHotelController.cs`)  
**AppService**: `PublicHotelAppService : IPublicHotelAppService` (`[RemoteService(IsEnabled = false)]`)

---

## 1. Backend REST API Endpoints

### 1.1 Get Featured Active Hotels (Home Page)
- **Endpoint**: `GET /api/app/public/hotels/featured`
- **Auth**: Anonymous (`[AllowAnonymous]`)
- **Query Parameters**:
  - `maxCount` (`int`, optional, default `6`, clamped `[1..12]`)
- **Response (`200 OK`) — `PublicFeaturedHotelsDto`**:
```json
{
  "hotels": [
    {
      "id": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
      "name": "Booking Hotel Grand Ha Noi",
      "code": "BH-HN-01",
      "city": "Hà Nội",
      "address": "123 Lý Thường Kiệt, Hoàn Kiếm",
      "starRating": 5,
      "shortDescription": "Khách sạn 5 sao trung tâm Hà Nội...",
      "amenities": ["Wifi", "Pool", "Spa"],
      "roomTypeCount": 4,
      "availableRoomCount": 12,
      "startingNightlyPrice": 1850000,
      "hasBookableRooms": true
    }
  ],
  "totalActiveHotelsCount": 8,
  "totalCitiesCount": 4,
  "checkInDate": "2026-11-25T00:00:00",
  "checkOutDate": "2026-11-26T00:00:00",
  "nights": 1
}
```
- **Ordering**: Highest `StarRating` descending, then `HasBookableRooms` descending, then newest `CreationTime` descending.
- **Empty State**: Returns `{ "hotels": [], "totalActiveHotelsCount": 0, "totalCitiesCount": 0, ... }` with HTTP `200`.

---

### 1.2 Get Active Hotel Cities (Filter & Search Helper)
- **Endpoint**: `GET /api/app/public/hotels/cities`
- **Auth**: Anonymous (`[AllowAnonymous]`)
- **Response (`200 OK`) — `List<string>`**:
```json
["Đà Nẵng", "Hà Nội", "TP. Hồ Chí Minh"]
```
- **Behavior**: Distinct non-empty `City` values from `HotelStatus.Operating` hotels belonging to active tenants, sorted alphabetically.

---

### 1.3 Search & Filter Active Hotels (Hotel Listing Page)
- **Endpoint**: `GET /api/app/public/hotels`
- **Auth**: Anonymous (`[AllowAnonymous]`)
- **Query Parameters (`GetPublicHotelsInput`)**:
  - `keyword` (`string?`, max 100) — matches `Name`, `City`, `Address`, `Code` (case-insensitive)
  - `city` (`string?`, max 100) — exact city filter (case-insensitive)
  - `minStarRating` (`int?`, `1..5`)
  - `maxStarRating` (`int?`, `1..5`)
  - `minPrice` (`decimal?`, `>= 0`) — filters `StartingNightlyPrice >= minPrice`
  - `maxPrice` (`decimal?`, `>= 0`) — filters `StartingNightlyPrice <= maxPrice`
  - `checkInDate` (`YYYY-MM-DD`, optional; defaults to server `today`)
  - `checkOutDate` (`YYYY-MM-DD`, optional; defaults to `checkInDate + 1 day`)
  - `guests` (`int?`, `1..20`, default `2`)
  - `sortBy` (`int`: `0 = Default`, `1 = PriceAsc`, `2 = PriceDesc`, `3 = StarRatingDesc`)
  - `skipCount` (`int`, default `0`)
  - `maxResultCount` (`int`, default `9`, max `50`)
- **Validation Errors (`400 Bad Request` / `403 BusinessException`)**:
  - `BookingHotel:PublicInvalidStayDates` — `checkInDate < today` or `checkOutDate <= checkInDate`
  - `BookingHotel:PublicMaxStayNightsExceeded` — stay exceeds 60 nights
  - `BookingHotel:PublicInvalidGuestCount` — `guests < 1` or `guests > 20`
  - `BookingHotel:PublicInvalidPriceRange` — `minPrice > maxPrice`
  - `BookingHotel:PublicInvalidStarRange` — `minStarRating > maxStarRating`
- **Response (`200 OK`) — `PublicHotelListResultDto`**:
```json
{
  "totalCount": 14,
  "items": [
    {
      "id": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
      "name": "Booking Hotel Grand Ha Noi",
      "code": "BH-HN-01",
      "city": "Hà Nội",
      "address": "123 Lý Thường Kiệt, Hoàn Kiếm",
      "starRating": 5,
      "shortDescription": "Khách sạn 5 sao trung tâm Hà Nội...",
      "amenities": ["Wifi", "Pool", "Breakfast"],
      "roomTypeCount": 4,
      "availableRoomCount": 9,
      "startingNightlyPrice": 1850000,
      "hasBookableRooms": true
    }
  ],
  "checkInDate": "2026-11-26T00:00:00",
  "checkOutDate": "2026-11-28T00:00:00",
  "nights": 2,
  "guests": 2,
  "availableCities": ["Đà Nẵng", "Hà Nội", "TP. Hồ Chí Minh"]
}
```
- **Filtering & Visibility Rules**:
  - Only `HotelStatus.Operating` hotels from active tenants (or Host) are eligible.
  - All matching active hotels remain visible in the listing even when `AvailableRoomCount == 0` or `StartingNightlyPrice == null` (preserving `spec.md` Edge Case 3: cards display `"Hết phòng"` / `"Đang cập nhật giá"` clearly instead of hiding newly configured properties).
  - `AvailableRoomCount` sums real-time availability across the hotel's room types whose `MaxOccupancy >= Guests`.
  - When `minPrice` or `maxPrice` is provided, only hotels with a non-null `StartingNightlyPrice` within `[minPrice, maxPrice]` are returned.
- **Sorting Rules**:
  - `Default (0)`: `HasBookableRooms` desc → `StarRating` desc → `Name` asc
  - `PriceAsc (1)`: `StartingNightlyPrice.HasValue` desc → `StartingNightlyPrice` asc → `Name` asc (hotels with `"Đang cập nhật giá"` always sort last)
  - `PriceDesc (2)`: `StartingNightlyPrice.HasValue` desc → `StartingNightlyPrice` desc → `Name` asc
  - `StarRatingDesc (3)`: `StarRating` desc → `StartingNightlyPrice` asc → `Name` asc

---

### 1.4 Get Public Hotel Detail & Room Types / Rate Quotes (Hotel Detail Page)
- **Endpoint**: `GET /api/app/public/hotels/{id}`
- **Auth**: Anonymous (`[AllowAnonymous]`)
- **Route Parameter**: `id` (`Guid`, Hotel ID)
- **Query Parameters (`GetPublicHotelDetailInput`)**:
  - `checkInDate` (`YYYY-MM-DD`, optional; defaults to server `today`)
  - `checkOutDate` (`YYYY-MM-DD`, optional; defaults to `checkInDate + 1 day`)
  - `guests` (`int?`, `1..20`, default `2`)
- **Error Responses**:
  - `404 Not Found` (`EntityNotFoundException`) — Hotel ID does not exist, belongs to a deleted tenant, or `hotel.Status != HotelStatus.Operating` (prevents exposing suspended/closed hotels).
  - `400 / BusinessException` — `BookingHotel:PublicInvalidStayDates`, `BookingHotel:PublicMaxStayNightsExceeded`, `BookingHotel:PublicInvalidGuestCount`.
- **Response (`200 OK`) — `PublicHotelDetailDto`**:
```json
{
  "id": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "name": "Booking Hotel Grand Ha Noi",
  "code": "BH-HN-01",
  "starRating": 5,
  "address": "123 Lý Thường Kiệt, Hoàn Kiếm",
  "city": "Hà Nội",
  "phone": "02439998888",
  "email": "hanoi@bookinghotel.vn",
  "standardCheckInTime": "14:00",
  "standardCheckOutTime": "12:00",
  "description": "Khách sạn 5 sao tiêu chuẩn quốc tế...",
  "amenities": ["Wifi", "Pool", "Gym", "Parking"],
  "houseRules": "Không hút thuốc trong phòng. Nhận phòng từ 14:00.",
  "checkInDate": "2026-11-26T00:00:00",
  "checkOutDate": "2026-11-28T00:00:00",
  "nights": 2,
  "guests": 2,
  "startingNightlyPrice": 1850000,
  "totalAvailableRoomCount": 9,
  "roomTypes": [
    {
      "id": "7b2e10a1-0000-0000-0000-000000000001",
      "name": "Deluxe King",
      "description": "Phòng rộng rãi hướng phố cổ...",
      "sizeSquareMeters": 36,
      "standardOccupancy": 2,
      "maxOccupancy": 3,
      "amenities": ["AirConditioner", "Minibar", "Bathtub"],
      "totalActiveRoomCount": 6,
      "availableRoomCount": 4,
      "isCapacitySufficient": true,
      "startingNightlyPrice": 1850000,
      "ratePlans": [
        {
          "ratePlanId": "9c3f20b2-0000-0000-0000-000000000001",
          "ratePlanName": "Giá linh hoạt kèm ăn sáng",
          "ratePlanCode": "BB-FLEX",
          "description": "Miễn phí hủy trước 24h",
          "isStandardBaseRate": false,
          "isRefundable": true,
          "includesBreakfast": true,
          "cancellationCutoffHours": 24,
          "averageNightlyPrice": 1850000,
          "totalStayPrice": 3700000,
          "nights": 2,
          "isBlockedByCta": false,
          "isBlockedByCtd": false,
          "isAvailableForSelection": true,
          "unavailableReason": 0
        }
      ]
    }
  ]
}
```

---

## 2. Frontend Routes & URL Query Parameter Contract

| Route | Component | Query Params Supported | Behavior |
|-------|-----------|------------------------|----------|
| `/` | `HomeComponent` | None required | Displays Hero + Quick Search Bar (Destination/Keyword, Check-in, Check-out, Guests) + Platform Amenities + Featured Active Hotels (real DB) + `"Xem tất cả khách sạn"` CTA. Submitting search navigates to `/hotels` with query params. |
| `/hotels` | `HotelListComponent` | `keyword`, `city`, `minStar`, `maxStar`, `minPrice`, `maxPrice`, `checkIn`, `checkOut`, `guests`, `sortBy`, `page` | Hydrates filters from URL on init/navigation; updates URL query params on filter/sort/page change; forwards `checkIn`, `checkOut`, `guests` when navigating to `/hotels/:id`. |
| `/hotels/:id` | `HotelDetailComponent` | `checkIn`, `checkOut`, `guests` | Loads full hotel profile + room types + backend rate plan quotes for selected stay window. Updating stay bar updates query params & reloads from API. Clicking **"Chọn phòng"** opens `<bh-modal>` Stay Selection Summary (zero fake bookings). |

---

## 3. Stay Selection Summary Modal Contract (Clarification Q2 - Option A)

Triggered when clicking **"Chọn phòng"** on an available `PublicRatePlanQuoteDto` (`isAvailableForSelection === true`):
- **Displays (all read-only from API response)**:
  - Hotel Name, Star Rating, Address & City
  - Room Type Name, Area (`m²`), Max Occupancy
  - Rate Plan Name (or localized `"Giá tiêu chuẩn"` if `isStandardBaseRate === true`), Breakfast & Refundable policy badges
  - Check-in Date, Check-out Date, Nights count, Guests count
  - Average Nightly Price & **Total Stay Price** (Backend-authoritative)
- **Actions**:
  - Informative notice banner (localized): confirms full booking checkout & online payment will be unlocked in the next roadmap phase (no fake booking created).
  - If `!authService.isAuthenticated`: renders **"Đăng nhập"** and **"Đăng ký"** buttons redirecting to `/auth/login` / `/auth/register`.
  - **"Đóng"** button to close the modal and continue comparing room types.

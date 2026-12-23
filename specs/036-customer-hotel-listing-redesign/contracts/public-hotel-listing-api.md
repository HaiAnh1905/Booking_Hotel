# Hợp Đồng API: Customer Hotel Listing Redesign & Wishlist (`RM-036`)

---

## 1. Mở Rộng Danh Sách Khách Sạn Công Khai (`PublicHotelController`)

**Base Route:** `/api/app/public/hotels` (`[AllowAnonymous]`)

### `GET /api/app/public/hotels`

#### Query Parameters mới (tương thích ngược 100% với các tham số cũ)
| Tham số | Kiểu | Mô tả |
| --- | --- | --- |
| `starRatings` | `int[]?` | Lọc chọn nhiều mức sao (VD: `[4, 5]`) |
| `amenities` | `string[]?` | Lọc khách sạn có đủ các tiện ích đã chọn |
| `freeCancellationOnly` | `bool?` | Chỉ lấy khách sạn có ít nhất 1 gói giá `IsRefundable == true` |
| `breakfastIncludedOnly` | `bool?` | Chỉ lấy khách sạn có ít nhất 1 gói giá `IncludesBreakfast == true` |
| `payAtHotelOnly` | `bool?` | Chỉ lấy khách sạn có ít nhất 1 gói giá `PaymentPolicy == PayAtHotel` |
| `hotelIds` | `Guid[]?` | Lọc theo tập ID cụ thể (dùng cho chế độ lọc *"Khách sạn yêu thích"*) |
| `sortBy` | `PublicHotelSortBy` | `0=Default`, `1=PriceAsc`, `2=PriceDesc`, `3=StarRatingDesc`, `4=ReviewScoreDesc` (`Q3`) |

#### Trường mới trong `PublicHotelSummaryDto`
| Trường | Kiểu | Mô tả |
| --- | --- | --- |
| `cheapestRoomTypeName` | `string?` | Tên hạng phòng ứng với `startingNightlyPrice` |
| `startingTotalStayPrice` | `decimal?` | Tổng tiền dự kiến (`TotalPayableAmount`) cho toàn bộ `nights` × `rooms` |
| `isTaxAndFeeIncluded` | `bool` | Giá đã bao gồm thuế & phí hay chưa |
| `photoCount` | `int` | Tổng số ảnh thật của khách sạn |
| `amenities` | `string[]` | Toàn bộ tiện ích thật (không cắt `.Take(5)` ở Backend) |
| `roomPreviews` | `PublicHotelRoomPreviewDto[]` | Tối đa 3 hạng phòng đại diện (`roomTypeId`, `roomTypeName`, `bedTypeSummary`, `maxOccupancy`, `sizeSquareMeters`, `availableRoomCount`, `startingNightlyPrice`) |
| `hasFreeCancellation` | `bool` | Có gói giá miễn phí hủy |
| `hasBreakfastIncluded` | `bool` | Có gói giá bao gồm ăn sáng |
| `hasPayAtHotel` | `bool` | Có gói giá thanh toán tại khách sạn |
| `reviewScore` | `double?` | Điểm đánh giá thực tế (`null` trước khi `RM-033` có dữ liệu) |
| `reviewCount` | `int` | Số lượt đánh giá thực tế (`0` trước khi `RM-033` có dữ liệu) |

#### Trường mới trong `PublicHotelListResultDto`
| Trường | Kiểu | Mô tả |
| --- | --- | --- |
| `availableAmenities` | `string[]` | Danh sách tiện ích thật có mặt trong các khách sạn đang hoạt động |
| `starFacetCounts` | `Record<number, number>` | Số khách sạn theo từng mức sao `1..5` |

---

## 2. API Khách Sạn Yêu Thích — Wishlist (`CustomerFavoriteHotelController`, `Q1`)

**Base Route:** `/api/app/customer/favorite-hotels`  
**Authorization:** `[Authorize]` — danh tính luôn lấy từ `CurrentUser.GetId()` (Zero IDOR).

| Method | Endpoint | Mô tả |
| --- | --- | --- |
| `GET` | `/api/app/customer/favorite-hotels` | Trả về `List<Guid>` các `HotelId` khách hàng đã yêu thích (chỉ gồm khách sạn còn `Operating`) |
| `POST` | `/api/app/customer/favorite-hotels/{hotelId:guid}` | Thêm khách sạn vào danh sách yêu thích (idempotent) |
| `DELETE` | `/api/app/customer/favorite-hotels/{hotelId:guid}` | Gỡ khách sạn khỏi danh sách yêu thích (idempotent) |
| `POST` | `/api/app/customer/favorite-hotels/sync` | Nhận `{ hotelIds: Guid[] }` từ `localStorage`, gộp idempotent vào DB và trả về `List<Guid>` hợp nhất |

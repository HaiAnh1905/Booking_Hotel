# Mô Hình Dữ Liệu: Thiết Kế Lại Trang Danh Sách Khách Sạn Khách Hàng (RM-036)

**Feature:** `036-customer-hotel-listing-redesign`  
**Database Migrations:** **1 (`Add_Customer_Favorite_Hotels`)**

---

## 1. Thực Thể Mới (Host-level — `Q1`)

### `CustomerFavoriteHotel : CreationAuditedEntity<Guid>`
- **Bảng:** `AppCustomerFavoriteHotels` (cấp Host, **không** implement `IMultiTenant` để khách hàng Host có thể lưu yêu thích khách sạn thuộc mọi Tenant, tương tự `CustomerNotification` ở `RM-022`).
- **Trường:**
  | Cột | Kiểu | Ràng buộc | Mô tả |
  | --- | --- | --- | --- |
  | `Id` | `Guid` | PK | Khóa chính |
  | `UserId` | `Guid` | Required | ID khách hàng (`CurrentUser.GetId()`) |
  | `HotelId` | `Guid` | Required | ID khách sạn được yêu thích |
  | `CreationTime` | `DateTime` | Required | Thời điểm lưu yêu thích |
  | `CreatorId` | `Guid?` | Optional | Audit ABP |
- **Indexes:**
  - `UX_AppCustomerFavoriteHotels_UserId_HotelId` (Unique trên `UserId, HotelId`) — chống lưu trùng lặp.
  - `IX_AppCustomerFavoriteHotels_UserId` — truy vấn nhanh danh sách yêu thích của khách hàng.

---

## 2. Dữ Liệu Tái Sử Dụng 100% Cho `PublicHotelAppService.GetListAsync`

| Nguồn dữ liệu hiện có | Trường sử dụng | Mục đích trên `/hotels` |
| --- | --- | --- |
| `Hotel` | `Id`, `Name`, `Code`, `City`, `Address`, `StarRating`, `Status`, `ExtraProperties["AmenitiesJson"]`, `ExtraProperties["Description"]` | Thông tin cơ bản, lọc tên/thành phố/hạng sao/tiện ích, nhúng bản đồ theo `Address, City` (`Q2`) |
| `HotelImage` | `Url`, `IsPrimary`, `SortOrder`, `Count` | Ảnh đại diện thẻ + số lượng ảnh thật (`PhotoCount`) |
| `RoomType` + `Room` | `RoomType.Name`, `MaxOccupancy`, `SizeSquareMeters`, `Room.BedType` | Khối `RoomPreviews` (tối đa 3 hạng phòng + loại giường) & `CheapestRoomTypeName` |
| `HotelRatePlan` + `RatePlan` + `RoomPriceOverride` | `AverageNightlyPrice`, `TotalPayableAmount`, `IsTaxAndFeeIncluded`, `IsRefundable`, `IncludesBreakfast`, `PaymentPolicy` | Giá thấp nhất/đêm, tổng tiền kỳ lưu trú, nhãn thuế/phí, bộ lọc & badge chính sách (Miễn phí hủy / Ăn sáng / Thanh toán tại KS) |
| `Booking` + `RoomAssignment` + `RoomClosure` | Tồn kho khả dụng thực tế theo `CheckInDate`–`CheckOutDate` | `AvailableRoomCount`, `HasBookableRooms` |
| *Sẵn sàng nối `RM-033`* | `ReviewScore? = null`, `ReviewCount = 0` | Tách biệt hạng sao & đánh giá (`Q3`), không dùng dữ liệu giả |

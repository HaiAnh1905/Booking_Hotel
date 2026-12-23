# Kế Hoạch Triển Khai Kỹ Thuật: Thiết Kế Lại Trang Danh Sách Khách Sạn Khách Hàng (RM-036)

**Nhánh / Thư mục:** `036-customer-hotel-listing-redesign`  
**Ngày tạo:** 2026-12-21  
**Spec:** [spec.md](./spec.md)  
**Trạng thái:** Ready for Tasks (`/speckit.tasks RM-036`)  
**Database Migrations:** **1** (`Add_Customer_Favorite_Hotels` — bảng cấp Host `AppCustomerFavoriteHotels` theo `Q1`)

---

## 1. Kiến Trúc & Quyết Định Kỹ Thuật

### 1.1. Áp Dụng Đúng 3 Quyết Định Clarify (`Session 2026-12-21`)
- **Q1 (Wishlist — Lưu khách sạn yêu thích):**
  - Tạo thực thể cấp Host `CustomerFavoriteHotel : CreationAuditedEntity<Guid>` (`UserId`, `HotelId`), bảng `AppCustomerFavoriteHotels` với Unique Index `UX_AppCustomerFavoriteHotels_UserId_HotelId (UserId, HotelId)` và Index `IX_AppCustomerFavoriteHotels_UserId`.
  - API riêng `/api/app/customer/favorite-hotels` (`[Authorize]`, Zero IDOR theo `CurrentUser.GetId()`): `GET`, `POST /{hotelId}`, `DELETE /{hotelId}`, `POST /sync` (tự động gộp danh sách từ `localStorage` khi khách đăng nhập).
  - Trên Angular, tạo `CustomerWishlistService` quản lý signal `favoriteIds()`, tự động dùng `localStorage` (`bh_wishlist_hotel_ids`) cho khách chưa đăng nhập và tự động gọi `POST /sync` + dùng API DB cho khách đã đăng nhập (xóa cache bộ nhớ khi đăng xuất).
- **Q2 (Bản đồ & Sắp xếp theo khoảng cách):**
  - Không thêm cột `Latitude`/`Longitude` vào bảng `Hotel`, không mở sắp xếp theo khoảng cách (tuân thủ Zero Mock Data).
  - Thêm nút **Xem bản đồ** trên mỗi thẻ khách sạn mở `<bh-modal>` nhúng iframe Google Maps theo `Address, City` (`https://maps.google.com/maps?q=...&t=&z=15&ie=UTF8&iwloc=&output=embed`, dùng `DomSanitizer.bypassSecurityTrustResourceUrl`) kèm nút mở Google Maps ở tab mới.
- **Q3 (Đánh giá khách hàng khi `RM-033` chưa triển khai):**
  - Tách biệt rõ **Hạng sao khách sạn (`StarRating` 1–5★)** với **Điểm đánh giá khách hàng (`ReviewScore?`, `ReviewCount`)**.
  - Khi `ReviewCount === 0`, hiển thị nhãn trung thực *"Chưa có đánh giá"* (không dùng số giả).
  - Mở rộng `PublicHotelSortBy.ReviewScoreDesc = 4` (sắp xếp theo `ReviewScore` giảm dần, fallback `StarRating` giảm dần → giá thấp nhất → tên) để tự nối mượt với `RM-033`.

### 1.2. Mở Rộng `PublicHotelAppService` (Zero N+1)
- Trong `BuildHotelSummariesAsync` (đã batch-load `HotelImage`, `RoomType`, `Room`, `RoomClosure`, `Booking`, `RoomAssignment`, `RatePlan`, `HotelRatePlan`, `RoomPriceOverride`):
  - **Giá minh bạch:** chọn gói giá rẻ nhất đặt được (`IsAvailableForSelection && AverageNightlyPrice > 0`, fallback gói dương rẻ nhất nếu hết phòng) để điền:
    - `StartingNightlyPrice`
    - `StartingTotalStayPrice` (`TotalPayableAmount` cho `nights` đêm × `rooms` phòng)
    - `CheapestRoomTypeName`
    - `IsTaxAndFeeIncluded`
  - **Tóm tắt hạng phòng (`RoomPreviews`):** tối đa 3 hạng phòng có gói giá mở bán (sắp theo giá thấp nhất), mỗi dòng chứa `RoomTypeId`, `RoomTypeName`, `BedTypeSummary` (gộp các `Room.BedType` không rỗng của hạng phòng đó), `MaxOccupancy`, `SizeSquareMeters`, `AvailableRoomCount`, `StartingNightlyPrice`.
  - **Tiện ích đầy đủ (`Amenities`):** bỏ `.Take(5)` ở Backend để trả đủ danh sách tiện ích phục vụ lọc chính xác và hiển thị `4 tiện ích + "+N tiện ích khác"` trên UI.
  - **Cờ chính sách thật:** `HasFreeCancellation` (`IsRefundable`), `HasBreakfastIncluded` (`IncludesBreakfast`), `HasPayAtHotel` (`PaymentPolicy == PayAtHotel`).
  - **Bộ lọc mở rộng trong `GetListAsync`:**
    - `StarRatings` (danh sách mức sao chọn nhiều, tương thích ngược `MinStarRating`/`MaxStarRating`)
    - `Amenities` (khách sạn phải chứa đủ tất cả tiện ích được chọn, so khớp case-insensitive)
    - `FreeCancellationOnly`, `BreakfastIncludedOnly`, `PayAtHotelOnly`
    - `HotelIds` (dùng khi người dùng bật bộ lọc *"Chỉ xem khách sạn yêu thích"*)
  - **Metadata lọc (`PublicHotelListResultDto`):** bổ sung `AvailableAmenities` (danh sách tiện ích thật toàn hệ thống) và `StarFacetCounts` (số khách sạn thật theo từng mức 5★..1★).

### 1.3. Sửa Lỗi UI Cốt Lõi & Bố Cục OTA Chuẩn Booking Hotel (`#990000` / `#000000` / `#FFFFFF`)
1. **Định dạng ngày gọn (`BhHotelSearchBarComponent`):**
   - Sửa `dateRangeSummary` dùng định dạng số ngắn `dd/MM/yyyy – dd/MM/yyyy (N đêm)` / `(N nights)` để hiển thị trọn vẹn, không bao giờ bị cắt `...`.
2. **Sửa lỗi sticky bar che tiêu đề kết quả (`HotelListComponent`):**
   - Bỏ `position: sticky; top: 0` đè lên thanh điều hướng/kết quả (hoặc đặt `position: relative; z-index: 20` cho thanh tìm kiếm kết hợp khoảng đệm rõ ràng phía dưới, giữ sidebar lọc `position: sticky; top: 84px`), bảo đảm tiêu đề `Tìm thấy X khách sạn` luôn hiển thị trọn vẹn ở mọi kích thước màn hình.
3. **Chuẩn hóa tên thành phố (`formatShortCityName`):**
   - Utility nhỏ dùng chung tại `angular/src/app/shared/utils/city-label.util.ts`: bỏ tiền tố lặp `"Thành phố "` / `"Tỉnh "` với các thành phố thông thường (`Thành phố Đà Nẵng` → `Đà Nẵng`, `Thành phố Hà Nội` → `Hà Nội`), giữ gọn `"TP. Hồ Chí Minh"` cho `"Thành phố Hồ Chí Minh"` — không cắt bằng `...`.
4. **Thẻ khách sạn dạng ngang 3 cột chuẩn OTA (nhận diện `#990000` / `#000000`):**
   - **Cột trái (Ảnh `260px`):** ảnh tỷ lệ cân đối, nút **Trái tim (Wishlist)** góc trên phải, badge số ảnh (`photoCount`) góc dưới trái.
   - **Cột giữa (Thông tin):** Tên khách sạn (`Lora`), hàng **Hạng sao khách sạn (★)** + nút/nhãn **Địa chỉ & Thành phố rút gọn** + nút **Xem bản đồ**, hàng **Điểm đánh giá khách hàng** tách riêng (*Chưa có đánh giá* khi `reviewCount === 0`), hàng **3–4 tiện ích gọn + `+N tiện ích khác`** (có tooltip danh sách đầy đủ), khối **Tóm tắt 2–3 hạng phòng & loại giường**, hàng **Badge chính sách** (*Miễn phí hủy*, *Bao gồm ăn sáng*, *Thanh toán tại khách sạn*).
   - **Cột phải (Giá & CTA `240px`):** Tên hạng phòng áp dụng, Giá thấp nhất/đêm nổi bật màu `#990000`, Tổng tiền dự kiến cho `N` đêm (`M` phòng), nhãn *Đã bao gồm thuế & phí* / *Chưa bao gồm thuế & phí*, nút CTA **Xem phòng & Đặt ngay** màu `#990000`.
5. **Sidebar bộ lọc thu gọn/mở rộng + Chip lọc đang áp dụng + Mobile Filter Drawer + Skeleton Loading.**

---

## 2. Cấu Trúc Tệp Triển Khai

### 2.1. Backend (`BookingHotel/`)
| Layer | Tệp | Vai trò |
| --- | --- | --- |
| `Domain.Shared` | `src/BookingHotel.Domain.Shared/PublicHotels/PublicHotelEnums.cs` | Thêm `PublicHotelSortBy.ReviewScoreDesc = 4` |
| `Domain.Shared` | `src/BookingHotel.Domain.Shared/Localization/BookingHotel/vi.json`, `en.json` | Bổ sung khóa `PublicDiscovery:*` cho RM-036 |
| `Domain` | `src/BookingHotel.Domain/PublicHotels/CustomerFavoriteHotel.cs` | Thực thể cấp Host lưu khách sạn yêu thích (`UserId`, `HotelId`) |
| `EntityFrameworkCore` | `src/BookingHotel.EntityFrameworkCore/EntityFrameworkCore/BookingHotelDbContext.cs` + Migration `Add_Customer_Favorite_Hotels` | Đăng ký `DbSet<CustomerFavoriteHotel>`, cấu hình bảng `AppCustomerFavoriteHotels` + Unique Index |
| `Application.Contracts` | `PublicHotels/Dtos/GetPublicHotelsInput.cs`, `PublicHotels/Dtos/PublicHotelDtos.cs`, `PublicHotels/ICustomerFavoriteHotelAppService.cs` | Mở rộng input/output danh sách KS + Contract Wishlist |
| `Application` | `PublicHotels/PublicHotelAppService.cs`, `PublicHotels/CustomerFavoriteHotelAppService.cs` | Nâng cấp `GetListAsync` / `BuildHotelSummariesAsync` + triển khai Wishlist API (`Zero IDOR`) |
| `HttpApi` | `Controllers/PublicHotels/CustomerFavoriteHotelController.cs` | REST API `/api/app/customer/favorite-hotels` |
| `EntityFrameworkCore.Tests` | `test/BookingHotel.EntityFrameworkCore.Tests/PublicHotels/PublicHotelListingRedesignTests.cs` | Integration tests: lọc tiện ích/chính sách/sao/wishlist, giá & phòng rẻ nhất, `CustomerFavoriteHotelAppService` (thêm/xóa/sync idempotent) |

### 2.2. Frontend (`BookingHotel/angular/src/app/`)
| Tệp | Vai trò |
| --- | --- |
| `shared/utils/city-label.util.ts` | Chuẩn hóa tên thành phố ngắn gọn (`Đà Nẵng`, `Hà Nội`, `TP. Hồ Chí Minh`...) |
| `public/components/hotel-search-bar/bh-hotel-search-bar.component.ts` | Rút gọn `dateRangeSummary` sang `dd/MM/yyyy – dd/MM/yyyy (N đêm)` |
| `public/models/public-hotel.models.ts` | Cập nhật `PublicHotelSortBy`, `GetPublicHotelsInput`, `PublicHotelSummaryDto`, `PublicHotelRoomPreviewDto`, `PublicHotelListResultDto` |
| `public/services/public-hotel.service.ts` | Truyền đầy đủ query params mảng (`starRatings`, `amenities`, `hotelIds`) và cờ chính sách lên `/api/app/public/hotels` |
| `public/services/customer-wishlist.service.ts` | Quản lý Wishlist hybrid (DB cho khách đăng nhập + `localStorage` cho khách vãng lai + tự `sync` khi đăng nhập) |
| `public/hotels/hotel-list/hotel-list.component.ts` / `.html` / `.scss` | Thiết kế lại hoàn toàn trang `/hotels`: sửa sticky header, sidebar lọc thu gọn/mở rộng, chip lọc đang chọn, thẻ ngang 3 cột chuẩn Booking Hotel (`#990000`/`#000000`), nút Wishlist, Modal Xem bản đồ (`<bh-modal>`), Skeleton Loading, Mobile Filter Drawer |
| `public/hotels/hotel-detail/hotel-detail.component.ts` / `.html` | Đồng bộ nút trái tim Yêu thích trên trang chi tiết khách sạn |
| `shared/localization/fallback-localizations.ts` | Chạy `npm run sync:i18n` |

---

## 3. Kiểm Tra Hiến Pháp Dự Án

- [x] **Zero Mock Data:** Không có điểm đánh giá giả, không có `% giảm giá` giả, không có `Last Booked` giả, không có số km giả.
- [x] **Thương hiệu Booking Hotel:** Đỏ sẫm `#990000`, Đen `#000000`, Nền Trắng `#FFFFFF`, font tiếng Việt `Lora` / `Be Vietnam Pro`.
- [x] **Zero Native Controls:** Dùng `<bh-searchable-select>`, `<bh-modal>`, không dùng `<select>` / `<input type="date">` thuần.
- [x] **Backend-Authoritative & Zero IDOR:** Tính giá/tồn kho/lọc chính sách ở Backend; Wishlist luôn dùng `CurrentUser.GetId()`.
- [x] **Song ngữ VI/EN:** Đồng bộ 100% qua `vi.json`, `en.json` và `npm run sync:i18n`.

# Danh Sách Công Việc (Tasks): Thiết Kế Lại Trang Danh Sách Khách Sạn Khách Hàng (RM-036)

**Feature:** `036-customer-hotel-listing-redesign`  
**Plan:** [plan.md](./plan.md) | **Spec:** [spec.md](./spec.md) | **Contracts:** [public-hotel-listing-api.md](./contracts/public-hotel-listing-api.md)  
**Database Migrations:** **1 (`Add_Customer_Favorite_Hotels`)**

---

## Phase 1 — Domain, EF Core Migration, Contracts & Localization

- [x] **T001** [P] Tạo thực thể cấp Host `BookingHotel/src/BookingHotel.Domain/PublicHotels/CustomerFavoriteHotel.cs` (`CreationAuditedEntity<Guid>`, `UserId`, `HotelId`), đăng ký `DbSet<CustomerFavoriteHotel>` và cấu hình bảng `AppCustomerFavoriteHotels` (`UX_AppCustomerFavoriteHotels_UserId_HotelId`, `IX_AppCustomerFavoriteHotels_UserId`) trong `BookingHotelDbContext.cs`, tạo EF Core Migration `Add_Customer_Favorite_Hotels` và chạy `DbMigrator`.
- [x] **T002** [P] Cập nhật `PublicHotelEnums.cs` (thêm `PublicHotelSortBy.ReviewScoreDesc = 4`), `GetPublicHotelsInput.cs` (thêm `StarRatings`, `Amenities`, `FreeCancellationOnly`, `BreakfastIncludedOnly`, `PayAtHotelOnly`, `HotelIds`), `PublicHotelDtos.cs` (thêm `PublicHotelRoomPreviewDto` và mở rộng `PublicHotelSummaryDto` / `PublicHotelListResultDto`), và tạo `ICustomerFavoriteHotelAppService.cs` + `SyncFavoriteHotelsInputDto`.
- [x] **T003** [P] Bổ sung toàn bộ khóa `PublicDiscovery:*` mới (nhãn giá/tổng tiền/thuế phí, hạng sao vs chưa có đánh giá, chip lọc chính sách/tiện ích/yêu thích, bản đồ, sắp xếp theo đánh giá, skeleton/drawer) song ngữ VI/EN vào `vi.json`, `en.json` và chạy `npm run sync:i18n`.

---

## Phase 2 — Backend Application & HttpApi

- [x] **T004** Nâng cấp `BookingHotel/src/BookingHotel.Application/PublicHotels/PublicHotelAppService.cs`:
  - Trong `BuildHotelSummariesAsync`: bỏ `.Take(5)` ở `Amenities`; tính `CheapestRoomTypeName`, `StartingTotalStayPrice`, `IsTaxAndFeeIncluded` từ gói giá đặt được rẻ nhất; xây `RoomPreviews` (tối đa 3 hạng phòng kèm `BedTypeSummary` từ `Room.BedType`, `MaxOccupancy`, `SizeSquareMeters`, `AvailableRoomCount`, `StartingNightlyPrice`); điền `PhotoCount`, `HasFreeCancellation`, `HasBreakfastIncluded`, `HasPayAtHotel`, `ReviewScore = null`, `ReviewCount = 0` (`Q3`).
  - Trong `GetListAsync`: hỗ trợ lọc `StarRatings` đa chọn, `Amenities` đa chọn, `FreeCancellationOnly`, `BreakfastIncludedOnly`, `PayAtHotelOnly`, `HotelIds` (Wishlist); tính `AvailableAmenities` & `StarFacetCounts` thật; bổ sung nhánh `PublicHotelSortBy.ReviewScoreDesc` trong `ApplySorting`.
- [x] **T005** Tạo `BookingHotel/src/BookingHotel.Application/PublicHotels/CustomerFavoriteHotelAppService.cs` (`[Authorize]`, `[RemoteService(IsEnabled = false)]`, Zero IDOR theo `CurrentUser.GetId()`, kiểm tra khách sạn `Operating` với `DataFilter.Disable<IMultiTenant>()`) và `BookingHotel/src/BookingHotel.HttpApi/Controllers/PublicHotels/CustomerFavoriteHotelController.cs` (`/api/app/customer/favorite-hotels`: `GET`, `POST /{hotelId}`, `DELETE /{hotelId}`, `POST /sync`).

---

## Phase 3 — Frontend Angular (Search Bar Fix, Wishlist & `/hotels` Redesign)

- [x] **T006** [P] Tạo `BookingHotel/angular/src/app/shared/utils/city-label.util.ts` (`formatShortCityName`: rút gọn `"Thành phố Đà Nẵng"` → `"Đà Nẵng"`, `"Thành phố Hà Nội"` → `"Hà Nội"`, `"Thành phố Hồ Chí Minh"` → `"TP. Hồ Chí Minh"`...) và sửa `BhHotelSearchBarComponent` (`bh-hotel-search-bar.component.ts`) hiển thị ngày gọn theo định dạng `dd/MM/yyyy – dd/MM/yyyy (N đêm)` không bị cắt `...`.
- [x] **T007** [P] Cập nhật `public-hotel.models.ts` & `public-hotel.service.ts` (truyền đầy đủ query params mảng `starRatings`, `amenities`, `hotelIds` và cờ chính sách); tạo `BookingHotel/angular/src/app/public/services/customer-wishlist.service.ts` (hybrid `localStorage` cho khách vãng lai + REST API DB + tự động `POST /sync` khi đăng nhập).
- [x] **T008** Thiết kế lại hoàn toàn `BookingHotel/angular/src/app/public/hotels/hotel-list/` (`hotel-list.component.ts`, `.html`, `.scss`) theo bố cục OTA chuẩn thương hiệu **Booking Hotel** (`#990000` / `#000000` / `#FFFFFF`), 0 native `<select>` / `<input type="date">`:
  - Sửa triệt để lỗi thanh tìm kiếm đè tiêu đề `Tìm thấy X khách sạn`.
  - Sidebar lọc trái (và Mobile Filter Drawer) với các nhóm thu gọn/mở rộng: Tìm tên KS, Khoảng giá (bậc giá nhanh + Từ/Đến), Thành phố rút gọn, Hạng sao (checkbox đa chọn + facet count), Tiện ích (checkbox đa chọn), Chính sách (`Miễn phí hủy`, `Bao gồm ăn sáng`, `Thanh toán tại khách sạn`), và toggle *"Chỉ xem đã yêu thích"*.
  - Thanh tiêu đề kết quả gồm số lượng tìm thấy, ghi chú thuế/phí, chip bộ lọc đang áp dụng (xóa từng chip / đặt lại tất cả), và dropdown sắp xếp (`<bh-searchable-select>` gồm `ReviewScoreDesc`).
  - Thẻ khách sạn dạng ngang 3 cột: Ảnh trái (nút Trái tim Wishlist + badge số ảnh), Cột giữa (Tên KS, Hạng sao tách biệt khối *Chưa có đánh giá*, Thành phố rút gọn + Địa chỉ + nút **Xem bản đồ**, tối đa 4 tiện ích gọn + `+N tiện ích khác` có tooltip đầy đủ, tóm tắt tối đa 3 hạng phòng & loại giường + `+N hạng phòng khác`, badge chính sách), Cột phải (Tên hạng phòng rẻ nhất, giá/đêm `#990000`, tổng tiền dự kiến cho N đêm × M phòng, nhãn thuế/phí, CTA **Xem phòng & Đặt ngay**).
  - Modal **Xem bản đồ** (`<bh-modal>` nhúng iframe Google Maps theo `Address, City` + nút mở tab ngoài `Q2`) và Skeleton Loading.
- [x] **T009** [P] Đồng bộ nút trái tim Yêu thích (`CustomerWishlistService`) trên trang chi tiết khách sạn (`hotel-detail.component.ts` / `.html` / `.scss`).

---

## Phase 4 — Kiểm Thử & Nghiệm Thu

- [x] **T010** Viết `BookingHotel/test/BookingHotel.EntityFrameworkCore.Tests/PublicHotels/PublicHotelListingRedesignTests.cs` kiểm chứng:
  - `PublicHotelAppService.GetListAsync`: trả đúng `CheapestRoomTypeName`, `StartingTotalStayPrice`, `IsTaxAndFeeIncluded`, `RoomPreviews` (kèm `BedTypeSummary`), `Amenities` đầy đủ (không cắt 5), `HasFreeCancellation`/`HasBreakfastIncluded`/`HasPayAtHotel`, `StarFacetCounts`, và lọc chính xác theo `Amenities`, `FreeCancellationOnly`, `PayAtHotelOnly`, `StarRatings`, `HotelIds`.
  - `CustomerFavoriteHotelAppService`: `AddAsync` idempotent, `GetFavoriteHotelIdsAsync`, `SyncAsync` gộp không trùng lặp, `RemoveAsync` và cô lập theo `CurrentUser.GetId()`.
- [x] **T011** Kiểm chứng tuần tự (không chạy song song `ngc` & `dotnet build`): chạy `npx ngc -p tsconfig.app.json --noEmit` (0 Errors), build `BookingHotel.HttpApi.Host` (0 Errors/0 Warnings trong mã RM-036), chạy `PublicHotelListingRedesignTests` (PASS 100%).
- [x] **T012** Đánh dấu `[x]` toàn bộ task trong `tasks.md`, cập nhật `spec.md` → `Implemented` và cập nhật `RM-036` → `xong` trong `docs/roadmap.md`.

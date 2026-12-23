# Kế Hoạch Triển Khai Kỹ Thuật: Trang Danh Sách Yêu Thích & Wishlist Khách Hàng (RM-037)

**Nhánh / Thư mục:** `037-customer-wishlist-page`  
**Ngày tạo:** 2026-12-21  
**Spec:** [spec.md](./spec.md)  
**Trạng thái:** Ready for Tasks (`/speckit.tasks RM-037`)  
**Database Migrations:** **0** (`Q1` — tái sử dụng hoàn toàn bảng cấp Host `AppCustomerFavoriteHotels`)

---

## 1. Kiến Trúc & Quyết Định Kỹ Thuật

### 1.1. Áp Dụng Đúng 3 Quyết Định Clarify (`Session 2026-12-21`)
- **Q1 (0 EF Core Migration):**
  - Tái sử dụng thực thể `CustomerFavoriteHotel` (`AppCustomerFavoriteHotels`) đã có từ `RM-036`.
  - Mở rộng `ICustomerFavoriteHotelAppService`, `CustomerFavoriteHotelAppService` & `CustomerFavoriteHotelController` với duy nhất 1 endpoint mới: `DELETE /api/app/customer/favorite-hotels` (`ClearAllAsync()` — xóa toàn bộ bản ghi thuộc `CurrentUser.GetId()`, Zero IDOR).
  - Giữ thứ tự `OrderByDescending(CreationTime)` từ `GetFavoriteHotelIdsAsync()` và thứ tự đầu mảng trong `localStorage` để chế độ sắp xếp mặc định **Mới lưu gần nhất** phản ánh chính xác thứ tự lưu.
- **Q2 (So sánh nhanh 2–3 khách sạn song song):**
  - Tích hợp trên `CustomerWishlistComponent` (`/wishlist`):
    - Mỗi thẻ khách sạn có nút/checkbox **So sánh** (`toggleCompare(hotelId)`, giới hạn tối đa 3 khách sạn, tự động báo toastr khi chọn quá 3).
    - **Sticky Comparison Bar** nổi gọn ở đáy màn hình khi `compareIds().length > 0`, hiển thị tên các khách sạn đã chọn, nút gỡ từng mục, nút **Xóa chọn** và nút **So sánh ngay (N)** (bật khi `>= 2`).
    - **`<bh-modal>` cỡ `xl` So sánh song song** hiển thị bảng đối chiếu 100% dữ liệu thật: Ảnh + Tên, Hạng sao (★), Điểm đánh giá thật (`RM-033`) hoặc *Chưa có đánh giá*, Tỉnh/Thành phố (`formatShortCityName`) + Xem bản đồ, Tình trạng phòng, Giá thấp nhất/đêm (tự động tô nổi bật mức giá tốt nhất trong nhóm so sánh!), Chính sách (Miễn phí hủy / Thanh toán tại KS / Ăn sáng), Tiện ích, và nút CTA **Chọn phòng** dẫn thẳng tới `/hotels/:id` bảo toàn ngày lưu trú.
- **Q3 (Tự động ẩn khách sạn tạm ngừng bán/chưa mở giá):**
  - Gọi `PublicHotelService.getList({ hotelIds, checkInDate, checkOutDate, guests, rooms, maxResultCount: 50 })` — tự động kế thừa quy tắc `GetActiveOperatingHotelsAsync()` (chỉ trả khách sạn `Operating` có phòng `Active` & `HotelRatePlan.IsActive == true`).
  - Khi `selectedCity === ''` và `wishlist.count() > returnedTotalCount`, hiển thị banner thông tin nhẹ (`Wishlist:UnavailableHiddenNotice`) giải thích có `N` khách sạn đã lưu hiện tạm ngừng nhận đặt hoặc chưa mở bán giá.

### 1.2. Đồng Bộ Shell Điều Hướng Khách Hàng (`CustomerLayoutComponent`)
- Inject `CustomerWishlistService` vào `CustomerLayoutComponent`, gọi `wishlist.ensureLoaded()` trong `ngOnInit()` và `wishlist.clearInMemoryOnLogout()` trong `logout()`.
- Thêm nút icon Trái tim (`/wishlist`) kèm badge đếm màu `#990000` (ẩn badge khi `count === 0`) trên Header phải (`CustomerLayoutComponent`), mục **Danh sách yêu thích** trong dropdown tài khoản + mobile drawer, và ánh xạ breadcrumb `/wishlist` → `::Menu:Wishlist`.
- Mở rộng `CustomerWishlistService` với hàm `clearAll()` (xóa `localStorage` cho khách vãng lai hoặc gọi `DELETE /api/app/customer/favorite-hotels` cho khách đã đăng nhập với rollback khi lỗi).

### 1.3. Trải Nghiệm Trang `/wishlist` (`CustomerWishlistComponent`)
- **Route:** `/wishlist` trong `APP_ROUTES` bên trong `CustomerLayoutComponent` (công khai cho cả khách vãng lai & khách đã đăng nhập).
- **Khu vực trên cùng:**
  - Tiêu đề trang (`Danh sách yêu thích`), tổng số khách sạn đang lưu, nút **Xóa tất cả** (mở `<bh-modal>` xác nhận).
  - **Banner gợi ý đăng nhập** (chỉ hiện khi `!isAuthenticated && wishlist.count() > 0`) kèm nút **Đăng nhập** (`/auth/login?returnUrl=/wishlist`).
  - **Thanh kiểm tra ngày & khách** gọn (dùng `<bh-hotel-search-bar variant="compact" [requireDestination]="false">` hoặc bộ chọn ngày gọn + `<bh-searchable-select>` Tỉnh/Thành phố + `<bh-searchable-select>` Sắp xếp gồm *Mới lưu gần nhất*, *Giá thấp đến cao*, *Giá cao đến thấp*, *Đánh giá cao nhất*, *Hạng sao cao nhất*) — **0 native `<select>` / `<input type="date">`**.
- **Danh sách thẻ khách sạn gọn chuẩn `RM-036`:**
  - Kế thừa đúng bố cục thẻ ngang gọn tối giản (tên, sao vàng thuần, điểm đánh giá góc trên phải, tỉnh/thành phố + Xem bản đồ, tối đa 3 tiện ích + `N+`, giá/đêm + thuế phí + nút **Chọn phòng**).
  - Thêm nút **So sánh** (`bi-layout-split`) ngay góc hành động thẻ và nút **Trái tim** (gỡ ngay khỏi Wishlist + tự loại khỏi khay so sánh + toast thông báo).
- **Modal Xem bản đồ (`<bh-modal>`)** tái sử dụng đúng cơ chế Google Maps embed `Q2` của `RM-036`.

---

## 2. Cấu Trúc Tệp Triển Khai

### 2.1. Backend (`BookingHotel/`)
| Layer | Tệp | Thay đổi |
| --- | --- | --- |
| `Domain.Shared` | `Localization/BookingHotel/vi.json`, `en.json` | Bổ sung khóa `Menu:Wishlist` & `Wishlist:*` song ngữ VI/EN |
| `Application.Contracts` | `PublicHotels/ICustomerFavoriteHotelAppService.cs` | Thêm `Task ClearAllAsync();` |
| `Application` | `PublicHotels/CustomerFavoriteHotelAppService.cs` | Triển khai `ClearAllAsync()` (Zero IDOR theo `CurrentUser.GetId()`) |
| `HttpApi` | `Controllers/PublicHotels/CustomerFavoriteHotelController.cs` | Thêm `[HttpDelete]` → `ClearAllAsync()` |
| `EntityFrameworkCore.Tests` | `PublicHotels/PublicHotelListingRedesignTests.cs` | Bổ sung kiểm thử `ClearAllAsync()` và cô lập giữa 2 user |

### 2.2. Frontend (`BookingHotel/angular/src/app/`)
| Tệp | Thay đổi |
| --- | --- |
| `public/services/customer-wishlist.service.ts` | Thêm `clearAll()`, đồng bộ sạch khi login/logout |
| `layout/customer/customer-layout.component.ts` / `.html` / `.scss` | Nút Trái tim + badge đếm trên Header, lối tắt dropdown & mobile menu, breadcrumb `/wishlist`, gọi `wishlist.ensureLoaded()` & `clearInMemoryOnLogout()` |
| `app.routes.ts` | Đăng ký route `/wishlist` trỏ tới `CustomerWishlistComponent` |
| `public/wishlist/customer-wishlist.component.ts` / `.html` / `.scss` | Trang `/wishlist` đầy đủ: chọn ngày/khách xem giá thật, lọc tỉnh/thành, sắp xếp 5 chế độ, banner khách vãng lai, thông báo mục tạm ngừng bán (`Q3`), thẻ gọn chuẩn `RM-036`, Sticky Comparison Bar + `<bh-modal>` So sánh song song 2–3 khách sạn (`Q2`), Modal Bản đồ, Modal xác nhận Xóa tất cả, Skeleton & Empty State |
| `shared/localization/fallback-localizations.ts` | Chạy `npm run sync:i18n` |

---

## 3. Kiểm Tra Hiến Pháp Dự Án
- [x] **0 EF Core Migration mới** (`Q1`).
- [x] **Zero Mock Data & Zero IDOR:** Giá/đánh giá/tồn kho lấy thật từ Backend; `ClearAllAsync` lọc chặt theo `CurrentUser.GetId()`.
- [x] **Zero Native Controls:** 100% `<bh-searchable-select>`, `<bh-modal>`, `<bh-hotel-search-bar>`.
- [x] **Thương hiệu Khách hàng:** `#990000` / `#000000` / `#FFFFFF`, font `Lora` / `Be Vietnam Pro`.
- [x] **100% Song ngữ VI/EN:** Không để sót bất kỳ khóa localization nào.

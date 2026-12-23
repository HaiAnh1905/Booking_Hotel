# Danh Sách Công Việc (Tasks): Trang Danh Sách Yêu Thích & Wishlist Khách Hàng (RM-037)

**Feature:** `037-customer-wishlist-page`  
**Plan:** [plan.md](./plan.md) | **Spec:** [spec.md](./spec.md) | **Contracts:** [wishlist-api.md](./contracts/wishlist-api.md)  
**Database Migrations:** **0** (`Q1` — tái sử dụng bảng `AppCustomerFavoriteHotels`)

---

## Phase 1 — Backend API & Localization

- [x] **T001** [P] Bổ sung `Task ClearAllAsync();` vào `ICustomerFavoriteHotelAppService.cs`, triển khai `ClearAllAsync()` (lọc chặt `f => f.UserId == CurrentUser.GetId()`, Zero IDOR) trong `CustomerFavoriteHotelAppService.cs` và thêm endpoint `[HttpDelete]` tại `CustomerFavoriteHotelController.cs`.
- [x] **T002** [P] Bổ sung đầy đủ khóa song ngữ `Menu:Wishlist` và `Wishlist:*` (tiêu đề, phụ đề, bộ lọc/sắp xếp, banner khách vãng lai, thông báo mục tạm ngừng bán, xóa tất cả, so sánh 2–3 khách sạn, tiêu chí bảng so sánh, nhãn giá tốt nhất, empty state) vào `vi.json`, `en.json` và chạy `npm run sync:i18n`.

---

## Phase 2 — Frontend Service, Header Navigation & Routing

- [x] **T003** [P] Mở rộng `BookingHotel/angular/src/app/public/services/customer-wishlist.service.ts` thêm phương thức `clearAll()` (xóa `localStorage` hoặc gọi `DELETE /api/app/customer/favorite-hotels` kèm rollback khi lỗi) và `add(hotelId)` để hỗ trợ hoàn tác nhanh.
- [x] **T004** Cập nhật `BookingHotel/angular/src/app/layout/customer/customer-layout.component.ts` / `.html` / `.scss` và `BookingHotel/angular/src/app/app.routes.ts`:
  - Đăng ký route `/wishlist` (công khai cho cả khách vãng lai & khách đã đăng nhập).
  - Thêm icon Trái tim + badge đếm số lượng trên Header Khách hàng (cập nhật reactive từ `CustomerWishlistService`), mục **Danh sách yêu thích** trong menu tài khoản & mobile drawer, gọi `wishlist.ensureLoaded()` khi init và `wishlist.clearInMemoryOnLogout()` khi logout, cùng cấu hình breadcrumb `/wishlist`.

---

## Phase 3 — Trang `/wishlist` & So Sánh Song Song 2–3 Khách Sạn

- [x] **T005** Xây dựng `BookingHotel/angular/src/app/public/wishlist/customer-wishlist.component.ts` / `.html` / `.scss` chuẩn Concept Khách hàng (`#990000` / `#000000` / `#FFFFFF`), 0 native `<select>` / `<input type="date">`:
  - Tiêu đề + tổng số khách sạn đã lưu + nút **Xóa tất cả** (kèm `<bh-modal>` xác nhận).
  - Banner gợi ý đăng nhập cho khách vãng lai (khi `count > 0`) dẫn tới `/auth/login?returnUrl=/wishlist`.
  - Thanh chọn nhanh ngày nhận–trả phòng / số khách / số phòng (`<bh-hotel-search-bar variant="compact" [requireDestination]="false">`) + bộ lọc Tỉnh/Thành phố (`<bh-searchable-select>`, dùng `formatShortCityName`) + sắp xếp 5 chế độ (`Mới lưu gần nhất`, `Giá thấp đến cao`, `Giá cao đến thấp`, `Đánh giá cao nhất`, `Hạng sao cao nhất`).
  - Thông báo nhẹ khi có khách sạn đã lưu hiện tạm ngừng bán / chưa mở giá (`Q3`).
  - Thẻ khách sạn gọn tối giản đồng nhất `RM-036` (tên, sao vàng thuần, điểm đánh giá thật góc trên phải, tỉnh/thành phố + nút Xem bản đồ, tối đa 3 tiện ích + `N+`, giá/đêm + thuế phí + CTA **Chọn phòng** mở `/hotels/:id` bảo toàn ngày lưu trú), kèm nút **Bỏ yêu thích** và nút/checkbox **So sánh** (tối đa 3 khách sạn).
  - **Sticky Comparison Bar** + **`<bh-modal>` cỡ `xl` So sánh song song 2–3 khách sạn (`Q2`)** đánh dấu giá tốt nhất, đối chiếu sao, đánh giá `RM-033`, tình trạng phòng, chính sách, tiện ích và CTA **Chọn phòng**.
  - Modal **Xem bản đồ** (`<bh-modal>` Google Maps embed), Skeleton Loading và Empty State với CTA khám phá `/hotels`.

---

## Phase 4 — Kiểm Thử & Nghiệm Thu

- [x] **T006** Bổ sung kiểm thử `ClearAllAsync` (xóa toàn bộ Wishlist của user A mà không ảnh hưởng user B — Zero IDOR) trong `BookingHotel/test/BookingHotel.EntityFrameworkCore.Tests/PublicHotels/PublicHotelListingRedesignTests.cs`.
- [x] **T007** Kiểm chứng tuần tự: chạy audit i18n xác nhận 0 khóa bị thiếu → `npx ngc -p tsconfig.app.json --noEmit` (0 Errors) → `dotnet build` `BookingHotel.HttpApi` & `BookingHotel.EntityFrameworkCore.Tests` (0 Errors) → `PublicHotelListingRedesignTests` PASS 100%.
- [x] **T008** Đánh dấu `[x]` toàn bộ `T001`–`T008` trong `tasks.md`, cập nhật `spec.md` → `Implemented` và cập nhật `RM-037` → `xong` trong `docs/roadmap.md`.

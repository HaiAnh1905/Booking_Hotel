# Checklist Yêu Cầu: Trang Danh Sách Yêu Thích & Wishlist Khách Hàng (RM-037)

- [x] Kế thừa trực tiếp thực thể `CustomerFavoriteHotel`, API `/api/app/customer/favorite-hotels` và `CustomerWishlistService` từ `RM-036`.
- [x] Bao phủ đầy đủ điểm vào Header (icon Trái tim + badge đếm), menu tài khoản, mobile menu và breadcrumb khách hàng.
- [x] Hỗ trợ đầy đủ cả khách vãng lai (`localStorage` + banner gợi ý đăng nhập) và khách đã đăng nhập (DB + auto sync).
- [x] Đảm bảo 100% Zero Mock Data, Zero IDOR (`CurrentUser.GetId()`), Zero native `<select>` / `<input type="date">`.
- [x] Đảm bảo phong cách thẻ gọn gàng đồng nhất với `RM-036` và thương hiệu Booking Hotel (`#990000` / `#000000` / `#FFFFFF`).
- [x] Xác định rõ 3 câu hỏi chốt nghiệp vụ cho bước `/speckit.clarify RM-037`.

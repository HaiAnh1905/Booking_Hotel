# Nghiên Cứu & Quyết Định Kiến Trúc: RM-014 Đặt Phòng Khách Hàng

**Tính năng**: `015-customer-booking-checkout`  
**Ngày**: 2026-11-26  
**Đặc tả**: [spec.md](./spec.md)

---

## 1. Phạm Vi Đa Khách Thuê (Cross-Tenant) Cho Đơn Đặt Phòng Của Khách Hàng

- **Quyết định**: Tài khoản khách hàng đăng nhập ở cấp Host (`CurrentTenant.Id == null`), trong khi khách sạn và các đơn vận hành thuộc về từng `TenantId` riêng biệt. `CustomerBookingAppService` tạm tắt bộ lọc `IMultiTenant` khi xác thực phòng trống của khách sạn và khi truy vấn danh sách đơn của chính khách hàng đang đăng nhập (`b.GuestId == CurrentUser.GetId()`), đồng thời gán tường minh `TenantId = hotel.TenantId` cho cả `Booking` và `BookingRoomGuest` khi lưu xuống CSDL.
- **Lý do**: Đảm bảo đơn đặt phòng khách vừa tạo lập tức hiển thị trong phân hệ Lễ tân (RM-012) và Quản lý khách sạn (RM-008) của đúng khách sạn dưới bộ lọc đa khách thuê chuẩn của ABP, trong khi khách hàng vẫn xem được toàn bộ lịch sử đặt phòng xuyên chuỗi trong **My Bookings**.
- **Phương án thay thế đã cân nhắc**:
  - Giữ `TenantId = null` trên đơn của khách: Bị loại vì bộ lọc đa khách thuê của Lễ tân/Quản lý sẽ không nhìn thấy đơn khách vừa đặt.

## 2. Chống Đặt Trùng Phòng Cuối Cùng (Last-Room Concurrency Protection)

- **Quyết định**: Bảo vệ vùng tranh chấp của `CreateAsync` (kiểm tra lại phòng trống → chèn `Booking` → `SaveChangesAsync`) bằng khóa bất đồng bộ theo cặp khóa `(HotelId, RoomTypeId)` bên trong một `IUnitOfWork` transaction riêng biệt (kết hợp `sp_getapplock` trên SQL Server khi chạy môi trường thực tế, tự động fallback sang `SemaphoreSlim` theo khóa khi chạy EF Core InMemory test). Đồng thời tính cả `BookingStatus.PendingPayment` và cộng dồn `Math.Max(1, b.RoomsCount)` khi tính số phòng đã được giữ chỗ.
- **Lý do**: Ngăn chặn triệt để hai yêu cầu đồng thời cho phòng trống cuối cùng cùng đọc thấy `available == 1` và chèn hai đơn chồng lấn ngày, đồng thời vẫn kiểm thử tự động 100% được trong EF Core InMemory mà không lỗi SQL thuần.
- **Phương án thay thế đã cân nhắc**:
  - Khóa lạc quan (`ConcurrencyStamp`) trên `RoomType`: Bị loại vì thao tác thêm vào `AppBookings` không sửa bảng `RoomType`, dễ gây xung đột giả giữa các ngày không liên quan.
  - Gán sẵn số phòng vật lý (`RoomAssignment`) ngay khi đặt: Bị loại vì gán số phòng thực tế thuộc thẩm quyền Lễ tân ở RM-012 (`RoomAssignmentStatus.Unassigned` ban đầu).

## 3. Chống Gửi Trùng Đơn (Idempotency)

- **Quyết định**: Nhận thêm `IdempotencyKey` (chuỗi GUID do client sinh cho mỗi phiên xác nhận, tối đa 64 ký tự) trong `CreateCustomerBookingInput`, lưu trên `Booking` kèm unique index có điều kiện `(GuestId, IdempotencyKey) WHERE IdempotencyKey IS NOT NULL AND IsDeleted = 0`. Nếu cùng một khách hàng gửi lại đúng `IdempotencyKey` đó (do nhấn đúp hoặc retry mạng), trả về ngay đơn đã tạo thay vì tạo bản sao mới.
- **Lý do**: Bảo vệ an toàn ở cả tầng giao diện (vô hiệu hóa nút khi đang gửi) lẫn tầng cơ sở dữ liệu.
- **Phương án thay thế đã cân nhắc**:
  - Chỉ khóa nút trên Frontend: Bị loại vì lỗi mạng retry hoặc tải lại trang vẫn có thể gây gửi trùng POST request.

## 4. Tính Bất Biến Của Giá & Lưu Ảnh Chụp Bảng Giá (Pricing Snapshot)

- **Quyết định**: Tính lại toàn bộ giá từng đêm, thuế/phí, tiền cọc và tổng tiền phải trả phía Backend thông qua `PublicHotelDiscoveryDomainService` + `RoomPricingDomainService` trong `CreateAsync`. Lưu thêm trường `PricingSnapshotJson` gọn nhẹ trên `Booking` chứa bảng giá từng đêm, quyền lợi bữa sáng, mốc hủy miễn phí, giờ nhận/trả phòng và thông tin khách sạn tại thời điểm đặt.
- **Lý do**: Đảm bảo nguyên tắc không tin cậy dữ liệu tài chính từ client (Hiến pháp điều VI) và giúp trang Xác nhận & My Bookings luôn hiển thị đúng giá/chính sách đã thỏa thuận kể cả khi khách sạn đổi bảng giá về sau.
- **Phương án thay thế đã cân nhắc**:
  - Tính lại giá khi mở My Bookings: Bị loại vì thay đổi giá trong tương lai sẽ làm sai lệch lịch sử đơn đã đặt.

## 5. Bảo Toàn Phiên Đặt Phòng Xuyên Qua Bước Đăng Nhập

- **Quyết định**: Tạo service `BookingCheckoutSessionService` (lưu trên `sessionStorage`) để giữ thông số lưu trú đã chọn (`hotelId`, `roomTypeId`, `ratePlanId`, `checkInDate`, `checkOutDate`, `adults`, `children`, `rooms`). Bảo vệ `/booking` và `/my-bookings` bằng Angular `customerAuthGuard` chuyển hướng khách chưa đăng nhập sang `/auth/login?returnUrl=...` và giữ nguyên lựa chọn để quay thẳng về trang Thông tin đặt phòng sau khi đăng nhập thành công.
- **Lý do**: Đáp ứng trọn vẹn Làm rõ Q1 mà không làm mất lựa chọn phòng của khách và không mở lộ endpoint đặt phòng cho người chưa xác thực.
- **Phương án thay thế đã cân nhắc**:
  - Truyền toàn bộ trạng thái chỉ qua query string: Bị loại vì dễ bị rơi mất tham số khi chuyển hướng qua form đăng nhập/đăng ký; kết hợp query param + `sessionStorage` an toàn hơn.

## 6. Gửi Email Xác Nhận Đặt Phòng

- **Quyết định**: Inject `IEmailSender` của ABP trong `CustomerBookingAppService` để gửi email xác nhận HTML song ngữ (theo ngôn ngữ hiện hành `vi`/`en`, dùng đúng tên thương hiệu `Booking Hotel` viết cách rời) trong khối `try/catch` ngay sau khi transaction lưu Booking hoàn tất. Ghi log bằng `ILogger` nếu SMTP lỗi mà không rollback hay làm lỗi đơn đặt phòng.
- **Lý do**: Tận dụng cấu hình SMTP sẵn có trong `appsettings.json` và đáp ứng yêu cầu Edge Case rằng lỗi máy chủ email tạm thời không bao giờ làm mất đơn đặt phòng hợp lệ.
- **Phương án thay thế đã cân nhắc**:
  - Gửi email đồng bộ có ném lỗi bên trong DB transaction: Bị loại vì lỗi timeout SMTP sẽ rollback mất đơn của khách.

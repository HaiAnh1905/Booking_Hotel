# Hướng Dẫn Kiểm Thử & Xác Minh Nhanh: RM-014 Đặt Phòng Khách Hàng

**Tính năng**: `015-customer-booking-checkout`  
**Tài liệu tham chiếu**: [spec.md](./spec.md) · [data-model.md](./data-model.md) · [contracts/customer-booking-api.md](./contracts/customer-booking-api.md)

---

## 1. Điều Kiện Tiên Quyết

- SQL Server đang chạy và kết nối được tới CSDL `BookingHotel`.
- Backend đã build thành công và đã áp dụng EF Core migration `Add_Customer_Booking_Checkout_Fields_And_RoomGuests`.
- Có ít nhất 1 khách sạn đang hoạt động (`Operating`) kèm ít nhất 1 Hạng phòng, tối thiểu 2 phòng vật lý đang hoạt động và ít nhất 1 Gói giá mở bán (`PayAtHotel` và tùy chọn `PrepayBeforeCheckIn`).
- Có sẵn 1 tài khoản Khách hàng (Customer) để đăng nhập kiểm thử.

---

## 2. Lệnh Build, Migrate & Chạy Kiểm Thử

```powershell
# 1. Áp dụng EF Core migration
dotnet ef database update --project src/BookingHotel.EntityFrameworkCore --startup-project src/BookingHotel.DbMigrator

# 2. Chạy unit test Domain & integration test Application (phòng trống, chống đặt trùng, tính giá, PayAtHotel/PendingPayment)
dotnet test test/BookingHotel.Domain.Tests/BookingHotel.Domain.Tests.csproj
dotnet test test/BookingHotel.Application.Tests/BookingHotel.Application.Tests.csproj --filter "CustomerBooking"

# 3. Kiểm tra biên dịch template & TypeScript của Angular
Set-Location angular
.\node_modules\.bin\ngc -p tsconfig.app.json --noEmit
```

---

## 3. Các Kịch Bản Xác Minh End-to-End

1. **Chuyển hướng đăng nhập & Bảo toàn lựa chọn (US1 / FR-001)**:
   - Mở `/hotels/:id` khi chưa đăng nhập, chọn hạng phòng & gói giá, nhấn Tiếp tục đặt phòng.
   - Xác nhận hệ thống chuyển sang `/auth/login`, sau khi đăng nhập bằng tài khoản Khách hàng sẽ quay thẳng về `/booking` với đúng khách sạn, hạng phòng, ngày, số khách, số phòng đã chọn và thông tin người đặt được điền sẵn.
2. **Đặt nhiều phòng & Yêu cầu đặc biệt (US1)**:
   - Chọn đặt 2 phòng, bật tùy chọn "Đặt phòng cho người khác", nhập tên khách riêng cho Phòng 1 & Phòng 2, tick Yêu cầu đặc biệt (Phòng không hút thuốc, Nhận phòng sớm, Giờ đến `13:00`).
   - Xác nhận có hiển thị lưu ý yêu cầu đặc biệt không mặc nhiên được đảm bảo và nhãn các trường bắt buộc có dấu sao đỏ `*` không in đậm.
3. **Kiểm tra thông tin & Chặn khi chưa đồng ý chính sách (US2)**:
   - Chuyển sang bước Kiểm tra thông tin; kiểm tra đầy đủ dữ liệu, bảng giá từng đêm và tổng tiền khớp nhau.
   - Xác nhận không thể nhấn Xác nhận đặt phòng cho tới khi tick đủ 2 checkbox điều khoản & chính sách hủy/thanh toán.
   - Nhấn Quay lại chỉnh sửa và xác nhận dữ liệu đã nhập vẫn giữ nguyên.
4. **Tạo đơn Pay at Hotel & Trang Xác nhận (US3 & US4)**:
   - Xác nhận một đơn `Pay at Hotel`.
   - Xác nhận chuyển sang `/booking/confirmation/:id` hiển thị đủ: Mã đặt phòng, Tên khách sạn, Phòng & Gói giá, Ngày Check-in/Check-out, Người đặt & Khách từng phòng, Yêu cầu đặc biệt, Tổng tiền, Trạng thái thanh toán = **Chưa thanh toán (Unpaid)**, Trạng thái đơn = **Chờ xác nhận (Pending Confirmation)** và Chính sách nhận/trả phòng.
   - Mở **My Bookings** (`/my-bookings`) và xác nhận đơn mới hiển thị ngay cùng màn hình xem chi tiết đầy đủ.
   - Đăng nhập bằng tài khoản Lễ tân của khách sạn đó (`/frontdesk/reservations`) và xác nhận đơn mới lập tức xuất hiện trong hàng đợi chờ xác nhận kèm khách từng phòng và yêu cầu đặc biệt.
5. **Chống đặt trùng phòng trống cuối cùng (US3 / SC-003)**:
   - Chạy bài kiểm thử đồng thời với 2 lời gọi `CreateAsync` song song cho phòng trống cuối cùng trên khoảng ngày trùng nhau.
   - Xác nhận đúng 1 yêu cầu thành công và yêu cầu thứ hai trả lỗi `BookingHotel:RoomNoLongerAvailable` (0 trường hợp overbooking).
6. **Kiểm tra song ngữ Việt – Anh (SC-006)**:
   - Chuyển đổi ngôn ngữ `VI` ↔ `EN` trên `/booking`, `/booking/confirmation/:id` và `/my-bookings`; xác nhận không có key chưa dịch hay chữ cứng.

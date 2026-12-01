# Hướng dẫn Kiểm thử nhanh (Quickstart): RM-021 Đặt Thêm Phòng Trong Thời Gian Đang Lưu Trú

**Feature Branch:** `021-add-room-in-house-stay`  
**Tham chiếu:** [spec.md](spec.md) | [data-model.md](data-model.md) | [contracts/add-room-in-house-api.yaml](contracts/add-room-in-house-api.yaml)

---

## 1. Điều kiện tiên quyết (Prerequisites)

- Đã chạy EF Core Migration mới (`Add_Booking_Room_Additions_And_Parent_Link`) qua `BookingHotel.DbMigrator.exe` cho cả Host và Tenant DB.
- Backend `BookingHotel.HttpApi.Host` đang chạy tại `https://localhost:44386`.
- Angular Frontend đang chạy tại `http://localhost:4200`.
- Có sẵn ít nhất 1 đơn đặt phòng đang ở trạng thái **`CheckedIn`** thuộc cơ sở Lễ tân phụ trách, và còn ít nhất 1 phòng trống sạch (`Clean`/`Inspected`) cùng hạng + 1 phòng trống sạch khác hạng.

---

## 2. Kiểm thử tự động (Automated Verification)

```powershell
# 1. Domain Unit Tests (chế độ SameBookingMerge vs LinkedBooking, tính giá, validation phòng sạch & lệch giá)
dotnet test "d:\DFT\Booking_Hotel\BookingHotel\test\BookingHotel.Domain.Tests\BookingHotel.Domain.Tests.csproj" --filter "FullyQualifiedName~BookingRoomAdditionDomainServiceTests"

# 2. Backend Build (0 errors)
dotnet build "d:\DFT\Booking_Hotel\BookingHotel\src\BookingHotel.HttpApi.Host\BookingHotel.HttpApi.Host.csproj" --no-restore /nr:false -m:1

# 3. Angular Typecheck (0 errors)
Set-Location "d:\DFT\Booking_Hotel\BookingHotel\angular"
.\node_modules\.bin\ngc -p tsconfig.app.json --noEmit
```

---

## 3. Kịch bản Kiểm thử Đầu-Cuối (End-to-End Walkthrough)

### Kịch bản A — Đặt thêm phòng Cùng hạng trong chính ngày Check-in (`SameBookingMerge`)
1. Đăng nhập tài khoản **Lễ tân**, mở 1 đơn `CheckedIn` có `CheckInDate == hôm nay`, `RoomsCount == 1`, `PaymentStatus == Paid`.
2. Bấm nút **Đặt thêm phòng** trên chi tiết đơn (hoặc từ Sơ đồ buồng phòng / Lịch phân bổ phòng).
3. Giữ mặc định cùng hạng phòng, cùng ngày nhận/trả, số lượng `1`, chọn 1 phòng vật lý sạch, nhập tên khách lưu trú phòng 2, tick **Khách đã đồng ý chi phí phát sinh** và bấm **Xác nhận thêm phòng**.
4. **Kết quả kỳ vọng:**
   - Preview hiển thị chế độ **Gộp vào đơn hiện tại**, không cộng phụ thu Early Check-in (`0 ₫`).
   - Sau xác nhận: đơn gốc tăng thành `2` phòng, phòng mới chuyển `Occupied`, `TotalAmount` cộng đúng `AdditionalAmount`, `PaymentStatus` chuyển `PartiallyPaid`, `0` giao dịch thanh toán mới được tạo.
   - Room Rack, Room Timeline và Chi tiết đơn (Lễ tân, Quản lý, `/my-bookings`) đồng bộ tức thời; mục **Lịch sử đặt thêm phòng** & **Nhật ký kiểm toán** ghi nhận đầy đủ.

### Kịch bản B — Đặt thêm phòng Khác hạng hoặc từ Ngày giữa kỳ (`LinkedBooking`)
1. Từ cùng đơn `CheckedIn` trên, mở **Đặt thêm phòng**, chọn hạng phòng khác (hoặc đổi ngày nhận sang ngày mai).
2. Xác nhận Preview tự chuyển sang chế độ **Tạo đơn liên kết trong cùng nhóm lưu trú**.
3. Hoàn tất xác nhận.
4. **Kết quả kỳ vọng:**
   - Hệ thống tạo mới 1 đơn liên kết gắn `ParentBookingId = đơn gốc`, kế thừa `GuestId` của khách.
   - Nếu nhận ngay hôm nay: trạng thái `CheckedIn`, phòng chọn chuyển `Occupied`. Nếu nhận từ ngày mai: trạng thái `Confirmed`, phòng chọn trước (nếu có) chuyển `Reserved`.
   - Cả đơn gốc và đơn liên kết đều hiển thị mục **Đơn liên kết cùng nhóm lưu trú** (bấm chuyển nhanh qua lại).
   - Khách đăng nhập `/my-bookings` thấy đơn liên kết mới kèm nhãn liên kết và có nút thanh toán trực tuyến; không lộ ghi chú/tên nhân viên nội bộ.

### Kịch bản C — Banner nhắc nhở không chặn khi Check-out Đơn gốc
1. Mở hộp thoại **Check-out** trên đơn gốc khi đơn liên kết vẫn đang `CheckedIn` hoặc còn công nợ `> 0`.
2. **Kết quả kỳ vọng:** Hộp thoại Check-out hiển thị banner nhắc nhở liệt kê mã đơn liên kết, trạng thái và công nợ còn lại, đồng thời **vẫn cho phép** Lễ tân Check-out độc lập đơn gốc.

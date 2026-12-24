# Hướng Dẫn Kiểm Chứng (Quickstart): RM-042 Khóa Phòng Đồng Thời

**Feature:** `042-concurrent-room-locking` | **Date:** 2026-12-23

---

## 1. Áp Dụng Migration & Build Toàn Hệ Thống

```powershell
# 1. Build Backend (dùng -m:1 -nr:false trong sandbox Windows)
Set-Location "d:\DFT\Booking_Hotel\BookingHotel"
dotnet build src/BookingHotel.DbMigrator/BookingHotel.DbMigrator.csproj -m:1 -nr:false
dotnet build src/BookingHotel.HttpApi.Host/BookingHotel.HttpApi.Host.csproj -m:1 -nr:false

# 2. Chạy DbMigrator (cập nhật bảng AppRoomInventoryHolds & AppRoomAssignments.ConcurrencyStamp trên Host & Tenant)
dotnet run --project src/BookingHotel.DbMigrator/BookingHotel.DbMigrator.csproj --no-build

# 3. Kiểm tra biên dịch Angular & đồng bộ i18n
Set-Location "d:\DFT\Booking_Hotel\BookingHotel\angular"
npm run sync:i18n
npx ngc -p tsconfig.app.json --noEmit
```

---

## 2. Chạy Bộ Kiểm Thử Đồng Thời & Hồi Quy Backend

```powershell
Set-Location "d:\DFT\Booking_Hotel\BookingHotel"
dotnet test test/BookingHotel.EntityFrameworkCore.Tests/BookingHotel.EntityFrameworkCore.Tests.csproj --filter "FullyQualifiedName~ConcurrentRoomLockingTests|FullyQualifiedName~CustomerBookingAppServiceTests|FullyQualifiedName~CustomerBookingPromotionTests"
```

### Danh sách kịch bản bắt buộc PASS trong `ConcurrentRoomLockingTests`
1. **10 luồng đồng thời đặt 1 phòng cuối cùng (`SC-001`):** Đúng **1** đơn thành công, **9** yêu cầu bị từ chối bằng `BookingHotel:RoomNoLongerAvailable`, tổng đơn trong DB = `1`.
2. **Soft Hold 10 phút chặn khách thứ 2 (`Q1: A`):** Khách A gọi `PrepareAsync` → nhận `ActiveHold` (10 phút); Khách B kiểm tra chi tiết khách sạn & gọi `PrepareAsync` cho cùng ngày → `AvailableRoomCount = 0`, `IsAvailable = false`.
3. **F5 tái sử dụng Hold & không tự chặn chính mình (`Q2: A`):** Khách A gọi `PrepareAsync` lần 2 cho cùng lựa chọn → trả về đúng `HoldId` và `ExpiresAtUtc` cũ, `IsAvailable = true`.
4. **Giới hạn 1 Hold / khách hàng (`Q2: A`):** Khách A mở đặt phòng/ngày khác → Hold cũ tự chuyển `Released`, Hold mới `Active` được cấp, phòng cũ mở bán lại ngay cho Khách B.
5. **Chuyển đổi nguyên tử Hold → Booking (`FR-008`):** Khách A gọi `CreateAsync(HoldId)` → Hold chuyển `Converted` gắn `ConvertedBookingId`, không tính trùng thành 2 phòng, và đơn `PendingPayment` giữ chỗ tiếp 15 phút.
6. **Hold hết hạn trả phòng ngay & chặn chốt đơn với Hold đã hết hạn:** Khi `ExpiresAtUtc <= UtcNow`, khách B thấy phòng trống lại ngay, Worker chuyển trạng thái `Expired`, và `CreateAsync` với `HoldId` đã hết hạn ném `BookingHotel:RoomHoldExpired`.
7. **2 Lễ tân gán trùng 1 phòng vật lý đồng thời (`SC-002`):** Đúng **1** đơn gán thành công, đơn còn lại nhận lỗi xung đột, không tồn tại 2 `RoomAssignment` hoạt động trùng thời gian trên cùng `RoomId`.

---

## 3. Kiểm Chứng Thủ Công E2E (2 Trình Duyệt Song Song)

1. Chuẩn bị 1 hạng phòng chỉ còn đúng **1 phòng trống** cho ngày mai → ngày kia.
2. **Trình duyệt 1 (Khách A):** Chọn phòng bấm Đặt ngay sang `/booking` → thấy thanh **Đang giữ phòng cho bạn: 09:59** màu đỏ mận `#990000` / đen `#111111`.
3. **Trình duyệt 2 (Khách B):** Mở cùng khách sạn & ngày trên `/hotels/:id` → thấy hạng phòng đó hiển thị **Hết phòng** (0 phòng trống).
4. **Trình duyệt 1 (Khách A):** Thử nhấn **F5** → đồng hồ tiếp tục đếm ngược đúng thời gian còn lại, không báo hết phòng.
5. **Trình duyệt 1 (Khách A):** Bấm **Quay lại** (nhả phòng chủ động) → **Trình duyệt 2 (Khách B)** tự động cập nhật thấy còn **1 phòng trống** trở lại qua SignalR.
6. Lặp lại và hoàn tất đặt phòng trên Trình duyệt 1 → kiểm tra đơn tạo thành công, nếu trả trước chuyển sang đếm ngược thanh toán 15 phút trên `/my-bookings`.

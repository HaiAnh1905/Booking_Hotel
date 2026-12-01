# Quickstart Validation Guide: RM-018 — Room Assignment Timeline & Multi-Room Assignment

**Feature**: `018-room-assignment-timeline` | **Date**: 2026-11-30  
**References**: [spec.md](./spec.md) | [data-model.md](./data-model.md) | [contracts/room-assignment-timeline-api.md](./contracts/room-assignment-timeline-api.md)

---

## 1. Điều kiện tiên quyết (Prerequisites)

- .NET 10 SDK + EF Core CLI (`dotnet ef`)
- SQL Server (`localhost\SQLEXPRESS`, database `BookingHotel`) đang chạy
- Node.js / Angular workspace tại `BookingHotel/angular`
- Tài khoản thử nghiệm đã phân công chi nhánh (`UserHotelAssignment`):
  - 1 tài khoản `HotelManager` (để kiểm tra cấu hình `TurnoverBufferMinutes` và `/manager/room-timeline`)
  - 1 tài khoản `Receptionist` (để kiểm tra `/frontdesk/room-timeline`, gán đa phòng và kiểm tra chặn quyền sửa buffer)

---

## 2. Lệnh kiểm tra Build, Migration & Unit Test

```powershell
# 1. Áp dụng Migration mới (Add_Room_Assignment_Timeline_And_Turnover_Buffer)
cd d:\DFT\Booking_Hotel\BookingHotel
dotnet ef database update --project src/BookingHotel.EntityFrameworkCore --startup-project src/BookingHotel.HttpApi.Host

# 2. Chạy DbMigrator đảm bảo seed quyền & dữ liệu ổn định
cd d:\DFT\Booking_Hotel\BookingHotel\src\BookingHotel.DbMigrator
dotnet run

# 3. Chạy Domain Unit Tests (bao gồm bộ test Turnover Buffer, Overlap, Multi-room invariants)
cd d:\DFT\Booking_Hotel\BookingHotel
dotnet test test/BookingHotel.Domain.Tests/BookingHotel.Domain.Tests.csproj --filter "FullyQualifiedName~FrontdeskStayDomainServiceTests"

# 4. Build Backend API Host
dotnet build src/BookingHotel.HttpApi.Host/BookingHotel.HttpApi.Host.csproj --no-restore -m:1 -nr:false

# 5. Kiểm tra Strict TypeScript & Template Angular
cd d:\DFT\Booking_Hotel\BookingHotel\angular
.\node_modules\.bin\ngc -p tsconfig.app.json --noEmit
```

---

## 3. Kịch bản kiểm thử End-to-End (UAT Walkthrough)

### Scenario 1 — Quan sát Dòng thời gian & Chuyển tab nhanh (US1)
1. Đăng nhập tài khoản **Receptionist**, mở `/frontdesk/room-rack` → nhấn nút chuyển **Dòng thời gian** sang `/frontdesk/room-timeline`.
2. Đổi khung ngày `7 / 14 / 30 ngày`, lọc theo Hạng phòng, Tầng, Từ khóa, bật/tắt tùy chọn đơn `Completed`.
3. **Kỳ vọng**:
   - Hiển thị đủ hàng phòng nhóm theo Hạng phòng/Tầng, các thanh Booking đúng mốc ngày/giờ, khối `RoomClosure` tách màu riêng, và khung **Đơn chờ gán phòng** mặc định liệt kê đơn `Confirmed` chưa gán đủ phòng (có toggle lọc thêm `PendingConfirmation`/`PendingPayment`).
   - Toàn bộ nhãn tiếng Việt/Anh dịch đầy đủ khi chuyển ngôn ngữ.

### Scenario 2 — Booking nối tiếp cùng phòng & Kiểm tra khoảng đệm chuyển giao (US3)
1. Đảm bảo khách sạn có `StandardCheckOutTime = 12:00`, `StandardCheckInTime = 14:00`, `TurnoverBufferMinutes = 60`.
2. Trên phòng `201`, gán Booking A (`01/12 → 03/12`) và Booking B (`03/12 → 05/12`).
3. **Kỳ vọng**:
   - Gán thành công cả hai Booking trên cùng phòng `201` (khoảng trống `120 phút >= 60 phút`).
   - Timeline hiển thị hai thanh nối tiếp trên cùng hàng `201` với huy hiệu chuyển giao xanh `120p`.
4. Thử gán thêm Booking C (`02/12 → 04/12`) vào phòng `201`:
   - **Kỳ vọng**: Phòng `201` bị ẩn khỏi danh sách phòng khả dụng; nếu gọi trực tiếp API sẽ trả lỗi xung đột.

### Scenario 3 — Gán đa phòng, Trạng thái `PartiallyAssigned`, Đổi phòng 1-đổi-1 & Check-in đa phòng (US2)
1. Tạo 1 Booking `Confirmed` có `RoomsCount = 2` (hoặc tạo Direct Booking 2 phòng từ Manager).
2. Mở hộp thoại **Gán phòng**, chỉ chọn 1 phòng (`201`) và lưu:
   - **Kỳ vọng**: Trạng thái phân bổ chuyển sang `PartiallyAssigned` (`1/2 phòng`); nút Check-in bị chặn nếu chưa đủ 2 phòng.
3. Mở gán phòng lần nữa, chọn thêm phòng `202` (`[201, 202]`) và lưu:
   - **Kỳ vọng**: Chuyển sang `Assigned` (`2/2 phòng`); cả 2 hàng `201`, `202` đều hiển thị thanh Booking trên Timeline.
4. Thực hiện **Check-in** cho đơn 2 phòng:
   - **Kỳ vọng**: Nếu 1 trong 2 phòng đang `Dirty`, hệ thống chặn nguyên tử; khi cả 2 phòng đều sạch/sẵn sàng, Check-in thành công và cả `201` và `202` cùng chuyển `Occupied`.
5. Khi đơn đang `CheckedIn`, nhấn **Đổi phòng** riêng cho `202 → 205` (phòng `205` sạch):
   - **Kỳ vọng**: Chỉ `202` được thay bằng `205` (`202` giải phóng về `Vacant`, `205` thành `Occupied`), phòng `201` giữ nguyên không bị mất phân bổ; Audit Log ghi nhận `ReassignRoom`.

### Scenario 4 — Kiểm tra xung đột trả muộn & Điều phối chuyển phòng Booking kế tiếp (US4)
1. Từ Scenario 2 (phòng `201` có Booking A trả `03/12 12:00`, Booking B nhận `03/12 14:00`), mở thanh Booking A trên Timeline → mở công cụ **Kiểm tra xung đột đổi khung giờ**.
2. Chọn giờ trả thử nghiệm `03/12 13:30` (khoảng trống chỉ còn `30 phút < 60 phút`):
   - **Kỳ vọng**: Hệ thống báo xung đột với **Booking B** (thiếu 30 phút so với buffer 60 phút), đồng thời hiển thị các phòng trống cùng hạng (ví dụ `202`) kèm nút chuyển phòng nhanh cho Booking B.
3. Nhấn chuyển Booking B sang `202`, sau đó kiểm tra lại `03/12 13:30` cho Booking A:
   - **Kỳ vọng**: Kết quả báo **Không còn xung đột** (`CanAccommodate = true`); dữ liệu giờ trả gốc của Booking A không bị sửa tự động.

### Scenario 5 — Đồng bộ tự động & Phân quyền cấu hình `TurnoverBufferMinutes` (US5 & EC-02)
1. Đăng nhập **Receptionist**: xác nhận trên `/frontdesk/room-timeline` chỉ thấy giá trị buffer (không có nút sửa); gọi trực tiếp `PUT /api/app/frontdesk/room-timeline/turnover-buffer` phải trả **403 Forbidden**.
2. Đăng nhập **Hotel Manager**: mở `/manager/room-timeline` (kiểm tra giao diện Concept Quản lý + chuyển chi nhánh theo Property Selector).
3. Thử nhập `TurnoverBufferMinutes = 150` (> 120 phút khoảng trống tiêu chuẩn `12:00 → 14:00`):
   - **Kỳ vọng**: Hiển thị cảnh báo tác động lên đơn nối tiếp cùng ngày và yêu cầu xác nhận trước khi lưu; sau khi xác nhận, lưu thành công và đồng bộ với `/manager/hotel-profile`; thanh nối tiếp `12:00 → 14:00` trên Timeline lập tức hiện cảnh báo thiếu khoảng đệm (`120p < 150p`).
4. Thực hiện **Gia hạn (`RM-017`)** trên Booking A và **Hủy** Booking B:
   - **Kỳ vọng**: Timeline lập tức kéo dài thanh Booking A và gỡ bỏ thanh Booking B khỏi hàng phòng tương ứng.

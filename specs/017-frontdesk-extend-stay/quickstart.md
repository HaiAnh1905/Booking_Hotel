# Hướng Dẫn Kiểm Thử Nhanh (Quickstart & Verification): RM-017

**Feature Branch**: `017-frontdesk-extend-stay`  
**Ngày tạo**: 2026-11-27

---

## 1. Lệnh Build, Migration & Kiểm Thử Tự Động

### 1.1. Tạo & áp dụng EF Core Migration (từ thư mục `BookingHotel`)
```powershell
# 1. Build DbMigrator trước
dotnet build src/BookingHotel.DbMigrator/BookingHotel.DbMigrator.csproj -m:1 -nr:false

# 2. Tạo Migration mới
dotnet ef migrations add Add_Frontdesk_Extend_Stay_And_Audit `
  --project src/BookingHotel.EntityFrameworkCore/BookingHotel.EntityFrameworkCore.csproj `
  --startup-project src/BookingHotel.DbMigrator/BookingHotel.DbMigrator.csproj `
  --no-build

# 3. Chỉnh sửa Migration Up() để thêm SQL backfill giao dịch lịch sử cho Booking cũ đã Paid (Q4)
# 4. Build lại DbMigrator sau khi chỉnh Migration
dotnet build src/BookingHotel.DbMigrator/BookingHotel.DbMigrator.csproj -m:1 -nr:false

# 5. Áp dụng Migration lên SQL Server
dotnet ef database update `
  --project src/BookingHotel.EntityFrameworkCore/BookingHotel.EntityFrameworkCore.csproj `
  --startup-project src/BookingHotel.DbMigrator/BookingHotel.DbMigrator.csproj `
  --no-build

# 6. Chạy DbMigrator để seed quyền ExtendStay & AllowCheckoutWithOutstandingBalance cho các Role
dotnet run --project src/BookingHotel.DbMigrator/BookingHotel.DbMigrator.csproj --no-build
```

### 1.2. Chạy Unit Tests Domain
```powershell
dotnet test test/BookingHotel.Domain.Tests/BookingHotel.Domain.Tests.csproj `
  --filter "FullyQualifiedName~BookingStayExtensionDomainServiceTests|FullyQualifiedName~BookingPaymentDomainServiceTests|FullyQualifiedName~FrontdeskStayDomainServiceTests"
```

### 1.3. Kiểm tra Build Backend & Frontend
```powershell
# Backend
dotnet build src/BookingHotel.HttpApi.Host/BookingHotel.HttpApi.Host.csproj -m:1 -nr:false

# Frontend (Angular strict typecheck + template check)
cd angular
.\node_modules\.bin\ngc -p tsconfig.app.json --noEmit
```

---

## 2. Kịch Bản Kiểm Thử Đầu-Cuối (E2E Verification Checklist)

### Kịch bản 1 — Gia hạn thành công giữ nguyên Rate Plan gốc (`US1`, `US2`)
1. Đăng nhập tài khoản **Receptionist**, mở `/frontdesk/reservations` hoặc `/frontdesk/room-rack`.
2. Chọn Booking đang `CheckedIn` (đã gán phòng, ví dụ phòng 201, Check-out 28/11).
3. Nhấn **Gia hạn lưu trú (Extend Stay)** → chọn ngày Check-out mới `30/11` (+2 đêm).
4. Kiểm tra Preview hiển thị:
   - Bảng giá từng đêm (28/11, 29/11), tổng tiền phát sinh, tổng mới, đã thanh toán, còn phải thanh toán.
   - Chưa thay đổi bất kỳ dữ liệu nào trong CSDL (nếu bấm Hủy, ngày Check-out giữ nguyên 28/11).
5. Tích xác nhận khách đồng ý → nhấn **Xác nhận gia hạn**.
6. Xác minh:
   - `Booking.CheckOutDate = 30/11`, `RoomAssignment.ToDate = 30/11`, `Booking.TotalAmount` tăng đúng bằng `AdditionalAmount`.
   - Không phát sinh `PaymentTransaction` mới; `PaymentStatus` tự chuyển `Paid` → `PartiallyPaid` (hoặc giữ `Unpaid` nếu trước đó chưa trả).
   - Drawer Booking hiển thị 1 bản ghi trong **Lịch sử gia hạn**.

### Kịch bản 2 — Xung đột phòng vật lý với Booking B (`US3`)
1. Tạo Booking B (`Confirmed`) và gán vào phòng 201 từ `28/11` đến `29/11`.
2. Mở Extend Stay cho Booking A (đang `CheckedIn` phòng 201 đến `28/11`) và chọn `30/11`.
3. Xác minh hệ thống hiển thị cảnh báo chi tiết Booking B (mã đơn, tên khách, khoảng xung đột, nút mở nhanh Booking B) và **khóa nút Xác nhận gia hạn**.
4. Lễ tân chuyển Booking B sang phòng 202 bằng chức năng đổi phòng hiện có → quay lại Booking A bấm **Kiểm tra lại (Preview)** → xung đột biến mất, cho phép xác nhận gia hạn.

### Kịch bản 3 — Rate Plan gốc hết hiệu lực hoặc dính CTD (`BR-004`, `Q2`)
1. Đặt cờ `CTD` vào ngày `30/11` (hoặc tắt `HotelRatePlan.IsActive = false`) cho Rate Plan gốc của Booking A.
2. Mở Extend Stay đến `30/11` → xác minh hệ thống báo rõ Rate Plan cũ không khả dụng, hiển thị danh sách Rate Plan thay thế kèm chính sách Bữa sáng / Hủy / Thanh toán và chặn xác nhận khi chưa chọn.
3. Chọn Rate Plan thay thế → bảng giá tính lại → xác nhận gia hạn → kiểm tra `BookingStayExtension.IsAlternativeRatePlan = true` và `StayOperationAuditLog` có bản ghi `SelectAlternativeRatePlan` + `ConfirmExtendStay`.

### Kịch bản 4 — Thu tiền bổ sung từng phần & Thanh toán Online trên `/my-bookings` (`US4`, `Q1`, `Q3`)
1. Sau khi gia hạn phát sinh `1.000.000 VNĐ`, mở **Xác nhận đã thu tiền** trên Booking A:
   - Thử nhập `1.200.000` → bị chặn vì vượt quá công nợ.
   - Nhập `400.000` (Cash) → thành công, tạo `PaymentTransaction` mới, `TotalPaidAmount` tăng `400.000`, `OutstandingAmount = 600.000`, `PaymentStatus = PartiallyPaid`.
2. Đăng nhập tài khoản **Customer** mở `/my-bookings`:
   - Xác minh ngày Check-out mới (`30/11`), tổng tiền, đã thanh toán và số tiền còn thiếu `600.000 VNĐ`.
   - Bấm **Thanh toán ngay** → hoàn tất cổng thanh toán (Simulated/VNPay) đúng `600.000 VNĐ` → `OutstandingAmount = 0`, `PaymentStatus = Paid`.

### Kịch bản 5 — Cảnh báo công nợ & Quyền ngoại lệ khi Check-out (`US5`, `Q5`)
1. Tạo trường hợp Booking đang `CheckedIn` còn `OutstandingAmount > 0`.
2. Đăng nhập **Receptionist** (không có quyền `AllowCheckoutWithOutstandingBalance`) → bấm Check-out → thấy hộp thoại cảnh báo công nợ, nút Xác nhận Check-out bị khóa (và gọi trực tiếp API cũng bị từ chối `403/BusinessException`), có nút dẫn sang **Thu tiền bổ sung ngay**.
3. Đăng nhập **Hotel Manager** (có quyền `AllowCheckoutWithOutstandingBalance`) → mở Check-out → bật ngoại lệ Check-out còn công nợ → bỏ trống lý do bị chặn → nhập lý do hợp lệ → hoàn tất Check-out.
4. Xác minh:
   - `BookingStatus = Completed`, `PaymentStatus` giữ nguyên `PartiallyPaid` / `Unpaid`, `OutstandingAmount` bảo toàn.
   - Vẫn có thể ghi nhận thu nợ tiếp ở Payment Management hoặc Customer trả online trên `/my-bookings`.
   - Mở chi tiết Booking bên **Manager** thấy đầy đủ **Lịch sử gia hạn** và **Nhật ký kiểm toán (`StayOperationAuditLog`)**.

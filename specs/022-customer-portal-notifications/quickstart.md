# Quickstart & Validation Guide: Hệ Thống Thông Báo Cho Trang Khách Hàng (RM-022)

**Feature**: `022-customer-portal-notifications`  
**Date**: 2026-12-08  
**References**: [spec.md](./spec.md) · [data-model.md](./data-model.md) · [customer-notifications-api.md](./contracts/customer-notifications-api.md)

---

## 1. Prerequisites & Database Setup

1. Áp dụng EF Core Migration tạo bảng `AppCustomerNotifications` và các index (`IX_AppCustomerNotifications_User_Read_Created`, `IX_AppCustomerNotifications_User_Cat_Created`, `UX_AppCustomerNotifications_User_DedupKey`):
   ```powershell
   dotnet ef migrations add Add_Customer_Notifications --project src/BookingHotel.EntityFrameworkCore --startup-project src/BookingHotel.DbMigrator
   dotnet run --project src/BookingHotel.DbMigrator
   ```
2. Build Backend & chạy Domain Unit Tests:
   ```powershell
   dotnet test test/BookingHotel.Domain.Tests/BookingHotel.Domain.Tests.csproj
   dotnet build src/BookingHotel.HttpApi.Host/BookingHotel.HttpApi.Host.csproj
   ```
3. Kiểm tra biên dịch Angular TypeScript (Strict mode):
   ```powershell
   Set-Location angular
   npx ngc -p tsconfig.app.json --noEmit
   ```

---

## 2. End-to-End Validation Scenarios

### Scenario 1 — Hiển thị Chuông theo Vai trò (FR-001)
- **Khách vãng lai**: Mở `/` → Không có chuông thông báo trên thanh điều hướng.
- **Tài khoản `Customer`**: Đăng nhập → Chuông Thông báo Khách hàng hiển thị kèm huy hiệu đỏ `#990000` (ẩn số nếu `0`, hiển thị `99+` nếu `> 99`).
- **Tài khoản `Receptionist`**: Đăng nhập và mở `/` → Ẩn chuông khách hàng; hiển thị Chuông Cảnh báo Lưu trú Quầy Lễ tân (`RM-020`).
- **Tài khoản `HotelManager` / `TenantAdmin` / `SystemAdmin`**: Mở `/` → Ẩn chuông thông báo khách hàng.

### Scenario 2 — Vòng đời Đặt phòng, Thanh toán & Lưu trú (FR-003, FR-004, FR-007)
1. Đăng nhập tài khoản `Customer` → Tạo đơn gói `Thanh toán trước` (`PendingPayment`) → Kiểm tra chuông cập nhật ngay lập tức (+1 thông báo `#102`).
2. Thanh toán trực tuyến thành công → Kiểm tra xuất hiện thông báo `#201` (`OnlinePaymentSucceeded`).
3. Đăng nhập `Receptionist` thực hiện Check-in, Gia hạn lưu trú (`RM-017`), Đặt thêm phòng (`RM-021`) và Duyệt Late Check-out (`RM-020`) → Quay lại tài khoản `Customer` kiểm tra đủ thông báo `#301/#302`, `#304`, `#305/#306`, `#307` với đúng mã đơn, ngày mới và công nợ; **0** ghi chú nội bộ hay tên nhân viên bị lộ.
4. Bấm vào thông báo Gia hạn → Xác nhận thông báo chuyển `Đã đọc`, số đếm giảm 1 và trình duyệt điều hướng tới `/my-bookings?bookingId=...` tự động mở modal chi tiết đúng đơn đó.

### Scenario 3 — Nhắc lịch Chủ động & Chống Trùng Lặp (FR-005, BR-003)
- Chuẩn bị đơn `PendingPayment` còn `≤ 30p`, đơn `Confirmed` sắp Check-in `≤ 24h`, đơn `CheckedIn` sắp Check-out `≤ 2h` theo `Hotel.TimeZoneId`.
- Gọi `GET /api/app/customer-notifications/unread-count` nhiều lần liên tiếp → Xác nhận mỗi mốc chỉ sinh đúng **01** thông báo (`#401`, `#402`, `#403`), không có bản sao trùng lặp.

### Scenario 4 — Trung tâm Thông báo, Chuyển đổi Song ngữ & Bảo mật Chống IDOR (FR-006, FR-009, FR-010)
- Mở `/notifications` → Kiểm tra lọc `Chưa đọc`, lọc theo nhóm (`Đặt phòng` / `Thanh toán` / `Lưu trú & Nhắc lịch`), phân trang và nút **Đánh dấu tất cả đã đọc** (số đếm về `0`, không có nút xóa).
- Đổi ngôn ngữ trên thanh điều hướng từ Tiếng Việt sang Tiếng Anh → Xác nhận toàn bộ tiêu đề và nội dung thông báo cũ & mới lập tức đổi sang Tiếng Anh chính xác.
- Dùng token của `Customer B` gọi `POST /api/app/customer-notifications/{idCuaCustomerA}/read` → Xác nhận nhận `403 Forbidden`.

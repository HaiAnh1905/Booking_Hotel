# Quickstart & Validation Guide — RM-020 (Early Check-out, Late Check-out & Proactive Stay Alerts)

**Feature:** `020-early-late-checkout-management`  
**References:** [spec.md](./spec.md) · [data-model.md](./data-model.md) · [contracts/early-late-checkout-api.yaml](./contracts/early-late-checkout-api.yaml)

---

## 1. Prerequisites & Setup Commands

1. **Apply EF Core Migration & Backfill** (từ thư mục `d:\DFT\Booking_Hotel\BookingHotel`):
   ```powershell
   dotnet build BookingHotel.slnx
   dotnet run --project src\BookingHotel.DbMigrator\BookingHotel.DbMigrator.csproj
   ```
   - **Expected outcome:** Migration `Add_Early_Late_CheckOut_Policy_And_Booking_Fields` áp dụng thành công; toàn bộ bản ghi `AppHotels` hiện hữu có `CheckOutGraceMinutes = 15`, `CheckOutAlertLeadMinutes = 60`, `AllowLateCheckOut = true`, `LatestAllowedCheckOutTime = 21:00`, `LateCheckOutTiersJson` (3 bậc `30% / 50% / 100%`).

2. **Run Domain Unit Tests**:
   ```powershell
   dotnet test test\BookingHotel.Domain.Tests\BookingHotel.Domain.Tests.csproj --filter "FullyQualifiedName~CheckOutPolicyDomainServiceTests"
   ```
   - **Expected outcome:** 100% PASS cho toàn bộ kiểm thử ranh giới ân hạn, Early Check-out (Flexible vs Non-Refundable, trả trong cùng ngày nhận phòng, hoàn tiền vượt), Late Check-out (nhiều bậc, chênh lệch tăng thêm, quá hạn nhiều ngày Q3, hủy trước giờ chuẩn) và kiểm tra xung đột phòng kế tiếp + `TurnoverBufferMinutes`.

3. **Type-Check Angular Frontend**:
   ```powershell
   Set-Location d:\DFT\Booking_Hotel\BookingHotel\angular
   npx ngc -p tsconfig.app.json --noEmit
   ```
   - **Expected outcome:** `0 Errors`.

4. **Start Backend & Verify Swagger Endpoints**:
   - Khởi động `BookingHotel.HttpApi.Host` và kiểm tra `/health-status` (`200 OK`) và `/swagger/v1/swagger.json` có đầy đủ 8 endpoints định nghĩa trong [early-late-checkout-api.yaml](./contracts/early-late-checkout-api.yaml).

---

## 2. End-to-End Validation Scenarios

### Scenario 1 — Hotel Manager Configures Check-out Policy
1. Đăng nhập tài khoản **Hotel Manager**, mở `/manager/hotel-profile`.
2. Mở mục **Chính sách Trả phòng (Early & Late Check-out)**, cập nhật `Ân hạn = 15 phút`, `Ngưỡng cảnh báo = 60 phút`, bật Late Check-out với 3 bậc (`12:00–15:00: 30%`, `15:00–18:00: 50%`, `18:00–21:00: 100%`) và chọn phạt Early Check-out gói Linh hoạt = `0%` → bấm **Lưu**.
3. Thử nhập 2 bậc giờ chồng lấn (`12:00–16:00` và `15:00–18:00`) → xác nhận Backend từ chối với thông báo lỗi rõ ràng.
4. Thử gọi `PUT /api/app/manager/hotel-profile/checkout-policy?hotelId={hotelId}` bằng token **Receptionist** → xác nhận trả `403 Forbidden`.

### Scenario 2 — Early Check-out, Immediate Inventory Release & Manual Refund Tracking (Q1)
1. Chọn một đơn `CheckedIn` 3 đêm (`Hôm qua → +2 ngày`), gói Linh hoạt, đã thanh toán đủ (`Paid`).
2. Mở **Trả phòng (Check-out)** → xác nhận Preview tự nhận diện chế độ **Early Check-out**, hiển thị `Số đêm đã ở = 1`, `Số đêm giải phóng = 2`, `Số tiền cần hoàn = 2 đêm` và `Trạng thái dự kiến: Chờ hoàn tiền`.
3. Xác nhận hoàn tất → kiểm tra:
   - Đơn chuyển `Completed`, phòng chuyển `Dirty`, Lịch phân bổ phòng (`RM-018`) rút ngắn ngay về hôm nay, tìm kiếm phòng trên Cổng Khách hàng thấy các đêm còn lại đã mở bán lại.
   - Trên chi tiết đơn hiển thị huy hiệu **Chờ hoàn tiền** kèm nút **Xác nhận đã hoàn tiền**.
4. Bấm **Xác nhận đã hoàn tiền** (chọn phương thức hoàn & ghi chú) → xác nhận trạng thái chuyển **Đã hoàn tiền**, ghi `StayOperationAuditLog (EarlyCheckOutRefundConfirmed)` và không sửa `PaymentTransaction` cũ.

### Scenario 3 — Late Check-out Registration & Inline Next-Booking Conflict Resolution (Q2)
1. Trên phòng `201`, bố trí đơn A (`CheckedIn`, trả phòng hôm nay `12:00`) và đơn B (`Confirmed`, nhận phòng `201` hôm nay `14:00`), còn phòng `202` cùng hạng trống.
2. Mở **Đăng ký Trả phòng muộn** cho đơn A với mốc `15:00` → xác nhận Preview báo **Xung đột với đơn B (`14:00`)** và gợi ý phòng trống `202`.
3. Chọn `202` ngay trong modal và bấm **Chuyển phòng cho đơn kế tiếp** → xác nhận đơn B chuyển sang `202`, Preview tự làm mới hết xung đột và mở khóa nút **Duyệt Trả phòng muộn**.
4. Tick khách đồng ý phụ thu `30%` và bấm **Duyệt** → xác nhận `TotalAmount` & `OutstandingAmount` tăng đúng `30%` (0 `PaymentTransaction` mới), thanh đơn A trên Timeline kéo dài đến `15:00`.
5. Kiểm tra `/my-bookings` bằng tài khoản Khách hàng → hiển thị rõ mốc `15:00`, dòng `Phụ thu trả phòng muộn`, công nợ mới và không lộ thông tin nội bộ.

### Scenario 4 — Proactive Stay Alert Bell on Receptionist Topbar (Q4 & Q5)
1. Đăng nhập tài khoản **Receptionist** → kiểm tra biểu tượng **Chuông thông báo** trên thanh Topbar hiển thị badge số đếm cảnh báo thực từ CSDL.
2. Mở danh sách chuông → xác nhận thứ tự ưu tiên: **Quá giờ trả phòng có đơn kế tiếp (Đỏ/Critical)** → **Quá giờ trả phòng (High)** → **Sắp hết giờ trả phòng (Warning)** → **Nguy cơ No-Show (Info)**; không có nút ẩn thủ công.
3. Bấm nút tác vụ nhanh **Trả phòng** hoặc **Đăng ký trả muộn** từ một dòng cảnh báo → xác nhận điều hướng thẳng đúng đơn và sau khi hoàn tất thao tác, cảnh báo tự biến mất khỏi chuông.

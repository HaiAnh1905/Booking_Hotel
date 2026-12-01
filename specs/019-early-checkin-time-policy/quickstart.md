# Hướng dẫn Kiểm chứng (Quickstart & Validation Guide): Early Check-in & Giờ Nhận Phòng Tiêu Chuẩn (RM-019)

**Feature Branch:** `019-early-checkin-time-policy`  
**Ngày tạo:** 2026-11-30  
**Tài liệu liên quan:** [spec.md](./spec.md) · [data-model.md](./data-model.md) · [contracts/early-checkin-api.yaml](./contracts/early-checkin-api.yaml) · [plan.md](./plan.md)

---

## 1. Điều kiện tiên quyết (Prerequisites)

- SQL Server đang chạy và kết nối được bằng chuỗi kết nối trong `src/BookingHotel.DbMigrator/appsettings.json` và `src/BookingHotel.HttpApi.Host/appsettings.json`.
- Có sẵn dữ liệu cơ sở khách sạn (ví dụ *Red Sun Airport Saigon Hotel* với múi giờ `Asia/Ho_Chi_Minh`, `StandardCheckInTime = 14:00`) và 3 tài khoản kiểm thử:
  - **Hotel Manager** (có `Hotels.Default`, `Bookings.CheckIn`, `Bookings.ApproveException`)
  - **Receptionist** (có `Bookings.Default`, `Bookings.CheckIn`; KHÔNG có `Hotels.Default` và KHÔNG có `Bookings.ApproveException`)
  - **Customer** (chủ sở hữu đơn đặt phòng trên `/my-bookings`)

---

## 2. Lệnh Build, Migration & Kiểm thử Tự động

Thực thi từ thư mục `BookingHotel/`:

```powershell
# 1. Build giải pháp Backend & kiểm tra không lỗi/cảnh báo
dotnet build BookingHotel.slnx --no-restore -m:1 -nr:false

# 2. Áp dụng EF Core Migration (thêm cột chính sách Hotel & metadata Booking + backfill mặc định 2 bậc)
dotnet run --project src/BookingHotel.DbMigrator/BookingHotel.DbMigrator.csproj --no-build

# 3. Chạy toàn bộ unit test tầng Domain (gồm EarlyCheckInDomainServiceTests)
dotnet test test/BookingHotel.Domain.Tests/BookingHotel.Domain.Tests.csproj --no-build

# 4. Kiểm tra kiểu TypeScript & Template Angular (0 lỗi biên dịch)
cd angular
npx ngc -p tsconfig.app.json --noEmit
```

**Kết quả kỳ vọng:**
- `dotnet build`: `0 Warning(s), 0 Error(s)`.
- `DbMigrator`: Hoàn tất không lỗi; các khách sạn hiện hữu trong `AppHotels` tự động có `AllowEarlyCheckIn = 1`, `EarliestAllowedCheckInTime = 06:00:00`, và `EarlyCheckInTiersJson` chứa 2 bậc mặc định (`06:00–10:00`: 50%, `10:00–StandardCheckInTime`: 25%).
- `BookingHotel.Domain.Tests`: 100% test PASS (bao phủ ranh giới giờ `== StandardCheckInTime`, ngày thứ 2 kỳ lưu trú, chặn trước `EarliestAllowedCheckInTime`, tắt chính sách, nhiều bậc phí, làm tròn 1.000 VNĐ, đa phòng `RoomsCount > 1`, fallback `EC-06`, phòng sạch sau Early Check-out `BR-004`, validation phủ kín bậc `FR-004`).
- `ngc --noEmit`: `0` lỗi; không có thẻ `<select>` gốc mới nào trong `angular/src/app/`.

---

## 3. Kịch bản Kiểm chứng Đầu-Cuối (End-to-End Validation Scenarios)

### Kịch bản 1 — Cấu hình Chính sách Nhiều bậc & Kiểm soát Quyền (US3, FR-003, FR-004, SC-004)
1. Đăng nhập **Hotel Manager**, mở `/manager/hotel-profile`.
2. Kiểm tra phần **Chính sách Nhận phòng sớm (Early Check-in)** đã nạp sẵn dữ liệu mặc định sau migration (`AllowEarlyCheckIn = Bật`, giờ sớm nhất `06:00`, bậc `06:00–10:00` 50% và `10:00–14:00` 25%).
3. Thử nhập cấu hình sai (ví dụ `EarliestAllowedCheckInTime = 15:00 >= StandardCheckInTime`, hoặc tạo bậc `110%`, hoặc bỏ trống khoảng giờ) → bấm Lưu → **Kỳ vọng:** Backend trả `400` với thông báo song ngữ rõ ràng, không lưu dữ liệu sai.
4. Sửa sang biểu phí hợp lệ (ví dụ `06:00–10:00`: 50% đêm đầu; `10:00–14:00`: cố định `200.000 ₫/phòng`) → bấm Lưu → tải lại trang → **Kỳ vọng:** Lưu thành công và dữ liệu giữ nguyên đúng 100%.
5. Dùng token **Receptionist** gọi trực tiếp `PUT /api/app/manager/hotel-profile` → **Kỳ vọng:** Hệ thống trả `403 Forbidden`.

### Kịch bản 2 — Nhận diện Standard vs Early Check-in & Chặn cứng ngoài khung (US1, EC-01, EC-02, EC-03)
1. Đăng nhập **Receptionist**, chuẩn bị 1 Booking `Confirmed` có `CheckInDate = hôm nay` (theo múi giờ khách sạn).
2. Khi giờ khách sạn **từ `StandardCheckInTime` trở đi** (hoặc Booking có `CheckInDate = hôm qua`, `CheckOutDate = ngày mai`): mở modal Check-in tại `/frontdesk/check-in-out` → **Kỳ vọng:** Preview hiển thị chế độ **Check-in tiêu chuẩn**, phụ thu `0 ₫`, không yêu cầu xác nhận phụ thu.
3. Khi giờ khách sạn **trước `StandardCheckInTime`** và **trong khung `[EarliestAllowedCheckInTime, StandardCheckInTime)`**: mở modal Check-in → **Kỳ vọng:** Preview tự động hiển thị huy hiệu **Nhận phòng sớm**, số phút sớm, bậc phí khớp, phụ thu dự kiến theo `RoomsCount`, tổng tiền & công nợ mới.
4. Khi Hotel Manager tạm cấu hình `EarliestAllowedCheckInTime` lớn hơn giờ hiện tại (hoặc tắt `AllowEarlyCheckIn = false`): mở lại Preview → **Kỳ vọng:** `CanProceed = false`, hiển thị cảnh báo chặn tuyệt đối kèm mốc giờ được phép, nút Xác nhận bị vô hiệu hóa (gọi thẳng API `POST /check-in` cũng bị Backend chặn cứng).

### Kịch bản 3 — Kiểm tra Phòng sạch, Nhận ngay sau Early Check-out & Đa phòng (US2, BR-004, EC-04, SC-003, SC-005)
1. Với Booking có `RoomsCount = 2` (đã thanh toán đủ `Paid`), giả lập 1 phòng gán sẵn đang `Dirty` hoặc đang có Booking khác `CheckedIn`: mở Preview → **Kỳ vọng:** phòng đó hiển thị trạng thái không sẵn sàng kèm lý do cụ thể (`RoomNotClean` hoặc `SameDayBookingConflict` + mã Booking xung đột), đồng thời liệt kê các phòng sạch cùng hạng để chọn thay thế.
2. Cho Booking trước trên một phòng khác thực hiện Check-out sớm thực tế và đảm bảo phòng ở trạng thái `Clean`/`Inspected` → tải lại Preview → **Kỳ vọng:** phòng đó lập tức đủ điều kiện nhận sớm (`IsEligibleForCheckIn = true`) mà không bị chặn bởi phần thời gian còn lại của `TurnoverBufferMinutes`.
3. Chọn đủ 2 phòng sạch, không tick đồng ý phụ thu → thử Xác nhận → **Kỳ vọng:** bị chặn (`BookingHotel:EarlyCheckInGuestAgreementRequired`).
4. Tick xác nhận khách đồng ý phụ thu → hoàn tất Early Check-in → **Kỳ vọng:**
   - `IsEarlyCheckIn = true`, `EarlyCheckInFee = FeePerRoom × 2`.
   - `TotalAmount` tăng đúng `EarlyCheckInFee`, `PaymentStatus` tự chuyển từ `Paid` sang `PartiallyPaid`, `OutstandingAmount = EarlyCheckInFee`.
   - Số lượng `PaymentTransaction` của Booking **không tăng** (`0` giao dịch tự tạo).
   - Cả 2 phòng chuyển sang `Occupied`.
   - Mở `/frontdesk/room-timeline` → đầu trái thanh Booking bắt đầu đúng giờ nhận phòng sớm thực tế (`PlannedCheckInDateTime = hotelNow`).

### Kịch bản 4 — Bảo vệ chống lệch phụ thu giữa Preview và Confirm (US2 Scenario 4, BR-009, EC-07)
1. **Receptionist** mở modal Check-in, thấy phụ thu Preview = `200.000 ₫`.
2. Trên tab khác, **Hotel Manager** đổi mức phí khung giờ hiện tại sang `300.000 ₫` và Lưu.
3. **Receptionist** quay lại nhấn Xác nhận (không tải lại trang) → **Kỳ vọng:** Backend từ chối với mã lỗi `BookingHotel:EarlyCheckInFeeChanged`, giao diện hiển thị cảnh báo và tự động làm mới Preview sang mức `300.000 ₫`.

### Kịch bản 5 — Miễn Phụ Thu Ngoại Lệ Hybrid & RBAC (US4, FR-010, SC-004)
1. **Luồng Phiếu duyệt (Receptionist → Manager):**
   - **Receptionist** mở Preview Early Check-in có phí → không thấy tùy chọn miễn trực tiếp → bấm **"Gửi phiếu xin miễn phí"**, nhập lý do `>= 5` ký tự → gửi thành công (`OperationalApprovalTicket` loại `EarlyCheckIn`, gắn `BookingId`).
   - **Hotel Manager** vào `/manager/approvals` → duyệt (`Approve`) phiếu vừa gửi.
   - **Receptionist** bấm làm mới Preview → thấy huy hiệu **Đã duyệt miễn phụ thu** (kèm tên Quản lý duyệt), `EffectiveEarlyCheckInFee = 0 ₫` → hoàn tất Early Check-in miễn phí → kiểm tra Booking lưu `EarlyCheckInWaived = true`, `EarlyCheckInFee = 0`, `EarlyCheckInOriginalFee > 0`, `EarlyCheckInApprovalTicketId != null`, `StayOperationAuditLog` ghi loại `EarlyCheckInFeeWaived`.
2. **Luồng Miễn trực tiếp (Hotel Manager):**
   - **Hotel Manager** mở Preview của đơn khác → bật **Miễn phụ thu nhận phòng sớm**, nhập lý do `"Khách hàng VIP thân thiết"` → xác nhận → `EarlyCheckInFee = 0`, `TotalAmount` không đổi, lưu Audit Log đầy đủ.
3. **Chặn vượt quyền (`403 Forbidden`):**
   - Dùng token **Receptionist** gửi trực tiếp `POST /api/app/frontdesk/reservations/{id}/check-in` kèm `waiveEarlyCheckInFee: true` cho đơn chưa có phiếu `Approved` → **Kỳ vọng:** Backend trả `403 Forbidden`.

### Kịch bản 6 — Minh bạch Xuyên suốt 3 Cổng & Song ngữ VI/EN (US5, FR-017, FR-018)
1. Kiểm tra chi tiết đơn Early Check-in có phí và đơn miễn phí trên:
   - `/frontdesk/reservations` (chi tiết đơn + Nhật ký kiểm toán)
   - `/manager/bookings` (chi tiết đơn + Nhật ký kiểm toán)
   - `/frontdesk/room-timeline` (vị trí thanh lưu trú + chỉ báo nhận sớm)
   - `/my-bookings` (đăng nhập bằng tài khoản **Customer**) → **Kỳ vọng:** Hiển thị huy hiệu nhận phòng sớm, dòng **Phụ thu nhận phòng sớm**, tổng tiền & công nợ cập nhật (có nút thanh toán phần còn thiếu nếu `OutstandingAmount > 0`), và **tuyệt đối không** hiển thị `EarlyCheckInWaivedReason`, tên nhân viên duyệt hay mã phiếu nội bộ.
2. Chuyển đổi ngôn ngữ **Tiếng Việt ↔ Tiếng Anh** trên toàn bộ màn hình vừa kiểm thử → **Kỳ vọng:** 100% nhãn, nút, thông báo lỗi và loại hành động kiểm toán dịch đầy đủ, `0` fixed text.

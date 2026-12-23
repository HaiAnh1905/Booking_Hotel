# Hướng Dẫn Kiểm Chứng Nhanh (Quickstart Validation): RM-041

**Feature:** `041-customer-platform-deals-wallet`  
**Spec:** [spec.md](./spec.md) | **Data Model:** [data-model.md](./data-model.md) | **API Contract:** [customer-platform-deals-api.md](./contracts/customer-platform-deals-api.md)

---

## 1. Build, Migration & Đồng Bộ Song Ngữ

1. Build `BookingHotel.DbMigrator` và áp dụng EF Core Migration `Add_Customer_Claimed_Promotions_And_Booking_Platform_Fields`:
   ```powershell
   Set-Location "d:\DFT\Booking_Hotel\BookingHotel"
   dotnet build src\BookingHotel.DbMigrator\BookingHotel.DbMigrator.csproj -m:1 -nr:false
   Set-Location "d:\DFT\Booking_Hotel\BookingHotel\src\BookingHotel.DbMigrator"
   dotnet run --no-build
   ```
2. Đồng bộ i18n và kiểm tra biên dịch Angular:
   ```powershell
   Set-Location "d:\DFT\Booking_Hotel\BookingHotel\angular"
   npm run sync:i18n
   npx ngc -p tsconfig.app.json --noEmit
   ```

---

## 2. Chạy Kiểm Thử Tự Động Backend

```powershell
Set-Location "d:\DFT\Booking_Hotel\BookingHotel"
dotnet test test\BookingHotel.EntityFrameworkCore.Tests\BookingHotel.EntityFrameworkCore.Tests.csproj --filter "FullyQualifiedName~CustomerPlatformPromotionTests|FullyQualifiedName~CustomerBookingPromotionTests|FullyQualifiedName~SystemPromotionAppServiceTests"
```

**Kết quả kỳ vọng:** Toàn bộ kịch bản **PASS 100%**:
- Claim ưu đãi nền tảng idempotent (không nhận trùng, không trừ `UsedCount` khi nhận `Q3: A`, từ chối ưu đãi tạm ngưng/hết hạn/hết lượt, chặn tài khoản nhân sự).
- Ví ưu đãi của tôi Zero IDOR, phân nhóm đúng *Có thể dùng / Đã sử dụng / Hết hạn hoặc Hết lượt*.
- Bắt buộc nhận trước vào Ví (`Q1: B`): gọi preview/create với mã nền tảng chưa nhận → `BookingHotel:PlatformPromotionNotClaimed`.
- Phép tính cộng dồn nối tiếp khớp đúng ví dụ chuẩn (`Q2: Custom`): `2.000.000 ₫` → Hotel `20%` (`-400.000 ₫`, còn `1.600.000 ₫`) → Platform `10%` (`-160.000 ₫`, `MinOrderAmount = 2.000.000 ₫` vẫn đạt vì so giá gốc) → `Final = 1.440.000 ₫`, lưu tách riêng `DiscountAmount = 400.000` và `PlatformDiscountAmount = 160.000`.
- Ngưỡng thanh toán tối thiểu `< 10.000 ₫` khi cộng dồn → bị chặn bằng `BookingHotel:PromotionStackFinalAmountBelowMinimum` (không tự cắt voucher).
- Hoàn lượt `PlatformPromotion.UsedCount` khi khách hủy, quản lý hủy/từ chối, lễ tân hủy hoặc quá hạn `PendingPayment`; Idempotency không tăng lượt 2 lần.

---

## 3. Kiểm Chứng Thủ Công E2E Trên Trình Duyệt

1. Đăng nhập Admin System (`/admin/promotions`), đảm bảo có ít nhất 1 ưu đãi nền tảng đang diễn ra (ví dụ `BH10`, giảm 10%).
2. Mở Trang chủ `/` → thấy khối **Ưu đãi Toàn Nền tảng** với mã `BH10` thật → đăng nhập Khách hàng và bấm **Nhận ưu đãi** → nút chuyển **Đã nhận**.
3. Mở `/deals` (từ Header **Ưu đãi** hoặc menu **Ví ưu đãi của tôi**) → thấy `BH10` trong tab *Ưu đãi của tôi* trạng thái *Có thể dùng*.
4. Chọn phòng sang `/booking`:
   - Thấy `BH10` xuất hiện trong khu vực **Ưu đãi Nền tảng**; chọn cả mã Khách sạn và `BH10` → bảng tóm tắt tính nối tiếp đúng 4 bước và hiển thị tách 2 dòng giảm giá.
   - Bấm **Xác nhận đặt phòng** → mở `/booking/confirmation/:id` và `/my-bookings` xác nhận hiển thị tách bạch cả 2 khoản giảm giá.
5. Chuyển ngôn ngữ **VI ↔ EN** → xác nhận 0 khóa i18n thô.

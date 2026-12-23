# Hướng Dẫn Kiểm Chứng Nhanh (Quickstart Validation): RM-040

**Feature:** `040-platform-promotion-management`  
**Spec:** [spec.md](./spec.md) | **Data Model:** [data-model.md](./data-model.md) | **API Contract:** [system-promotions-api.md](./contracts/system-promotions-api.md)

---

## 1. Điều Kiện Tiên Quyết & Áp Dụng Migration

1. Build Backend và áp dụng EF Core Migration `Add_Platform_Promotions_Table` (đồng thời seed quyền `BookingHotel.PlatformPromotions.*` cho vai trò Host `SystemAdmin` / `admin`):
   ```powershell
   Set-Location "d:\DFT\Booking_Hotel\BookingHotel"
   dotnet build src\BookingHotel.DbMigrator\BookingHotel.DbMigrator.csproj
   Set-Location "d:\DFT\Booking_Hotel\BookingHotel\src\BookingHotel.DbMigrator"
   dotnet run --no-build
   ```
2. Đồng bộ khóa i18n song ngữ VI/EN và kiểm tra biên dịch Angular:
   ```powershell
   Set-Location "d:\DFT\Booking_Hotel\BookingHotel\angular"
   npm run sync:i18n
   npx ngc -p tsconfig.app.json --noEmit
   ```

---

## 2. Chạy Kiểm Thử Tự Động Backend

Chạy bộ Integration Tests cho `SystemPromotionAppServiceTests`:
```powershell
Set-Location "d:\DFT\Booking_Hotel\BookingHotel"
dotnet test test\BookingHotel.EntityFrameworkCore.Tests\BookingHotel.EntityFrameworkCore.Tests.csproj --filter "FullyQualifiedName~SystemPromotionAppServiceTests"
```

**Kết quả kỳ vọng:** Toàn bộ các kịch bản sau **PASS 100%**:
- CRUD đầy đủ (Tạo, Xem danh sách + KPI, Sửa, Bật/Tắt nhanh, Xóa mềm khi `UsedCount == 0`).
- Chuẩn hóa mã & chặn trùng mã trong nhóm Ưu đãi Nền tảng; tái sử dụng mã sau xóa mềm thành công.
- Tách bạch hoàn toàn với bảng `AppPromotions` của khách sạn (tạo cùng mã với một khuyến mãi cơ sở không gây xung đột — `Q3: B`).
- Khóa sửa `Code`/`DiscountType`, chặn giảm `MaxUsageCount < UsedCount` và chặn Xóa khi `UsedCount > 0`.
- Chặn truy cập trái phép từ ngữ cảnh Tenant (`CurrentTenant.Id != null` → `BookingHotel:HostOnlyAccess`) hoặc tài khoản không có quyền Host (`Customer` / `HotelManager` / `Receptionist`).

---

## 3. Kiểm Chứng Thủ Công E2E Trên Trình Duyệt

1. Đăng nhập tài khoản **Admin System (Host)** → điều hướng sang mục **Ưu đãi Nền tảng** (`/admin/promotions`) trên Sidebar đen `#000000`.
2. Kiểm tra 4 thẻ KPI thật, bộ lọc (từ khóa, trạng thái, loại giảm giá) và giao diện **Platform Dark Control** (`#000000` / `#00FFFF` / `#7C3AED`).
3. Bấm **Tạo ưu đãi nền tảng**:
   - Thử nút **Sinh mã nhanh**, nhập tên, giảm `20%` (tối đa `500.000 ₫`), chọn ngày bắt đầu/kết thúc bằng `<bh-date-input>`, lưu → kiểm tra ưu đãi xuất hiện ngay cùng nhãn **Toàn nền tảng** và KPI tăng chính xác.
   - Thử tạo trùng mã → thấy thông báo lỗi song ngữ qua `BhToastrService`.
4. Bấm **Sửa** → đổi tên/mức giảm/ngày kết thúc → lưu và tải lại trang xác nhận dữ liệu bền vững.
5. Bấm **Tạm ngưng** / **Kích hoạt** → badge trạng thái và KPI cập nhật tức thì.
6. Bấm **Xóa** trên ưu đãi `UsedCount = 0` → xác nhận trong `<bh-modal>` → bản ghi biến mất và tạo lại cùng mã thành công.
7. Chuyển đổi ngôn ngữ **VI ↔ EN** trên Topbar → xác nhận 0 khóa i18n thô.
8. Đăng nhập bằng tài khoản **Tenant Admin / Hotel Manager / Customer** và gõ trực tiếp `/admin/promotions` → xác nhận bị chặn và chuyển hướng về portal tương ứng.

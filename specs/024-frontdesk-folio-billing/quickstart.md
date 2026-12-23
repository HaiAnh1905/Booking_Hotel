# Quickstart & Validation Guide: Quản Lý Folio, Phụ Thu Dịch Vụ & Hóa Đơn Lễ Tân (RM-024)

**Feature**: `024-frontdesk-folio-billing`  
**Date**: 2026-12-08  
**References**: [spec.md](./spec.md) · [data-model.md](./data-model.md) · [folio-billing-api.md](./contracts/folio-billing-api.md)

---

## 1. Prerequisites & Database Setup

1. Tạo và áp dụng EF Core Migration `Add_Frontdesk_Folios_And_Extra_Services`:
   ```powershell
   dotnet ef migrations add Add_Frontdesk_Folios_And_Extra_Services --project src/BookingHotel.EntityFrameworkCore --startup-project src/BookingHotel.DbMigrator
   Set-Location src/BookingHotel.DbMigrator; dotnet run
   ```
2. Build Backend, chạy Domain Unit Tests & Angular Type-Check:
   ```powershell
   dotnet test test/BookingHotel.Domain.Tests/BookingHotel.Domain.Tests.csproj
   dotnet build src/BookingHotel.HttpApi.Host/BookingHotel.HttpApi.Host.csproj
   Set-Location angular; npx ngc -p tsconfig.app.json --noEmit
   ```

---

## 2. End-to-End Validation Scenarios

### Scenario 1 — Cấu hình Dịch vụ Gia tăng bên Manager (`/manager/services`)
- Đăng nhập `HotelManager` → mở `/manager/services` → tạo 2 dịch vụ (`Nước suối Minibar` `25.000 ₫`, `Giặt là nhanh` `80.000 ₫`).
- Xác nhận Receptionist gọi `POST /api/app/manager/extra-services` nhận `403 Forbidden`.

### Scenario 2 — Ghi phụ thu dịch vụ & Đồng bộ công nợ (`/frontdesk/folios`)
- Đăng nhập `Receptionist` → mở `/frontdesk/folios` (không bị redirect về Dashboard) → mở Folio của 1 đơn `CheckedIn` → thêm `2` Nước suối + `1` Giặt là → kiểm tra tổng cộng tăng `130.000 ₫`, `Booking.TotalAmount` và `BalanceDue` khớp 100%, không tự tạo `PaymentTransaction`.

### Scenario 3 — Phê duyệt Hủy dòng gắn `FolioId`
- Lễ tân gửi **Yêu cầu hủy dòng** `80.000 ₫` → kiểm tra tạo phiếu `OperationalApprovalTicket (FolioLineItemVoid = 7)` có `FolioId` trên `/manager/approvals`.
- `HotelManager` bấm Duyệt → dòng dịch vụ chuyển `IsVoided = true`, công nợ giảm `80.000 ₫` tức thời.

### Scenario 4 — Quyết toán, In Hóa đơn, `/my-bookings` & Báo cáo Thật
- Lễ tân bấm **Thu tiền** thu đủ `BalanceDue` → bấm **In hóa đơn** → kiểm tra bản in hiển thị chuẩn thương hiệu `Booking Hotel`, ẩn dòng đã `Void` và ghi chú nội bộ, đúng chuẩn ngày VI (`DD/MM/YYYY`) / EN (`MM/DD/YYYY`).
- Đăng nhập `Customer` mở `/my-bookings` → thấy phụ thu dịch vụ công khai khớp 100%.
- Đăng nhập `HotelManager` mở `/manager/reports` → doanh thu dịch vụ phản ánh chính xác tổng `FolioLineItem(ServiceCharge)` thực tế (không còn ước tính 12%).

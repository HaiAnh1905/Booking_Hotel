# Quickstart & Validation Guide: Hệ Thống Thông Báo Khách Hàng Qua Email (RM-023)

**Feature**: `023-customer-email-notifications`  
**Date**: 2026-12-08  
**References**: [spec.md](./spec.md) · [data-model.md](./data-model.md) · [customer-email-logs-api.md](./contracts/customer-email-logs-api.md)

---

## 1. Prerequisites & Database Setup

1. Tạo và áp dụng EF Core Migration `Add_Customer_Email_Logs`:
   ```powershell
   dotnet ef migrations add Add_Customer_Email_Logs --project src/BookingHotel.EntityFrameworkCore --startup-project src/BookingHotel.DbMigrator
   Set-Location src/BookingHotel.DbMigrator; dotnet run
   ```
2. Chạy Domain Unit Tests & Build Backend:
   ```powershell
   dotnet test test/BookingHotel.Domain.Tests/BookingHotel.Domain.Tests.csproj
   dotnet build src/BookingHotel.HttpApi.Host/BookingHotel.HttpApi.Host.csproj
   ```

---

## 2. End-to-End Validation Scenarios

### Scenario 1 — Đặt phòng mới hợp nhất mẫu `RM-015` (không gửi trùng)
- Tạo đơn đặt phòng mới có email hợp lệ → kiểm tra bảng `AppCustomerEmailLogs` có đúng **01** bản ghi (`DeduplicationKey = email:booking-created:{bookingId}`), nội dung HTML giữ nguyên bảng giá chi tiết `RM-015` kèm nút CTA `/my-bookings?bookingId=...`.

### Scenario 2 — Lọc 22 Sự kiện Trọng yếu & Bỏ qua 2 Sự kiện Không gửi Email
- Thực hiện `OnlinePaymentFailed` (`#202`) và `CheckedInStandard` (`#301`) → có thông báo In-App `RM-022` nhưng tạo **0** bản ghi trong `AppCustomerEmailLogs`.
- Thực hiện `OnlinePaymentSucceeded` (`#201`), `StayExtended` (`#304`), `RoomAddedSameBooking` (`#305`), `LateCheckOutApproved` (`#307`), `CheckedOutCompleted` (`#309`) → mỗi sự kiện tạo đúng **01** bản ghi `AppCustomerEmailLogs` chuẩn thương hiệu `Booking Hotel`, không lộ ghi chú nội bộ.

### Scenario 3 — Cơ chế Retry, Chống Chặn & Admin API
- Tắt/sai cấu hình SMTP → tạo đơn vẫn thành công 100%, `CustomerEmailDeliveryWorker` ghi `RetryCount = 1 → 2 → 3` với lịch giãn cách `1m → 5m → 15m` rồi chuyển `Failed` kèm `LastError`.
- Gọi `GET /api/app/admin/customer-email-logs` và `POST /api/app/admin/customer-email-logs/{id}/resend` bằng tài khoản System Admin → bản ghi chuyển lại `Pending`.

### Scenario 4 — Nhắc lịch Tự động Nền (`CustomerEmailReminderWorker`)
- Chuẩn bị đơn thỏa 3 mốc nhắc lịch (`≤ 30p`, `≤ 24h`, `≤ 2h`) → chạy chu kỳ `CustomerEmailReminderWorker` 2 lần → lần 1 xếp hàng đúng 3 email nhắc lịch, lần 2 xếp `0` email trùng lặp.

# Implementation Plan: Tự Động Hóa Xử Lý No-Show, Giải Phóng Phòng & Khôi Phục Có Kiểm Soát (RM-025)

**Branch**: `025-auto-noshow-management` | **Date**: 2026-12-09 | **Spec**: [spec.md](./spec.md)  
**Input**: Feature specification from `/specs/025-auto-noshow-management/spec.md`

---

## Summary

Triển khai quy trình **No-Show tự động & thủ công toàn diện** cho nền tảng Booking Hotel:
1. **Cấu hình giờ cắt No-Show theo khách sạn (`Hotel`)**: Mở rộng `Hotel` với `AutoNoShowEnabled`, `NoShowCutoffTime`, `NoShowCutoffNextDay` (theo `Hotel.TimeZoneId`), cấu hình trực tiếp tại `/manager/hotel-profile`.
2. **Domain Service thuần nghiệp vụ (`NoShowDomainService`)**: Tính mốc giờ cắt hiệu lực (`CalculateEffectiveCutoff`), kiểm tra quyền thao tác thủ công sau `StandardCheckInTime`, cảnh báo trước giờ cắt (`IsBeforeCutoff`), tính phí phạt No-Show chuẩn theo Rate Plan snapshot trong `Booking.PricingSnapshotJson` (`IsRefundable == false` → `100% TotalAmount`; `IsRefundable == true` → `FirstNightPrice`), tính `RefundDueAmount`, và đánh giá điều kiện khôi phục (`Reinstate`).
3. **Engine thực thi dùng chung (`NoShowProcessingService`)**: Dùng chung cho cả **AutoNoShowWorker**, **Receptionist (thủ công)** và **Hotel Manager (thủ công / miễn phạt)**:
   - Khóa đồng thời theo `BookingId` (`IStayInventoryLockProvider`) chống race-condition với Check-in.
   - Chỉ xử lý khi `BookingStatus == Confirmed && ActualCheckInTime == null`.
   - Giải phóng toàn bộ `RoomAssignment` (`IsActive = false`) & tính lại `Room.OccupancyStatus` (mở bán phòng ngay).
   - Đồng bộ `Folio` (`FolioSyncService`), ghi `StayOperationAuditLog` (`ManualNoShow` / `AutoNoShow` / `NoShowReinstated`), phát thông báo In-App + Email (`BookingMarkedNoShow` qua `CustomerNotificationPublisher`).
4. **Worker chạy nền (`AutoNoShowWorker`)**: `BackgroundService` đăng ký trong `BookingHotelHttpApiHostModule`, quét mỗi 5 phút (cấu hình được qua `NoShow:CheckIntervalMinutes`) qua mọi Tenant (`IDataFilter.Disable<IMultiTenant>()`), tôn trọng cờ bảo vệ *Late Arrival Hold* (`LateArrivalHoldUntil`).
5. **Chặn Check-in đơn `NoShow` & Quy trình Khôi phục (`Reinstate`)**:
   - Chặn tuyệt đối Check-in trên đơn `BookingStatus == NoShow` tại Backend & Frontend.
   - Hỗ trợ **Late Arrival Hold** cho Lễ tân (tạm hoãn Auto No-Show).
   - Hỗ trợ **Reinstate No-Show**: kiểm tra tồn kho phòng trống thực tế cho quãng còn lại (`max(hotelToday, CheckInDate) → CheckOutDate`); Hotel Manager khôi phục trực tiếp, Receptionist gửi phiếu duyệt `ApprovalTicketType.NoShowReinstate = 9` tới `/manager/approvals` (khi duyệt, Backend kiểm tra tồn kho lần cuối dưới khóa và tự động khôi phục giữ nguyên `CheckInDate`, `CheckOutDate`, `TotalAmount` gốc, đặt lại `PenaltyAmount = 0`, `RoomAssignmentStatus = Unassigned`, mở lại `Folio`).

---

## Technical Context

- **Language / Framework**: C# / .NET 10, ABP Framework 10.7 (DDD Layered), EF Core (SQL Server), Angular 19+ (Standalone, Signals, OnPush).
- **Existing Infrastructure Reused**:
  - `IStayInventoryLockProvider` (`AcquireBookingLockAsync`, `AcquireRoomTypeLockAsync`) — chống race-condition Check-in vs Auto No-Show & Reinstate vs Booking mới.
  - `HotelTimeZoneHelper.GetHotelNow(DateTime, string?)` — chuẩn hóa thời gian địa phương theo từng khách sạn.
  - `FolioSyncService` (`RM-024`) — đồng bộ trạng thái `Folio` (`Void` khi No-Show / `Open` khi Reinstate).
  - `CustomerNotificationPublisher` (`RM-022`/`RM-023`) — tự động phát cả In-App lẫn Email Outbox cho `BookingMarkedNoShow`.
  - `OperationalApprovalTicket` & `OperationalApprovalAppService` — mở rộng thêm `ApprovalTicketType.NoShowReinstate = 9`.
  - `StayOperationAuditLog` — mở rộng `StayOperationActionType` thêm `ManualNoShow`, `AutoNoShow`, `NoShowReinstated`.
- **Testing**: `BookingHotel.Domain.Tests` (xUnit + Shouldly) cho `NoShowDomainServiceTests`, build `BookingHotel.HttpApi.Host` + Angular `ngc --noEmit`.

---

## Constitution Check (11/11 Principles)

| Principle | Status | Compliance Strategy |
| :--- | :---: | :--- |
| 1. Clean DDD Layering | PASS | `NoShowDomainService` thuần ở `Domain`, `NoShowProcessingService` & `AutoNoShowWorker` ở `Application`, Controllers ở `HttpApi`. |
| 2. Backend-Authoritative | PASS | Mọi tính toán giờ cắt, phí phạt Rate Plan, giải phóng phòng, kiểm tra tồn kho Reinstate thực hiện 100% tại Backend. |
| 3. Concurrency & Atomicity | PASS | Khóa `IStayInventoryLockProvider` theo `BookingId` (No-Show) và `HotelId + RoomTypeId` (Reinstate); UoW độc lập cho từng đơn trong Worker. |
| 4. Zero Hardcoded Text (VI/EN) | PASS | 100% khóa `NoShow:*`, `Approvals:Type:NoShowReinstate` đồng bộ đủ `vi.json`, `en.json`, `fallback-localizations.ts`. |
| 5. Zero Mock / Fake Data | PASS | Kiểm tra tồn kho thật từ `Room`, `RoomClosure`, `Booking`, `RoomAssignment`; tính phí thật từ `PricingSnapshotJson`. |
| 6. Role-Based Security & Scoping | PASS | Quyền mới `BookingHotelPermissions.Bookings.MarkNoShow` + `CheckFrontdeskHotelAccessAsync` / `CheckHotelManagerAccessAsync`. |
| 7. Role-Based UI Concepts | PASS | Manager (`/manager/hotel-profile`, `/manager/approvals`: `#00FFFF`/`#000000`), Frontdesk (`/frontdesk/reservations`: `#99FF99`/`#808080`). |
| 8. Zero Native `<select>` | PASS | Dùng `BhSearchableSelectComponent` và `BhDateInputComponent` ở mọi modal/form mới. |
| 9. Localized Dates (`DD/MM/YYYY` VI / `MM/DD/YYYY` EN) | PASS | Dùng `BhDatePipe` (`| bhDate`, `| bhDate:'datetime'`) & `BhDateInputComponent` đồng bộ toàn bộ giao diện. |
| 10. Non-blocking Notifications | PASS | `CustomerNotificationPublisher.PublishSafeAsync` (`RequiresNew` UoW) không bao giờ làm rollback thao tác No-Show. |
| 11. Auditability | PASS | Ghi đủ `StayOperationAuditLog` cho mọi thao tác Auto No-Show, Manual No-Show, Late Arrival Hold và Reinstate. |

---

## Project Structure (Files to Create / Modify)

### Backend
- `src/BookingHotel.Domain.Shared/Permissions/BookingHotelPermissions.cs` — thêm `Bookings.MarkNoShow`.
- `src/BookingHotel.Domain.Shared/Bookings/BookingEnums.cs` — thêm `ManualNoShow`, `AutoNoShow`, `NoShowReinstated` vào `StayOperationActionType`.
- `src/BookingHotel.Domain.Shared/Approvals/ApprovalEnums.cs` — thêm `NoShowReinstate = 9` vào `ApprovalTicketType`.
- `src/BookingHotel.Domain.Shared/Localization/BookingHotel/{vi,en}.json` — khóa bản địa hóa `NoShow:*`, `Approvals:Type:NoShowReinstate`.
- `src/BookingHotel.Domain/Hotels/Hotel.cs` — thêm `AutoNoShowEnabled`, `NoShowCutoffTime`, `NoShowCutoffNextDay`.
- `src/BookingHotel.Domain/Bookings/Booking.cs` — thêm `NoShowProcessedAt`, `NoShowReason`, `IsAutoNoShow`, `IsLateArrivalGuaranteed`, `LateArrivalHoldUntil`, `LateArrivalNotes`, `NoShowReinstatedAt`.
- `src/BookingHotel.Domain/Bookings/NoShowDomainService.cs` *(NEW)* — domain logic tính mốc cắt, phí phạt Rate Plan snapshot, điều kiện thủ công & khôi phục.
- `src/BookingHotel.EntityFrameworkCore/EntityFrameworkCore/BookingHotelDbContext.cs` + Migration `Add_Auto_NoShow_And_Late_Arrival`.
- `src/BookingHotel.Application.Contracts/Permissions/BookingHotelPermissionDefinitionProvider.cs` + `src/BookingHotel.Domain/Data/BookingHotelDataSeedContributor.cs` — đăng ký & cấp quyền `Bookings.MarkNoShow`.
- `src/BookingHotel.Application.Contracts/Manager/HotelProfile/HotelProfileDtos.cs` — thêm 3 trường cấu hình No-Show.
- `src/BookingHotel.Application.Contracts/Frontdesk/Dtos/FrontdeskNoShowDtos.cs` *(NEW)* — DTOs cho Preview, MarkNoShow, LateArrivalHold, ReinstatePreview, Reinstate.
- `src/BookingHotel.Application/Bookings/NoShowProcessingService.cs` *(NEW)* — Engine xử lý No-Show & Reinstate dùng chung (khóa, giải phóng phòng, tính phí, đồng bộ Folio, Audit Log, Notification).
- `src/BookingHotel.Application/Bookings/AutoNoShowWorker.cs` *(NEW)* — `BackgroundService` quét tự động định kỳ.
- `src/BookingHotel.Application/Manager/HotelProfile/ManagerHotelProfileAppService.cs` — đọc/lưu 3 trường cấu hình No-Show.
- `src/BookingHotel.Application/Manager/Bookings/ManagerBookingAppService.cs` — ủy quyền `MarkNoShowAsync` sang `NoShowProcessingService` (hỗ trợ `WaivePenalty` cho Manager + ghi Audit Log thống nhất).
- `src/BookingHotel.Application/Frontdesk/FrontdeskReservationAppService.cs` & `src/BookingHotel.HttpApi/Controllers/Frontdesk/FrontdeskReservationController.cs` — chặn Check-in trên `NoShow`, expose 5 endpoints No-Show / Late Arrival / Reinstate.
- `src/BookingHotel.Application/Approvals/OperationalApprovalAppService.cs` — tự động thực thi `NoShowProcessingService.ApplyApprovedReinstateTicketAsync` khi duyệt `ApprovalTicketType.NoShowReinstate`.
- `src/BookingHotel.HttpApi.Host/BookingHotelHttpApiHostModule.cs` — đăng ký `AddHostedService<AutoNoShowWorker>()`.
- `test/BookingHotel.Domain.Tests/Bookings/NoShowDomainServiceTests.cs` *(NEW)* — bộ Domain Unit Tests.

### Frontend (Angular)
- `angular/src/app/shared/localization/fallback-localizations.ts` — đồng bộ fallback VI/EN.
- `angular/src/app/admin/services/manager/manager-hotel-profile.service.ts` & `angular/src/app/admin/manager/hotel-profile/*` — thêm khối cấu hình **Chính sách No-Show Cut-off**.
- `angular/src/app/admin/services/frontdesk/frontdesk-reservation.service.ts` — thêm 5 hàm gọi API No-Show / Late Arrival / Reinstate.
- `angular/src/app/admin/frontdesk/reservations/frontdesk-reservations.component.{ts,html,scss}` — thêm nút & modal **Xác nhận No-Show** (kèm Preview phí phạt & cảnh báo trước giờ cắt), **Báo đến muộn (Late Arrival Hold)**, **Kiểm tra & Khôi phục No-Show (Reinstate)**, và ẩn/chặn Check-in với đơn `NoShow`.
- `angular/src/app/admin/services/operational-approval.service.ts` & `angular/src/app/admin/manager/manager-approvals/manager-approvals.component.ts` — hỗ trợ nhãn loại phiếu `NoShowReinstate = 9`.

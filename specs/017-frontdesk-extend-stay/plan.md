# Kế Hoạch Triển Khai Kỹ Thuật (Implementation Plan): Gia Hạn Lưu Trú Tại Quầy Lễ Tân (RM-017)

**Feature Branch**: `017-frontdesk-extend-stay`  
**Ngày tạo**: 2026-11-27  
**Đặc tả**: [spec.md](./spec.md)  
**Tài liệu phụ trợ**: [research.md](./research.md) | [data-model.md](./data-model.md) | [frontdesk-extend-stay-api.md](./contracts/frontdesk-extend-stay-api.md) | [quickstart.md](./quickstart.md)

---

## 1. Tóm Tắt Kiến Trúc (Summary)

Triển khai trọn gói chức năng **Gia hạn lưu trú tại quầy lễ tân (`RM-017`)** theo kiến trúc **All-in-One OTA + Integrated PMS**, bao gồm:
1. **Tầng Domain**:
   - Tạo mới `BookingStayExtension` và `StayOperationAuditLog` + mở rộng `Booking` (5 trường ngoại lệ Check-out còn công nợ), `Hotel` (`TimeZoneId`), `PaymentTransactionStatus.Refunded`.
   - Tạo `BookingStayExtensionDomainService` đảm nhiệm 100% logic nghiệp vụ thuần (kiểm tra trạng thái/phòng vật lý/xung đột/tồn kho từng đêm, đánh giá Rate Plan gốc & CTD, tính giá từng đêm tái sử dụng `RoomPricingDomainService`, xác thực múi giờ khách sạn).
   - Nâng cấp `BookingPaymentDomainService` tính công nợ thuần từ `AppPaymentTransactions` (`SUM(Succeeded) - SUM(Refunded)`), hỗ trợ thu tiền bổ sung linh hoạt từng phần (`Q1`), mở rộng thanh toán online cho `CheckedIn`/`Completed` (`Q3`), và guard quyền Check-out còn công nợ (`US5`).
2. **Tầng Application & Concurrency**:
   - Đưa vào `IStayInventoryLockProvider` (Singleton) dùng chung khóa `(HotelId, RoomTypeId)` và `BookingId` giữa `CustomerBookingAppService`, `FrontdeskReservationAppService` và `BookingPaymentAppService`.
   - Bổ sung `PreviewExtendStayAsync`, `ExtendStayAsync`, `GetStayExtensionsAsync` trên `FrontdeskReservationAppService`; nâng cấp `MarkPaidAsync` và `CheckOutAsync`.
   - Bổ sung `GetStayAuditLogsAsync` và trả lịch sử gia hạn + công nợ + audit log trên `ManagerBookingAppService`; cập nhật `CustomerBookingAppService` và `FrontdeskRoomRackAppService` trả `TotalPaidAmount`/`OutstandingAmount`.
3. **Tầng EF Core & Permissions**:
   - Cấu hình Fluent API trong `BookingHotelDbContext.cs`, tạo Migration `Add_Frontdesk_Extend_Stay_And_Audit` kèm SQL backfill idempotent cho dữ liệu Booking `Paid` cũ trước `RM-016` (`Q4`).
   - Định nghĩa quyền `BookingHotel.Bookings.ExtendStay` và `BookingHotel.Bookings.AllowCheckoutWithOutstandingBalance` (`BookingHotelDataSeedContributor` chỉ cấp quyền Check-out công nợ cho `TenantAdmin` & `HotelManager`, **không** cấp cho `Receptionist`).
4. **Tầng Frontend (Angular)**:
   - Tạo modal dùng chung `FrontdeskExtendStayModalComponent` gắn tại cả `/frontdesk/reservations` và `/frontdesk/room-rack` (xem trước giá, chọn Rate Plan thay thế kèm chính sách, hiển thị chi tiết xung đột + nút mở nhanh đơn xung đột).
   - Nâng cấp modal **Xác nhận đã thu tiền** hỗ trợ nhập số tiền thu từng phần; nâng cấp hộp thoại **Check-out** hiển thị công nợ, nút dẫn sang thu tiền nhanh và luồng duyệt ngoại lệ có lý do bắt buộc.
   - Hiển thị **Lịch sử gia hạn** trong Drawer Booking (Frontdesk & Manager), **Nhật ký kiểm toán** trong Manager Booking Detail, và cập nhật `/my-bookings` (hiển thị công nợ + thanh toán online phần còn thiếu).
   - Đồng bộ 100% khóa đa ngôn ngữ tại `vi.json`, `en.json`, và `fallback-localizations.ts`.

---

## 2. Bối Cảnh Kỹ Thuật (Technical Context)

| Hạng mục | Công nghệ / Quy chuẩn áp dụng |
|---|---|
| **Backend** | .NET 10, ABP Framework 10.7+, EF Core, xUnit / Shouldly (`BookingHotel.Domain.Tests`) |
| **Frontend** | Angular 19+ Standalone Components, Strict TypeScript, Signals, RxJS, ABP `RestService` & `LocalizationPipe` |
| **CSDL** | SQL Server (`localhost\SQLEXPRESS`, DB `BookingHotel`), quản lý hoàn toàn qua EF Core Code-First Migrations & `BookingHotel.DbMigrator` |
| **Đồng thời & Giao dịch** | `StayInventoryLockProvider` (Singleton scoped lock) + ABP `UnitOfWork(requiresNew: true, isTransactional: true)` + `ConcurrencyStamp` |
| **Đa ngôn ngữ** | Zero Fixed Text — đồng bộ `vi.json`, `en.json` (`BookingHotel.Domain.Shared`) và `fallback-localizations.ts` (Angular) |
| **Phân quyền** | `BookingHotelPermissions.Bookings.ExtendStay` & `AllowCheckoutWithOutstandingBalance` + `UserHotelAssignment` multi-hotel scope |

---

## 3. Kiểm Tra Hiến Pháp Dự Án (Constitution Check)

| Điều khoản Hiến pháp | Trạng thái | Đối chiếu triển khai RM-017 |
|---|---|---|
| **I. Kiến trúc DDD & ABP** | ✅ Đạt | Toàn bộ logic tồn kho/giá/công nợ đặt ở `BookingStayExtensionDomainService` & `BookingPaymentDomainService` (Domain), AppService chỉ điều phối |
| **II. Contract-First & Security** | ✅ Đạt | Mọi endpoint có DTO định kiểu + DataAnnotations, gắn `[Authorize(...)]` và kiểm tra `UserHotelAssignment` ở Backend |
| **III. EF Core Migrations** | ✅ Đạt | Mọi thay đổi schema (`AppHotels`, `AppBookings`, `AppBookingStayExtensions`, `AppStayOperationAuditLogs`) đi qua EF Core Migration & `DbMigrator` |
| **IV. Angular Thin Presentation** | ✅ Đạt | Frontend không tự tính giá/công nợ; toàn bộ bảng giá Preview và số tiền thu đều nhận trực tiếp từ Backend |
| **V. Đa ngôn ngữ & Unit Tests** | ✅ Đạt | Zero Fixed Text (đồng bộ `vi.json`, `en.json`, `fallback-localizations.ts`); bổ sung bộ Unit Tests cho `BookingStayExtensionDomainService` và mở rộng `BookingPaymentDomainServiceTests` |
| **VI. Backend-Authoritative** | ✅ Đạt | Confirm Extend Stay luôn tính lại giá & tồn kho tại Backend, chỉ dùng `ExpectedAdditionalAmount` để đối chiếu chống lệch giá |
| **VII. Concept Màu Theo Phân Hệ** | ✅ Đạt | Frontdesk sử dụng tông dịu xanh lá/xám chuyên nghiệp; Manager nền trắng/tương phản cao; Customer Portal giữ chủ đạo `#990000` & `#000000` |
| **VIII. Tên Thương Hiệu** | ✅ Đạt | Giữ đúng `Booking Hotel` (có dấu cách) ở mọi thông báo/UI |
| **X. Zero Mock Data** | ✅ Đạt | 100% dữ liệu thật từ SQL Server; trạng thái trống dùng empty-state chuẩn |
| **XI. Required Field `*`** | ✅ Đạt | Mọi trường bắt buộc (Ngày Check-out mới, Số tiền thu, Lý do Check-out công nợ...) gắn `<span class="text-danger">*</span>` không in đậm |

---

## 4. Cấu Trúc Dự Án & Danh Mục Tệp Tác Động

### 4.1. Backend (.NET / ABP)
```text
BookingHotel/src/
├── BookingHotel.Domain.Shared/
│   ├── Bookings/BookingEnums.cs                              [EDIT] Thêm StayOperationAuditActionType, ExtendStayRatePlanIssueReason
│   ├── Payments/PaymentEnums.cs                              [EDIT] Thêm PaymentTransactionStatus.Refunded = 5
│   ├── Permissions/BookingHotelPermissions.cs                [EDIT] Thêm Bookings.ExtendStay, Bookings.AllowCheckoutWithOutstandingBalance
│   └── Localization/BookingHotel/{vi.json,en.json}           [EDIT] Bổ sung toàn bộ khóa đa ngôn ngữ RM-017 (UI + Error Codes)
│
├── BookingHotel.Domain/
│   ├── Hotels/Hotel.cs                                       [EDIT] Thêm TimeZoneId (default "Asia/Ho_Chi_Minh")
│   ├── Bookings/Booking.cs                                   [EDIT] Thêm 5 trường theo dõi ngoại lệ Check-out còn công nợ
│   ├── Bookings/BookingStayExtension.cs                      [NEW]  Thực thể lịch sử gia hạn
│   ├── Bookings/StayOperationAuditLog.cs                     [NEW]  Thực thể Audit Log kiểm toán
│   ├── Bookings/HotelTimeZoneHelper.cs                       [NEW]  Helper chuẩn hóa múi giờ khách sạn (BR-014)
│   ├── Bookings/BookingStayExtensionDomainService.cs         [NEW]  Domain Service cốt lõi (Availability từng đêm, Conflicts, RatePlan/CTD, Pricing)
│   ├── Bookings/FrontdeskStayDomainService.cs                [EDIT] Bổ sung validate lý do Check-out còn công nợ
│   ├── Payments/BookingPaymentDomainService.cs               [EDIT] CalculatePaymentSummary thuần PaymentTransactions, thu từng phần, mở rộng online payment
│   └── Data/BookingHotelDataSeedContributor.cs               [EDIT] Seed quyền ExtendStay & AllowCheckoutWithOutstandingBalance đúng vai trò
│
├── BookingHotel.Application.Contracts/
│   ├── Permissions/BookingHotelPermissionDefinitionProvider.cs [EDIT] Đăng ký 2 quyền mới
│   ├── Frontdesk/FrontdeskExtendStayDtos.cs                  [NEW]  DTOs Preview/Confirm ExtendStay, Conflicts, DailyBreakdown, ExtensionHistory
│   ├── Frontdesk/FrontdeskReservationDtos.cs                 [EDIT] Thêm TotalPaidAmount, OutstandingAmount, StayExtensions, Amount trên MarkPaid, AllowWithOutstandingBalance trên CheckOut
│   ├── Frontdesk/FrontdeskRoomRackDtos.cs                    [EDIT] Thêm TotalPaidAmount, OutstandingAmount trên CurrentBooking
│   ├── Frontdesk/IFrontdeskReservationAppService.cs          [EDIT] Thêm PreviewExtendStayAsync, ExtendStayAsync, GetStayExtensionsAsync
│   ├── Manager/Bookings/ManagerBookingDtos.cs                [EDIT] Thêm TotalPaidAmount, OutstandingAmount, StayExtensions, StayAuditLogs, GetStayOperationAuditLogsInputDto
│   ├── Manager/Bookings/IManagerBookingAppService.cs         [EDIT] Thêm GetStayAuditLogsAsync
│   └── PublicBookings/Dtos/CustomerBookingDtos.cs            [EDIT] Thêm TotalPaidAmount, OutstandingAmount, StayExtensions
│
├── BookingHotel.Application/
│   ├── Concurrency/StayInventoryLockProvider.cs              [NEW]  Singleton khóa đồng bộ dùng chung RoomType & Booking
│   ├── Frontdesk/FrontdeskReservationAppService.cs           [EDIT] Triển khai Preview/ExtendStay/History, cập nhật MarkPaid/CheckOut/BuildDetailDto
│   ├── Frontdesk/FrontdeskRoomRackAppService.cs              [EDIT] Bổ sung TotalPaidAmount & OutstandingAmount cho Room Rack
│   ├── Manager/Bookings/ManagerBookingAppService.cs          [EDIT] Bổ sung công nợ, lịch sử gia hạn, Audit Logs & GetStayAuditLogsAsync
│   ├── Payments/BookingPaymentAppService.cs                  [EDIT] Dùng StayInventoryLockProvider + tính công nợ mới nhất từ PaymentTransactions
│   └── PublicBookings/CustomerBookingAppService.cs           [EDIT] Dùng StayInventoryLockProvider + trả TotalPaidAmount/OutstandingAmount/StayExtensions
│
├── BookingHotel.EntityFrameworkCore/
│   ├── EntityFrameworkCore/BookingHotelDbContext.cs          [EDIT] DbSet + Fluent API cho BookingStayExtension, StayOperationAuditLog, Booking, Hotel
│   └── Migrations/*_Add_Frontdesk_Extend_Stay_And_Audit.cs   [NEW]  EF Core Migration + SQL Backfill Booking cũ đã Paid (Q4)
│
├── BookingHotel.HttpApi/Controllers/
│   ├── Frontdesk/FrontdeskReservationController.cs           [EDIT] Thêm 3 endpoints extend-stay/preview, extend-stay, extensions
│   └── Manager/ManagerBookingController.cs                   [EDIT] Thêm endpoint GET stay-audit-logs
│
└── BookingHotel/test/BookingHotel.Domain.Tests/Bookings/
    ├── BookingStayExtensionDomainServiceTests.cs             [NEW]  Unit tests đầy đủ cho tồn kho từng đêm, xung đột vật lý/closure, RatePlan/CTD, giá từng đêm, múi giờ
    └── BookingPaymentDomainServiceTests.cs                   [EDIT] Mở rộng tests cho TotalPaidAmount/Refunded, thu từng phần, online payment CheckedIn/Completed
```

### 4.2. Frontend (Angular)
```text
BookingHotel/angular/src/app/
├── shared/localization/fallback-localizations.ts             [EDIT] Đồng bộ khóa VI/EN RM-017
├── admin/services/frontdesk/frontdesk.service.ts             [EDIT] Thêm models & methods Preview/ExtendStay/Extensions, cập nhật MarkPaid/CheckOut DTO
├── admin/services/manager/manager-booking.service.ts         [EDIT] Cập nhật ManagerBookingDto + method getStayAuditLogs
├── admin/frontdesk/components/frontdesk-extend-stay-modal/   [NEW]  Modal Extend Stay dùng chung (Calendar, Conflict cards + mở đơn xung đột, Alternative RatePlan selector, Breakdown)
├── admin/frontdesk/reservations/frontdesk-reservations.*     [EDIT] Nút Extend Stay, Lịch sử gia hạn trong Drawer, MarkPaid nhập số tiền linh hoạt, Check-out cảnh báo & ngoại lệ công nợ
├── admin/frontdesk/room-rack/room-rack.*                     [EDIT] Nút Extend Stay trong Room Detail Drawer & bảng, cập nhật Check-out cảnh báo công nợ
├── admin/frontdesk/check-in-out/frontdesk-check-in-out.*     [EDIT] Cảnh báo công nợ & quy trình Check-out ngoại lệ đồng bộ
├── admin/manager/bookings/booking-detail-modal/*             [EDIT] Hiển thị TotalPaid/Outstanding, Lịch sử gia hạn & Nhật ký kiểm toán (StayOperationAuditLog)
└── public/
    ├── models/customer-booking.models.ts                     [EDIT] Thêm totalPaidAmount, outstandingAmount, stayExtensions
    └── booking/my-bookings/my-bookings.*                     [EDIT] Hiển thị công nợ, lịch sử gia hạn và nút Thanh toán online phần còn thiếu (CheckedIn & Completed)
```

---

## 5. Thứ Tự Triển Khai Theo Giai Đoạn (Implementation Phases)

1. **Phase 1 — Domain Shared, Entities, Domain Services & Permissions**:
   - Enums, Permissions, `Hotel.TimeZoneId`, `Booking` checkout-outstanding fields, `BookingStayExtension`, `StayOperationAuditLog`, `HotelTimeZoneHelper`, `BookingStayExtensionDomainService`, nâng cấp `BookingPaymentDomainService` & `FrontdeskStayDomainService`, `BookingHotelDataSeedContributor`.
2. **Phase 2 — EF Core DbContext, Migration & Backfill (`Q4`)**:
   - Cấu hình Fluent API, sinh Migration + SQL backfill Booking cũ đã `Paid`, chạy `database update` và `DbMigrator` seed quyền.
3. **Phase 3 — Application Contracts, Shared Concurrency Lock, AppServices & HTTP Controllers**:
   - `StayInventoryLockProvider`, DTOs + Interfaces, triển khai đầy đủ trên `FrontdeskReservationAppService`, `FrontdeskRoomRackAppService`, `ManagerBookingAppService`, `BookingPaymentAppService`, `CustomerBookingAppService` và các Controllers.
4. **Phase 4 — Domain Unit Tests & Backend Build Gate**:
   - Viết & chạy PASS 100% `BookingStayExtensionDomainServiceTests`, `BookingPaymentDomainServiceTests`, `FrontdeskStayDomainServiceTests`, build `BookingHotel.HttpApi.Host` 0 Errors.
5. **Phase 5 — Localization & Angular UI (Frontdesk, Manager, Customer Portal)**:
   - Đồng bộ `vi.json`, `en.json`, `fallback-localizations.ts`.
   - Xây dựng `FrontdeskExtendStayModalComponent` và tích hợp vào `FrontdeskReservations`, `RoomRack`, `FrontdeskCheckInOut`, `ManagerBookingDetailModal`, `MyBookings`.
   - Kiểm tra strict TypeScript + template với `ngc --noEmit` (0 Errors).
6. **Phase 6 — Khởi động lại Backend & Kiểm thử đầu-cuối (E2E)**:
   - Khởi động lại `BookingHotel.HttpApi.Host` trên bản build mới và xác minh toàn bộ 5 kịch bản trong `quickstart.md`.

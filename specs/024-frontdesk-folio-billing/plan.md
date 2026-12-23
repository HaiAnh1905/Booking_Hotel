# Implementation Plan: Quản Lý Folio, Phụ Thu Dịch Vụ & Hóa Đơn Lễ Tân (RM-024)

**Branch**: `024-frontdesk-folio-billing` | **Date**: 2026-12-08 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `/specs/024-frontdesk-folio-billing/spec.md`

---

## Summary

Triển khai đầy đủ phân hệ **Folio / Hóa đơn Lễ tân & Phụ thu Dịch vụ Gia tăng (`RM-024`)**:
1. **Backend (.NET 10 / ABP Framework 10.7 / EF Core)**:
   - 3 thực thể Multi-Tenant mới (`HotelExtraService`, `Folio`, `FolioLineItem` bất biến) + enum `ExtraServiceCategory`, `FolioStatus`, `FolioLineItemType` + mở rộng `ApprovalTicketType` (`FolioLineItemVoid = 7`, `FolioAdjustment = 8`).
   - `FolioDomainService` (tính tổng & bất biến kế toán, kiểm tra trạng thái `Confirmed`/`CheckedIn`, chuẩn hóa snapshot giá dịch vụ, mã `FL-YYYYMMDD-XXXXXX`).
   - `FolioSyncService` (Auto-Posting & Lazy Backfill 1–1 với `Booking`, đồng bộ `Booking.TotalAmount`/`PaymentStatus` dưới `IStayInventoryLockProvider`).
   - `ManagerExtraServiceAppService` + Controller (`/api/app/manager/extra-services`) và `FrontdeskFolioAppService` + Controller (`/api/app/frontdesk/folios`) sử dụng quyền `BookingHotelPermissions.Folios.*` có sẵn.
   - Tích hợp `OperationalApprovalAppService` tự động thực thi `Void` / `ManualAdjustment` khi Quản lý duyệt phiếu gắn `FolioId`; cập nhật `CustomerBookingAppService` trả danh sách phụ thu dịch vụ công khai cho `/my-bookings`; thay thế công thức ước tính `12%` trong `ManagerReportAppService` bằng tổng doanh thu dịch vụ thật từ `FolioLineItem`.
2. **Frontend (Angular Standalone + Signals)**:
   - **Hotel Manager (`/manager/services`)**: `ManagerExtraServicesComponent` CRUD danh mục dịch vụ gia tăng chuẩn Concept Quản lý (`#00FFFF` & `#000000`).
   - **Receptionist (`/frontdesk/folios`)**: Thay thế redirect bằng `FrontdeskFoliosComponent` (danh sách + chi tiết Folio, thêm phụ thu dịch vụ, yêu cầu hủy dòng/giảm trừ, thu tiền quyết toán, và `FolioInvoicePrintModalComponent` in hóa đơn chuẩn `Booking Hotel`) + nút mở nhanh Folio từ chi tiết đơn đặt phòng.
   - **Customer (`/my-bookings`)**: Hiển thị bảng kê phụ thu dịch vụ công khai trong modal chi tiết đơn.

---

## Technical Context

**Language/Version**: C# / .NET 10 (ABP 10.7), TypeScript / Angular 19+ (Standalone Components, Signals, `OnPush`)  
**Primary Dependencies**: Volo.Abp (DDD, EF Core, MultiTenancy, Authorization, Localization), EF Core SQL Server, `BhDatePipe`, `BhSearchableSelectComponent`, `BhEmptyStateComponent`, `BhModalComponent`  
**Storage**: SQL Server via EF Core Migration (`AppHotelExtraServices`, `AppFolios`, `AppFolioLineItems`)  
**Testing**: xUnit + Shouldly (`BookingHotel.Domain.Tests`), `dotnet build`, Angular `ngc -p tsconfig.app.json --noEmit`  
**Target Platform**: Full-stack Web Application (ASP.NET Core API Host + Angular SPA)  
**Project Type**: Full-stack Feature (Backend DDD + Angular Manager/Frontdesk/Customer UI)  
**Performance Goals**: Mở Folio & ghi phụ thu dịch vụ < 300ms; in hóa đơn tức thời phía trình duyệt  
**Constraints**: Zero Hardcoded Text (VI/EN), Zero Mock Data (xóa bỏ 12% ước tính), Backend-Authoritative 100%, không xóa dòng Folio, chuẩn ngày `DD/MM/YYYY` (VI) / `MM/DD/YYYY` (EN), 0 thẻ `<select>` thuần, dấu `*` đỏ không in đậm cho trường bắt buộc  
**Scale/Scope**: 3 Entities, 4 Enums, 2 Controllers (12 endpoints), 2 Angular Pages mới + 1 Print Invoice Modal + cập nhật `/my-bookings`, `ManagerReportAppService`, `OperationalApprovalAppService`.

---

## Constitution Check

| Nguyên tắc Hiến pháp | Pre-Design | Post-Design | Ghi chú tuân thủ |
| --- | --- | --- | --- |
| I. Kiến trúc phân lớp DDD & ABP Framework | PASS | PASS | Đầy đủ `Domain.Shared` → `Domain` → `Application.Contracts` → `Application` → `EntityFrameworkCore` → `HttpApi` → `Angular`. |
| II. Contract-First & Bảo mật Mặc định | PASS | PASS | Tái sử dụng `BookingHotelPermissions.Folios.*` & `Hotels.Default`, DTO validation `[Required]`/`[Range]`, cô lập theo `UserHotelAssignment`. |
| III. EF Core Migrations qua `DbMigrator` | PASS | PASS | Tạo migration `Add_Frontdesk_Folios_And_Extra_Services` và áp dụng bằng `DbMigrator`. |
| IV. Chuẩn hóa Angular & Thin Presentation | PASS | PASS | Standalone, `OnPush`, Signals, typed services; không tự tính tiền để gửi lên lưu. |
| V. Đa ngôn ngữ (i18n), Zero Fixed Text & Unit Tests | PASS | PASS | Đồng bộ `vi.json`, `en.json`, `fallback-localizations.ts`; viết unit test Domain cho `FolioDomainService`. |
| VI. Backend-Authoritative | PASS | PASS | Lễ tân chỉ gửi `ExtraServiceId` + `Quantity`; Backend tự lấy `UnitPrice` tính thành tiền và tính lại `GrandTotal`/`BalanceDue`. |
| VII. Concept Thiết kế & Hệ Màu theo Phân hệ | PASS | PASS | `/manager/services` theo Concept Quản lý (`#00FFFF`/`#000000`); `/frontdesk/folios` theo Concept Lễ tân (`#99FF99`/`#808080`); Hóa đơn & `/my-bookings` theo Concept Khách hàng (`#990000`/`#000000`). |
| VIII. Quy chuẩn Tên Thương hiệu `Booking Hotel` | PASS | PASS | Bản in hóa đơn & i18n dùng chuẩn chữ tách rời `Booking Hotel`. |
| IX. Bảo mật Đăng nhập & Phiên | PASS | PASS | Tái sử dụng `receptionistGuard`, `hotelManagerGuard`, `customerAuthGuard`. |
| X. Zero Mock / Fake Data | PASS | PASS | Xóa bỏ công thức ước tính `12%` ở `ManagerReportAppService`, thay bằng tổng hợp 100% dữ liệu thật từ `AppFolioLineItems`. |
| XI. Đánh dấu Trường Bắt buộc (`*` đỏ không in đậm) | PASS | PASS | Áp dụng `<span class="text-danger">*</span>` không in đậm cho toàn bộ form mới. |

**Gate Result**: **PASS (11/11 nguyên tắc, 0 vi phạm)**.

---

## Project Structure

### Source Code (repository root: `BookingHotel/`)

```text
src/
├── BookingHotel.Domain.Shared/
│   ├── Folios/FolioEnums.cs                            # ExtraServiceCategory, FolioStatus, FolioLineItemType
│   ├── Approvals/ApprovalEnums.cs                      # + FolioLineItemVoid = 7, FolioAdjustment = 8
│   └── Localization/BookingHotel/{vi,en}.json          # + Folio:*, ExtraService:*, Menu:FrontdeskFolios, Menu:ManagerServices
├── BookingHotel.Domain/
│   └── Folios/
│       ├── HotelExtraService.cs
│       ├── Folio.cs
│       ├── FolioLineItem.cs
│       └── FolioDomainService.cs                       # RecalculateTotals, ValidateCanAddCharge, FolioNumber generator
├── BookingHotel.Application.Contracts/
│   └── Folios/
│       ├── IManagerExtraServiceAppService.cs
│       ├── IFrontdeskFolioAppService.cs
│       └── Dtos/FolioDtos.cs
├── BookingHotel.Application/
│   ├── Folios/
│   │   ├── FolioSyncService.cs                         # EnsureAndSyncFolioForBookingAsync + ExecuteApprovedTicketAsync
│   │   ├── ManagerExtraServiceAppService.cs
│   │   └── FrontdeskFolioAppService.cs
│   ├── Approvals/OperationalApprovalAppService.cs      # Hook ApproveAsync -> apply FolioLineItemVoid / FolioAdjustment
│   ├── Manager/Reports/ManagerReportAppService.cs      # Replace 12% mock formula with real FolioLineItem(ServiceCharge)
│   └── PublicBookings/CustomerBookingAppService.cs     # Include public ServiceCharges on CustomerBookingDetailDto
├── BookingHotel.EntityFrameworkCore/
│   ├── EntityFrameworkCore/BookingHotelDbContext.cs    # + DbSets & Fluent API indexes
│   └── Migrations/*_Add_Frontdesk_Folios_And_Extra_Services.cs
└── BookingHotel.HttpApi/
    └── Controllers/Folios/
        ├── ManagerExtraServiceController.cs
        └── FrontdeskFolioController.cs

test/
└── BookingHotel.Domain.Tests/
    └── Folios/FolioDomainServiceTests.cs

angular/src/app/
├── shared/localization/fallback-localizations.ts
├── admin/
│   ├── services/folio/folio.service.ts
│   ├── manager/
│   │   ├── manager.routes.ts                           # + /manager/services
│   │   ├── hotel-manager-layout/hotel-manager-layout.component.ts # + Menu:ManagerServices
│   │   └── services/manager-extra-services.component.{ts,html,scss}
│   └── frontdesk/
│       ├── frontdesk.routes.ts                         # Replace /frontdesk/folios redirect -> FrontdeskFoliosComponent
│       ├── receptionist-layout/receptionist-layout.component.ts # + Menu:FrontdeskFolios
│       └── folios/
│           ├── frontdesk-folios.component.{ts,html,scss}
│           └── folio-invoice-print-modal/folio-invoice-print-modal.component.{ts,html,scss}
└── public/
    ├── models/customer-booking.models.ts               # + serviceCharges?: CustomerBookingServiceChargeDto[]
    └── booking/my-bookings/my-bookings.component.html  # Display public extra service charges in detail modal
```

## Complexity Tracking

> Không có vi phạm Hiến pháp cần biện minh.

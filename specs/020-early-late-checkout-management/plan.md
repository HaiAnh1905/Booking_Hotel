# Implementation Plan: RM-020 — Quản lý Trả phòng Tiêu chuẩn, Early Check-out, Late Check-out & Cảnh báo Sắp hết giờ Trả phòng

**Branch**: `020-early-late-checkout-management` | **Date**: 2026-12-01 | **Spec**: [spec.md](./spec.md)  
**Input**: Feature specification from `specs/020-early-late-checkout-management/spec.md` (Clarified — 5/5 decisions locked in `Session 2026-12-01`)

---

## Summary

Triển khai toàn diện phân hệ **Trả phòng tiêu chuẩn, Trả phòng sớm (Early Check-out), Trả phòng muộn (Late Check-out) có điều phối xung đột Booking kế tiếp, Theo dõi hoàn tiền thủ công (Q1), Chính sách trả phòng nhiều bậc cấp khách sạn và Chuông thông báo chủ động trên thanh công cụ Lễ tân (Q4 & Q5)** theo đúng kiến trúc DDD / ABP Framework 10.7 + Angular đã hoàn thiện tại `RM-016`–`RM-019`.

Toàn bộ logic phân loại thời gian theo múi giờ khách sạn, tính phạt trả sớm theo loại gói giá, tính phụ thu trả muộn nhiều bậc (gồm phần chênh lệch và công thức quá hạn nhiều ngày Q3) và kiểm tra xung đột phòng kế tiếp (+ `TurnoverBufferMinutes`) được đóng gói trong Domain Service thuần túy `CheckOutPolicyDomainService` (100% unit-testable), thực thi nguyên tử dưới `StayInventoryLockProvider` và đồng bộ song ngữ Việt – Anh trên cả 3 cổng (Frontdesk, Manager, Customer `/my-bookings`).

---

## Technical Context

- **Language/Version**: C# / .NET 10 (ABP Framework 10.7+), TypeScript 5.x / Angular 19+ (Standalone Components, Strict Mode)
- **Primary Dependencies**: Entity Framework Core, ABP MultiTenancy, ABP Authorization (`BookingHotelPermissions`), ABP Localization (`vi.json` / `en.json` + `fallback-localizations.ts`), `StayInventoryLockProvider` (`RM-017`/`RM-018`), `HotelTimeZoneHelper` (`RM-018`/`RM-019`), `OperationalApprovalTicket` (`RM-008`/`RM-019`)
- **Storage**: Quan hệ (SQL Server / PostgreSQL) qua EF Core Code-First Migration `Add_Early_Late_CheckOut_Policy_And_Booking_Fields` + SQL backfill áp dụng bằng `BookingHotel.DbMigrator`
- **Testing**: xUnit (`BookingHotel.Domain.Tests` cho toàn bộ quy tắc Domain của `CheckOutPolicyDomainService`), `dotnet build` full solution (0 errors), Angular `ngc -p tsconfig.app.json --noEmit` (0 errors) và kiểm chứng Swagger / runtime endpoints
- **Target Platform**: Web Application (ASP.NET Core Web API + Angular SPA)
- **Performance Goals**: Preview Check-out & Preview Late Check-out < 500ms; Polling Chuông thông báo Lễ tân chu kỳ 60 giây nhẹ tải (truy vấn có chỉ mục lọc 1 `HotelId` theo ngày hiện tại); Lễ tân hoàn tất thao tác < 30 giây
- **Constraints**: 100% Backend-Authoritative, Zero Mock Data, Zero Hardcoded Text (song ngữ VI/EN), Zero native `<select>` (dùng `<bh-searchable-select>`), dấu `*` đỏ không in đậm cho trường bắt buộc, tuân thủ Concept màu sắc 3 cổng
- **Scale/Scope**: Mở rộng 2 entity hiện có (`Hotel`, `Booking`), 1 pure Domain Service mới (`CheckOutPolicyDomainService`), mở rộng `FrontdeskReservationAppService` / `ManagerHotelProfileAppService` / `OperationalApprovalAppService` / `CustomerBookingAppService`, 8 REST endpoints mới/nâng cấp, 3 UI modal/component mới hoặc nâng cấp trên Angular (`FrontdeskCheckoutModalComponent`, `FrontdeskLateCheckoutModalComponent`, `FrontdeskStayAlertsBellComponent`, `HotelProfileComponent`, `MyBookingsComponent`)

---

## Constitution Check

*GATE: Đánh giá trước thiết kế (Pre-Design) và sau thiết kế (Post-Design) theo `.specify/memory/constitution.md` (v1.6.0):*

| Nguyên tắc Hiến pháp | Trạng thái | Ghi chú tuân thủ |
|---|---|---|
| **I. Kiến trúc DDD & ABP Framework** | **PASS** | Nghiệp vụ cốt lõi nằm tại `CheckOutPolicyDomainService` (`Domain`), DTO/Enum tại `Domain.Shared` & `Application.Contracts`, điều phối giao dịch tại `Application`, mapping Fluent API tại `EntityFrameworkCore`, routing tại `HttpApi`. |
| **II. Contract-First & Bảo mật Mặc định** | **PASS** | Đã định nghĩa đầy đủ OpenAPI contract tại `contracts/early-late-checkout-api.yaml`; mọi endpoint có `[Authorize(...)]`, kiểm tra `UserHotelAssignment` và `TenantId`, xác thực `[Range]`/`[Required]`/`[StringLength]`. |
| **III. Quản lý CSDL qua EF Core Migrations** | **PASS** | Mọi cột mới của `Hotel` và `Booking` + SQL backfill đi qua EF Core Code-First Migration và chạy qua `BookingHotel.DbMigrator`. |
| **IV. Chuẩn hóa Angular (Thin Presentation)** | **PASS** | Frontend chỉ gọi Preview từ Backend và hiển thị; không tự tính phụ thu/phạt/tiền hoàn; mọi bộ chọn dùng `<bh-searchable-select>`. |
| **V. Đa ngôn ngữ (i18n) & Zero Fixed Text** | **PASS** | 100% khóa mới đồng bộ đủ vào `vi.json`, `en.json` và `fallback-localizations.ts`; viết đầy đủ unit test Domain tại `BookingHotel.Domain.Tests`. |
| **VI. Backend-Authoritative** | **PASS** | Toàn bộ phí phạt Early Check-out, phụ thu Late Check-out (gồm chênh lệch và quá hạn nhiều ngày), số tiền cần hoàn và kiểm tra chống lệch phí (`ExpectedFee != CalculatedFee`) đều tính độc lập ở Backend. |
| **VII. Concept Màu sắc theo Vai trò** | **PASS** | Frontdesk (`#99FF99` / `#808080` + màu cảnh báo ngữ nghĩa trên Chuông), Manager (`#FFFFFF` / `#00FFFF` / `#000000`), Customer (`/my-bookings`: `#990000` / `#000000`). |
| **VIII. Quy chuẩn Tên thương hiệu** | **PASS** | Giữ chuẩn `Booking Hotel` (tách rời) trên UI/i18n và `BookingHotel` trong code namespaces. |
| **IX. Bảo mật Đăng nhập & Phiên** | **PASS** | Không thay đổi luồng xác thực; bảo toàn phân quyền hiện hữu. |
| **X. Zero Mock Data** | **PASS** | Chuông cảnh báo, bảng chính sách và chi tiết hoàn tiền truy vấn 100% từ CSDL thực; xử lý trạng thái rỗng chuẩn mực. |
| **XI. Đánh dấu Trường Bắt buộc (`*` đỏ, không in đậm)** | **PASS** | Áp dụng `<span class="text-danger">*</span>` không in đậm cho các trường bắt buộc trong modal Check-out, Late Check-out, Xác nhận hoàn tiền và cấu hình Chính sách. |

**Gate Evaluation Result:** **ALL GATES PASS (0 violations)** — cả Pre-Design và Post-Design.

---

## Project Structure

### Documentation (this feature)

```text
specs/020-early-late-checkout-management/
├── spec.md                              # Đặc tả tính năng đã làm rõ (Clarified)
├── plan.md                              # Kế hoạch triển khai này
├── research.md                          # Quyết định kiến trúc Phase 0 (R-01 → R-06)
├── data-model.md                        # Lược đồ mở rộng Entity, Enums & State Transitions
├── quickstart.md                        # Hướng dẫn kiểm chứng End-to-End
├── contracts/
│   └── early-late-checkout-api.yaml     # Hợp đồng OpenAPI 3.0 cho 8 endpoints
└── checklists/
    └── requirements.md                  # Bảng kiểm chất lượng đặc tả (16/16 PASS)
```

### Source Code (repository paths)

```text
BookingHotel/
├── src/
│   ├── BookingHotel.Domain.Shared/
│   │   ├── Bookings/BookingEnums.cs                       # +FrontdeskCheckOutMode, LateCheckOutFeeType, EarlyCheckOutPenaltyType, BookingRefundStatus, FrontdeskStayAlertType/Severity, +StayOperationAuditActionType (9..15)
│   │   ├── Approvals/ApprovalEnums.cs                     # +ApprovalTicketType.EarlyCheckOut = 6 (tái sử dụng LateCheckOut = 4)
│   │   └── Localization/BookingHotel/{vi,en}.json         # Đồng bộ toàn bộ khóa song ngữ RM-020
│   ├── BookingHotel.Domain/
│   │   ├── Hotels/Hotel.cs                                # +CheckOutPolicy fields & default initializer
│   │   ├── Bookings/Booking.cs                            # +EarlyCheckOut, RefundStatus & LateCheckOut fields
│   │   └── Bookings/CheckOutPolicyDomainService.cs        # [MỚI] Pure Domain Service tính phí/phạt/xung đột/cảnh báo
│   ├── BookingHotel.EntityFrameworkCore/
│   │   ├── EntityFrameworkCore/BookingHotelDbContextModelCreatingExtensions.cs
│   │   └── Migrations/*_Add_Early_Late_CheckOut_Policy_And_Booking_Fields.cs
│   ├── BookingHotel.Application.Contracts/
│   │   ├── Frontdesk/Dtos/FrontdeskCheckOutDtos.cs        # [MỚI] Preview, Confirm, LateCheckOut, Refund, StayAlerts DTOs
│   │   ├── Frontdesk/IFrontdeskReservationAppService.cs   # Mở rộng interface
│   │   ├── Manager/Hotels/HotelCheckOutPolicyDtos.cs      # [MỚI] Chính sách Check-out cấp khách sạn
│   │   ├── Manager/Hotels/IManagerHotelProfileAppService.cs # +Get/UpdateCheckOutPolicyAsync
│   │   └── Bookings/Dtos/CustomerBookingDtos.cs           # Mở rộng hiển thị Early/Late Check-out & RefundDue cho /my-bookings
│   ├── BookingHotel.Application/
│   │   ├── Frontdesk/FrontdeskReservationAppService.cs    # PreviewCheckOut, CheckOut (Standard/Early/Overdue), Preview/Approve/CancelLateCheckOut, ConfirmEarlyCheckOutRefund, GetStayAlerts
│   │   ├── Manager/Hotels/ManagerHotelProfileAppService.cs # Get/UpdateCheckOutPolicyAsync
│   │   ├── Manager/Bookings/ManagerBookingAppService.cs   # Map thêm metadata Early/Late Check-out & RefundStatus
│   │   ├── Approvals/OperationalApprovalAppService.cs     # Hỗ trợ tạo/duyệt phiếu EarlyCheckOut = 6 & LateCheckOut = 4
│   │   └── Bookings/CustomerBookingAppService.cs          # Map minh bạch phí/hoàn tiền (ẩn thông tin nội bộ)
│   └── BookingHotel.HttpApi/Controllers/
│       ├── Frontdesk/FrontdeskReservationController.cs    # 6 endpoints Check-out / LateCheckOut / Refund / StayAlerts
│       └── Manager/ManagerHotelProfileController.cs       # 2 endpoints GET/PUT api/app/manager/hotel-profile/checkout-policy
├── test/
│   └── BookingHotel.Domain.Tests/
│       └── Bookings/CheckOutPolicyDomainServiceTests.cs   # [MỚI] Bộ unit test toàn diện cho Domain Service
└── angular/src/app/
    ├── core/i18n/fallback-localizations.ts                # Đồng bộ fallback VI/EN
    ├── admin/services/frontdesk/frontdesk.service.ts      # Typed models & methods khớp DTO Frontdesk
    ├── admin/services/manager/manager-hotel-profile.service.ts # Typed methods khớp GET/PUT checkout-policy
    ├── admin/frontdesk/
    │   ├── services/frontdesk-alerts-refresh.service.ts   # [MỚI] Subject đồng bộ tức thời chuông cảnh báo
    │   ├── components/
    │   │   ├── frontdesk-stay-alerts-bell/                # [MỚI] Chuông thông báo chủ động trên Topbar Lễ tân
    │   │   ├── frontdesk-checkout-modal/                  # [NÂNG CẤP] Hỗ trợ Unified Preview (Standard / Early / Overdue) + Waiver + Refund info
    │   │   └── frontdesk-late-checkout-modal/             # [MỚI] Đăng ký Late Check-out + Inline đổi phòng đơn kế tiếp + Hủy đăng ký
    │   ├── receptionist-layout/                           # Tích hợp FrontdeskStayAlertsBellComponent lên Topbar
    │   ├── check-in-out/, reservations/, room-rack/, room-timeline/  # Tích hợp nút Late Check-out, Xác nhận hoàn tiền & deep-link từ chuông
    ├── admin/manager/
    │   ├── hotel-profile/                                 # Tích hợp mục Cấu hình Chính sách Early & Late Check-out
    │   ├── bookings/ & approvals/                         # Hiển thị metadata Early/Late Check-out, Refund & duyệt phiếu EarlyCheckOut/LateCheckOut
    └── public/my-bookings/                                # Hiển thị minh bạch phụ thu trả muộn, phí trả sớm & số tiền cần hoàn
```

---

## Phased Delivery Blueprint

1. **Phase A — Domain, Shared Enums & EF Core Migration**:
   - Thêm các enum vào `BookingEnums.cs`, `ApprovalEnums.cs`; mở rộng `Hotel.cs` và `Booking.cs`.
   - Triển khai `CheckOutPolicyDomainService.cs` thuần nghiệp vụ và bộ unit test `CheckOutPolicyDomainServiceTests.cs`.
   - Cấu hình Fluent API, tạo Migration `Add_Early_Late_CheckOut_Policy_And_Booking_Fields` (kèm SQL backfill 3 bậc mặc định) và chạy `BookingHotel.DbMigrator`.
2. **Phase B — Backend Application Services & HttpApi Controllers**:
   - Tạo DTO contracts (`FrontdeskCheckOutDtos.cs`, `HotelCheckOutPolicyDtos.cs`), mở rộng `ManagerHotelProfileAppService`, `OperationalApprovalAppService`, `FrontdeskReservationAppService`, `ManagerBookingAppService` và `CustomerBookingAppService`.
   - Đăng ký đầy đủ 8 endpoints trên `ManagerHotelProfileController` và `FrontdeskReservationController` theo `contracts/early-late-checkout-api.yaml`.
3. **Phase C — Angular Frontend (3 Cổng + Chuông Cảnh Báo) & i18n**:
   - Đồng bộ toàn bộ khóa ngôn ngữ vào `vi.json`, `en.json` và `fallback-localizations.ts`.
   - Xây dựng `FrontdeskStayAlertsBellComponent` tích hợp `ReceptionistLayoutComponent` (polling 60s + instant refresh sau thao tác).
   - Nâng cấp `FrontdeskCheckoutModalComponent` (Unified Preview: Standard / Early / Overdue + Waiver + Refund) và tạo `FrontdeskLateCheckoutModalComponent` (kiểm tra xung đột + inline đổi phòng cho đơn kế tiếp + duyệt/hủy Late Check-out).
   - Bổ sung mục Cấu hình Chính sách Check-out trên `HotelProfileComponent`, cập nhật hiển thị trên Frontdesk (`reservations`, `room-timeline`, `check-in-out`), Manager (`bookings`, `approvals`) và Customer (`/my-bookings`).
4. **Phase D — Verification & Quality Gates**:
   - Chạy `dotnet test` (`BookingHotel.Domain.Tests`), `dotnet build BookingHotel.slnx`, `ngc -p tsconfig.app.json --noEmit`, kiểm tra 0 `<select>` thuần, 0 fixed text, và xác minh các kịch bản trong `quickstart.md`.

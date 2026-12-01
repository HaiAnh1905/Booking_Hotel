# Danh Sách Tác Vụ Triển Khai (Tasks): Gia Hạn Lưu Trú Tại Quầy Lễ Tân (RM-017)

**Feature Branch**: `017-frontdesk-extend-stay`  
**Ngày tạo**: 2026-11-27  
**Tài liệu đầu vào**: [spec.md](./spec.md) | [plan.md](./plan.md) | [data-model.md](./data-model.md) | [frontdesk-extend-stay-api.md](./contracts/frontdesk-extend-stay-api.md) | [quickstart.md](./quickstart.md)  
**Quy ước**: `[P]` = có thể làm song song; `[USx]` = ánh xạ User Story trong `spec.md`.

---

## Phase 1: Nền Tảng Domain, Thực Thể, Phân Quyền & CSDL (Foundational)

*Phải hoàn thành trước khi triển khai các AppServices và giao diện.*

- [x] T001 [P] Bổ sung `StayOperationAuditActionType` và `ExtendStayRatePlanIssueReason` vào `BookingHotel/src/BookingHotel.Domain.Shared/Bookings/BookingEnums.cs`, đồng thời bổ sung `PaymentTransactionStatus.Refunded = 5` vào `BookingHotel/src/BookingHotel.Domain.Shared/Payments/PaymentEnums.cs`
- [x] T002 [P] Khai báo quyền `BookingHotelPermissions.Bookings.ExtendStay` và `BookingHotelPermissions.Bookings.AllowCheckoutWithOutstandingBalance` tại `BookingHotel/src/BookingHotel.Domain.Shared/Permissions/BookingHotelPermissions.cs`, đăng ký trong `BookingHotel/src/BookingHotel.Application.Contracts/Permissions/BookingHotelPermissionDefinitionProvider.cs`, và cập nhật phân quyền mặc định tại `BookingHotel/src/BookingHotel.Domain/Data/BookingHotelDataSeedContributor.cs` (`ExtendStay` cấp cho `TenantAdmin`/`HotelManager`/`Receptionist`; `AllowCheckoutWithOutstandingBalance` chỉ cấp cho `TenantAdmin`/`HotelManager`, **không** cấp cho `Receptionist`)
- [x] T003 [P] Mở rộng thực thể `BookingHotel/src/BookingHotel.Domain/Hotels/Hotel.cs` thêm `TimeZoneId` (mặc định `"Asia/Ho_Chi_Minh"`) và mở rộng `BookingHotel/src/BookingHotel.Domain/Bookings/Booking.cs` thêm 5 thuộc tính theo dõi ngoại lệ Check-out còn công nợ (`OutstandingCheckoutReason`, `OutstandingCheckoutApprovedByUserId`, `OutstandingCheckoutApprovedByUserName`, `OutstandingCheckoutTime`, `OutstandingAmountAtCheckout`)
- [x] T004 [P] Tạo mới thực thể `BookingHotel/src/BookingHotel.Domain/Bookings/BookingStayExtension.cs`, `BookingHotel/src/BookingHotel.Domain/Bookings/StayOperationAuditLog.cs` và lớp tiện ích múi giờ `BookingHotel/src/BookingHotel.Domain/Bookings/HotelTimeZoneHelper.cs`
- [x] T005 Cấu hình `DbSet` & Fluent API cho `BookingStayExtension`, `StayOperationAuditLog`, `Booking`, `Hotel` trong `BookingHotel/src/BookingHotel.EntityFrameworkCore/EntityFrameworkCore/BookingHotelDbContext.cs`, sinh EF Core Migration `Add_Frontdesk_Extend_Stay_And_Audit` kèm lệnh SQL backfill idempotent giao dịch lịch sử cho Booking cũ đã `Paid` trước `RM-016` (`Q4`), áp dụng `dotnet ef database update` và chạy `BookingHotel.DbMigrator` để seed quyền mới
- [x] T006 Tạo dịch vụ khóa đồng bộ dùng chung `BookingHotel/src/BookingHotel.Application/Concurrency/StayInventoryLockProvider.cs` (`IStayInventoryLockProvider`, Singleton) khóa theo `(HotelId, RoomTypeId)` và `BookingId` (tuân thủ thứ tự khóa `RoomType → Booking`), thay thế `SemaphoreSlim` cục bộ trong `BookingHotel/src/BookingHotel.Application/PublicBookings/CustomerBookingAppService.cs` và `BookingHotel/src/BookingHotel.Application/Payments/BookingPaymentAppService.cs`

---

## Phase 2: User Stories 1, 2 & 3 — Preview Khả Dụng, Cảnh Báo Xung Đột, Rate Plan & Xác Nhận Gia Hạn (P1 — MVP Core)

*Mục tiêu: Lễ tân có thể xem trước tồn kho từng đêm, phát hiện mọi xung đột Booking/RoomClosure/RoomType, chọn Rate Plan thay thế khi gói cũ hết hiệu lực/CTD, và xác nhận gia hạn nguyên tử lưu đầy đủ lịch sử & Audit Log.*

- [x] T007 [US1][US2][US3] Tạo `BookingHotel/src/BookingHotel.Domain/Bookings/BookingStayExtensionDomainService.cs` triển khai toàn bộ nghiệp vụ thuần: kiểm tra trạng thái `CheckedIn` & active `RoomAssignment`, chuẩn hóa ngày theo múi giờ khách sạn (`BR-014`), kiểm tra `1..30` đêm (`BR-009`), phát hiện xung đột phòng vật lý (`PhysicalRoomBookingConflict`), `RoomClosure`, phòng bảo trì/tạm ngưng và thiếu tồn kho RoomType theo **từng đêm** cho booking đơn/đa phòng (`BR-003`, `BR-007`), đánh giá Rate Plan gốc (bỏ qua CTA, áp dụng CTD ngày `NewCheckOutDate` theo `Q2`), dựng danh sách `AlternativeRatePlans`, và tính giá từng đêm tái sử dụng `RoomPricingDomainService` (`BR-005`)
- [x] T008 [P] [US1][US2][US3] Tạo `BookingHotel/src/BookingHotel.Application.Contracts/Frontdesk/FrontdeskExtendStayDtos.cs` (DTOs Preview, Confirm, Conflicts, RatePlanOption, DailyPrice, ExtensionHistory, StayOperationAuditLog) và cập nhật `BookingHotel/src/BookingHotel.Application.Contracts/Frontdesk/FrontdeskReservationDtos.cs` & `BookingHotel/src/BookingHotel.Application.Contracts/Frontdesk/IFrontdeskReservationAppService.cs`
- [x] T009 [US1][US2][US3] Triển khai `PreviewExtendStayAsync`, `ExtendStayAsync` và `GetStayExtensionsAsync` tại `BookingHotel/src/BookingHotel.Application/Frontdesk/FrontdeskReservationAppService.cs`: sử dụng `IStayInventoryLockProvider` (`RoomType → Booking`), Transaction nguyên tử, kiểm tra `ExpectedCurrentCheckOutDate` & `ExpectedAdditionalAmount` & `GuestAgreedToNewCharges`, cập nhật `Booking.CheckOutDate` + toàn bộ `RoomAssignment.ToDate` + `Booking.TotalAmount` + `Booking.ExpectedPaymentAmount` + nối `DailyPrices` vào `PricingSnapshotJson` (không sửa giá đêm cũ), tính lại `PaymentStatus` từ `PaymentTransaction` (không tạo giao dịch thanh toán), chèn `BookingStayExtension` và ghi `StayOperationAuditLog` (`PreviewExtendStay`, `SelectAlternativeRatePlan`, `ConfirmExtendStay`)
- [x] T010 [US1][US2][US3] Bổ sung 3 endpoints `POST {id}/extend-stay/preview`, `POST {id}/extend-stay`, `GET {id}/extensions` vào `BookingHotel/src/BookingHotel.HttpApi/Controllers/Frontdesk/FrontdeskReservationController.cs`

---

## Phase 3: User Story 4 — Quản Lý Thanh Toán Bổ Sung Linh Hoạt & Công Nợ Chuẩn Hóa (P1)

*Mục tiêu: Chuẩn hóa `OutstandingAmount = TotalAmount - TotalPaidAmount` thuần từ `AppPaymentTransactions`, cho phép thu từng phần tại quầy (`Q1`) và thanh toán trực tuyến khi `CheckedIn` hoặc `Completed` còn công nợ (`Q3`).*

- [x] T011 [US4] Nâng cấp `BookingHotel/src/BookingHotel.Domain/Payments/BookingPaymentDomainService.cs`: thêm `CalculatePaymentSummary(decimal totalAmount, IEnumerable<PaymentTransaction> transactions)` theo công thức `SUM(Succeeded) - SUM(Refunded)` (loại bỏ hoàn toàn việc đọc `DepositAmount`), cập nhật `ResolvePayableAmount`, `ValidateCanInitiateOnlinePayment` (cho phép `CheckedIn` & `Completed` khi `OutstandingAmount > 0`), `ValidateCanMarkPaidManually` (hỗ trợ `Amount` tùy chọn `0 < Amount <= OutstandingAmount` và cho phép `Completed` còn công nợ), cập nhật `ApplyFrontdeskManualPayment` & `ApplyOnlinePaymentSuccess` suy `PaymentStatus` từ tổng giao dịch thực tế
- [x] T012 [US4] Cập nhật `MarkPaidAsync` tại `BookingHotel/src/BookingHotel.Application/Frontdesk/FrontdeskReservationAppService.cs` (nhận `Amount` tùy chọn trong `MarkFrontdeskBookingPaidDto`, khóa `BookingId`, ghi `PaymentTransaction` độc lập, cập nhật `PaymentStatus`) và cập nhật `InitiateOnlinePaymentAsync` & `VerifyReturnAsync` tại `BookingHotel/src/BookingHotel.Application/Payments/BookingPaymentAppService.cs` (tính lại `OutstandingAmount` mới nhất từ `AppPaymentTransactions` bên trong `BookingLock`)
- [x] T013 [P] [US4] Cập nhật dữ liệu công nợ `TotalPaidAmount`, `OutstandingAmount` và `StayExtensions` trên: `BookingHotel/src/BookingHotel.Application/Frontdesk/FrontdeskReservationAppService.cs`, `BookingHotel/src/BookingHotel.Application/Frontdesk/FrontdeskRoomRackAppService.cs` (+ `FrontdeskRoomRackDtos.cs`), và `BookingHotel/src/BookingHotel.Application/PublicBookings/CustomerBookingAppService.cs` (+ `CustomerBookingDtos.cs`)

---

## Phase 4: User Story 5 — Cảnh Báo Công Nợ Khi Check-out, Quyền Ngoại Lệ & Giám Sát Manager (P2)

*Mục tiêu: Kiểm soát công nợ khi Check-out bằng quyền `AllowCheckoutWithOutstandingBalance`, lưu lý do & Audit Log, và cung cấp tra cứu lịch sử gia hạn + Audit Log cho Hotel Manager (`Q5`).*

- [x] T014 [US5] Cập nhật `BookingHotel/src/BookingHotel.Domain/Bookings/FrontdeskStayDomainService.cs` (thêm `ValidateOutstandingCheckoutReason`) và nâng cấp `CheckOutAsync` tại `BookingHotel/src/BookingHotel.Application/Frontdesk/FrontdeskReservationAppService.cs` (tính `OutstandingAmount` thực tế; nếu `> 0` bắt buộc kiểm tra quyền `AllowCheckoutWithOutstandingBalance`, xác nhận `AllowWithOutstandingBalance == true` và lý do `>= 5` ký tự, lưu 5 cột ngoại lệ lên `Booking`, giữ nguyên `PaymentStatus`, ghi `StayOperationAuditLog` loại `CheckoutWithOutstandingBalance`)
- [x] T015 [US5] Mở rộng `BookingHotel/src/BookingHotel.Application.Contracts/Manager/Bookings/ManagerBookingDtos.cs`, `IManagerBookingAppService.cs`, `BookingHotel/src/BookingHotel.Application/Manager/Bookings/ManagerBookingAppService.cs` và `BookingHotel/src/BookingHotel.HttpApi/Controllers/Manager/ManagerBookingController.cs` để trả `TotalPaidAmount`, `OutstandingAmount`, thông tin ngoại lệ Check-out, `StayExtensions`, `StayAuditLogs` trong `GetAsync` và bổ sung endpoint `GET /api/app/manager/bookings/stay-audit-logs`

---

## Phase 5: Kiểm Thử Đơn Vị Backend & Cổng Build Backend

*Bảo đảm 100% logic miền chính xác trước khi nối giao diện Angular.*

- [x] T016 [P] [US1][US2][US3] Viết bộ unit tests `BookingHotel/test/BookingHotel.Domain.Tests/Bookings/BookingStayExtensionDomainServiceTests.cs` bao phủ: điều kiện trạng thái & phòng, múi giờ khách sạn, giới hạn 30 đêm, xung đột Booking vật lý, xung đột `RoomClosure`, phòng `UnderMaintenance`/`OutOfService`, thiếu tồn kho RoomType từng đêm (đơn phòng & đa phòng), Rate Plan gốc hết hiệu lực / dính CTD (`Q2`), bỏ qua CTA, và tính giá từng đêm + làm tròn RM-011
- [x] T017 [P] [US4][US5] Mở rộng `BookingHotel/test/BookingHotel.Domain.Tests/Bookings/BookingPaymentDomainServiceTests.cs` và `BookingHotel/test/BookingHotel.Domain.Tests/Bookings/FrontdeskStayDomainServiceTests.cs` kiểm thử `CalculatePaymentSummary` (`Succeeded - Refunded`), thu tiền từng phần & chặn vượt công nợ (`Q1`), thanh toán online cho `CheckedIn`/`Completed` (`Q3`), và validate lý do Check-out công nợ (`US5`)
- [x] T018 Chạy `dotnet test` trên `BookingHotel.Domain.Tests` (100% PASS) và build `BookingHotel.HttpApi.Host` với `-m:1 -nr:false` (0 Errors, 0 Warnings)

---

## Phase 6: Bản Địa Hóa Đa Ngôn Ngữ & Giao Diện Angular (Frontdesk, Manager, Customer)

*Tuân thủ Zero Fixed Text, Required `*` đỏ không in đậm, Thin Presentation Layer và hệ màu từng phân hệ.*

- [x] T019 [P] Bổ sung toàn bộ khóa đa ngôn ngữ (UI labels, trạng thái, thông báo lỗi nghiệp vụ RM-017) đồng bộ tại 3 tệp: `BookingHotel/src/BookingHotel.Domain.Shared/Localization/BookingHotel/vi.json`, `BookingHotel/src/BookingHotel.Domain.Shared/Localization/BookingHotel/en.json`, và `BookingHotel/angular/src/app/shared/localization/fallback-localizations.ts`
- [x] T020 [P] Cập nhật TypeScript models & REST methods trong `BookingHotel/angular/src/app/admin/services/frontdesk/frontdesk.service.ts`, `BookingHotel/angular/src/app/admin/services/manager/manager-booking.service.ts`, và `BookingHotel/angular/src/app/public/models/customer-booking.models.ts`
- [x] T021 [US1][US2][US3] Xây dựng modal dùng chung `FrontdeskExtendStayModalComponent` tại `BookingHotel/angular/src/app/admin/frontdesk/components/frontdesk-extend-stay-modal/` (`.ts`, `.html`, `.scss`): chọn ngày Check-out mới + nút nhanh (+1/+2/+3/+7 đêm), tự động gọi Preview, hiển thị bảng cảnh báo xung đột chi tiết (Case A kèm nút **Mở đơn xung đột**, Case B Room Closure, Case C ngày thiếu tồn kho), bộ chọn Rate Plan thay thế kèm chính sách Bữa sáng/Hủy/Thanh toán, bảng giá từng đêm, tổng kết công nợ dự kiến, ô ghi chú, checkbox xác nhận khách đồng ý và nút **Xác nhận gia hạn** (khóa khi đang gửi hoặc `canConfirm = false`)
- [x] T022 [US1][US2][US3][US4][US5] Cập nhật `BookingHotel/angular/src/app/admin/frontdesk/reservations/frontdesk-reservations.component.*`: gắn nút **Gia hạn lưu trú** cho đơn `CheckedIn` có phòng, tích hợp `FrontdeskExtendStayModalComponent` (hỗ trợ nhảy nhanh mở Booking xung đột), hiển thị `TotalPaidAmount`/`OutstandingAmount` & **Lịch sử gia hạn** trong Drawer, nâng cấp Modal **Xác nhận đã thu tiền** hỗ trợ nhập số tiền thu linh hoạt (`Amount` mặc định = `OutstandingAmount`, mở cho cả đơn `Completed` còn nợ), nâng cấp Modal **Check-out** hiển thị cảnh báo công nợ + nút **Thu tiền bổ sung ngay** + luồng duyệt ngoại lệ theo quyền `BookingHotel.Bookings.AllowCheckoutWithOutstandingBalance`
- [x] T023 [P] [US1][US2][US3][US5] Cập nhật `BookingHotel/angular/src/app/admin/frontdesk/room-rack/room-rack.component.*` và `BookingHotel/angular/src/app/admin/frontdesk/check-in-out/frontdesk-check-in-out.component.*`: gắn nút **Gia hạn lưu trú** trong Room Detail Drawer & Table View của Room Rack, đồng bộ cảnh báo công nợ & ngoại lệ Check-out tại cả hai màn hình
- [x] T024 [P] [US4][US5] Nâng cấp `BookingHotel/angular/src/app/admin/manager/bookings/booking-detail-modal/booking-detail-modal.component.ts`: hiển thị `TotalPaidAmount`, `OutstandingAmount`, thông tin duyệt ngoại lệ Check-out còn công nợ, mục **Lịch sử gia hạn (`BookingStayExtension`)** và mục **Nhật ký kiểm toán (`StayOperationAuditLog`)** (`Q5`)
- [x] T025 [P] [US4] Nâng cấp `BookingHotel/angular/src/app/public/booking/my-bookings/my-bookings.component.*`: hiển thị ngày Check-out mới, lịch sử gia hạn tóm tắt, `TotalPaidAmount`, `OutstandingAmount`, và kích hoạt nút **Thanh toán phần còn thiếu** khi `outstandingAmount > 0` trên các trạng thái `PendingPayment`, `Confirmed`, `CheckedIn` và `Completed` (`Q3`)

---

## Phase 7: Kiểm Định Hoàn Thiện & Khởi Động Lại Hệ Thống

- [x] T026 Chạy kiểm tra Angular strict compiler (`.\node_modules\.bin\ngc -p tsconfig.app.json --noEmit` → 0 Errors), chạy lại `dotnet test` & `dotnet build` xác nhận sạch lỗi toàn solution
- [x] T027 Dừng tiến trình backend cũ, khởi động lại `BookingHotel.HttpApi.Host` trên bản build mới, xác minh không có lỗi khởi động/API, kiểm tra đối chiếu 5 kịch bản trong `quickstart.md`, và cập nhật trạng thái `RM-017` → `xong` trong `docs/roadmap.md`

---

## Phụ Thuộc & Thực Thi Song Song (Dependencies & Parallel Execution)

- **Thứ tự bắt buộc**: `Phase 1 (T001–T006)` → `Phase 2–4 (T007–T015)` → `Phase 5 (T016–T018)` → `Phase 6 (T019–T025)` → `Phase 7 (T026–T027)`.
- **Các nhóm có thể thực thi song song theo đợt**:
  - Đợt 1: `T001`, `T002`, `T003`, `T004` (độc lập giữa Domain.Shared & Domain)
  - Đợt 2: `T007`, `T008`, `T011` (Domain services & DTO contracts)
  - Đợt 3: `T016`, `T017` (Domain unit tests)
  - Đợt 4: `T019`, `T020`, `T021` (i18n, Angular services, modal dùng chung)
  - Đợt 5: `T022`, `T023`, `T024`, `T025` (tích hợp các màn hình Frontdesk, Manager, Customer)

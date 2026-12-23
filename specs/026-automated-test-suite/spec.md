# Feature Specification: Hoàn Thiện Bộ Kiểm Thử Tự Động Backend & Angular (RM-026)

**Feature Branch**: `026-automated-test-suite`  
**Created**: 2026-12-09  
**Status**: Draft  
**Roadmap Item**: `RM-026` (Wave 1 — Chất lượng & Bảo đảm hồi quy)  
**Dependencies**: `RM-007`, `RM-008`, `RM-009`, `RM-015`, `RM-016`, `RM-024`, `RM-025`

---

## 1. Bối cảnh & Mục tiêu

Hệ thống hiện đã hoàn thành đầy đủ 25 phân hệ nghiệp vụ từ `RM-001` đến `RM-025` với 118 Domain Unit Tests (100% PASS), nhưng vẫn tồn tại hai khoảng trống kiểm thử tự động trọng yếu:
1. **Backend Application / EF Core Integration Tests**: Chưa có bài test tích hợp (chạy thật qua ABP UnitOfWork + EF Core SQLite In-Memory) cho các Application Service nhạy cảm nhất về tiền bạc, tồn kho và phân quyền đa chi nhánh:
   - `BookingPaymentAppService` (luồng tiền trực tuyến, xác thực chữ ký callback, chống cộng trùng idempotent, thu tiền tại quầy).
   - `CustomerBookingAppService` (tạo đơn đặt phòng, `IdempotencyKey`, chặn hết phòng, hủy đơn & hoàn tiền, chống IDOR).
   - `ManagerBookingAppService` (tạo đơn trực tiếp, xác nhận/từ chối, No-Show & miễn phạt, chặn thao tác chéo khách sạn).
   - `HotelAppService` (CRUD cơ sở khách sạn, tạm ngưng/kích hoạt, cô lập dữ liệu).
   - Các service cấp chuỗi Tenant (`TenantRatePlanAppService`, `TenantOrganizationAppService`, `TenantDashboardAppService`, `TenantReportAppService`).
2. **Frontend Angular Unit Tests**: Hiện có **0 file `*.spec.ts`** dù hạ tầng `vitest` 4.0 + `jsdom` 27 đã được cài sẵn trong `angular/package.json`.

**RM-026** thiết lập bộ kiểm thử tự động thực chất (không test rỗng/mock giả), có thể chạy nhanh lặp đi lặp lại trên máy dev và CI mà không cần CSDL SQL Server ngoài hay trình duyệt Chrome.

---

## 2. User Scenarios & Testing *(mandatory)*

### User Story 1 — Kiểm thử tích hợp Luồng Tiền (`BookingPaymentAppService`) (Priority: P1)

Đội ngũ phát triển có thể chạy `dotnet test` để xác minh toàn bộ luồng tiền trong `BookingPaymentAppService` chạy đúng qua EF Core + Domain Service mà không phát sinh sai lệch công nợ hay cộng trùng tiền.

**Independent Test**: Chạy `dotnet test --filter BookingPaymentAppServiceTests` → 100% PASS.

**Acceptance Scenarios**:
1. **Given** một đơn đặt phòng ở trạng thái `PendingPayment`, **When** khởi tạo giao dịch thanh toán online qua cổng mô phỏng (`SimulatedOnline`), **Then** tạo bản ghi `PaymentTransaction(Pending)` đúng số tiền yêu cầu và trả về URL/tham số ký HMAC-SHA512 hợp lệ.
2. **Given** một giao dịch `Pending` có chữ ký callback hợp lệ, **When** xử lý callback thành công, **Then** giao dịch chuyển `Succeeded`, đơn đặt phòng tự động chuyển `Confirmed` & `PaymentStatus = Paid`, và `TotalPaidAmount` khớp chính xác.
3. **Given** callback thành công bị gửi lặp lại lần 2 (idempotency), **When** xử lý lại cùng mã giao dịch, **Then** không cộng trùng tiền và giữ nguyên trạng thái nhất quán.
4. **Given** chữ ký callback bị giả mạo / sai HMAC, **When** gọi xử lý callback, **Then** hệ thống từ chối và không thay đổi trạng thái giao dịch hay đơn đặt phòng.
5. **Given** đơn đặt phòng đã `Cancelled` hoặc `NoShow`, **When** cố gắng khởi tạo thanh toán online, **Then** hệ thống chặn bằng lỗi nghiệp vụ rõ ràng.

---

### User Story 2 — Kiểm thử tích hợp Luồng Đặt Phòng Khách Hàng (`CustomerBookingAppService`) (Priority: P1)

Đội ngũ phát triển có thể xác minh tự động luồng chuẩn bị, tạo đơn, hủy đơn và cô lập dữ liệu khách hàng trong `CustomerBookingAppService`.

**Independent Test**: Chạy `dotnet test --filter CustomerBookingAppServiceTests` → 100% PASS.

**Acceptance Scenarios**:
1. **Given** khách sạn đang `Operating` còn phòng trống hợp lệ, **When** khách gọi `CreateAsync`, **Then** tạo thành công `Booking` với mã `BH-...`, chụp `PricingSnapshotJson` đầy đủ và tính đúng `TotalAmount`.
2. **Given** yêu cầu `CreateAsync` gửi lặp lại cùng `IdempotencyKey`, **When** gọi lần 2, **Then** trả về đúng đơn đã tạo ban đầu, không sinh đơn trùng.
3. **Given** hạng phòng đã hết phòng trống trong khoảng ngày yêu cầu, **When** gọi `CreateAsync`, **Then** hệ thống chặn đặt phòng (0% overbooking).
4. **Given** khách A tạo đơn đặt phòng, **When** khách B cố gắng gọi `GetAsync` hoặc `CancelAsync` đơn của khách A, **Then** hệ thống chặn (chống IDOR).
5. **Given** khách A hủy đơn hợp lệ thuộc gói `IsRefundable = true` trước thời hạn cutoff, **When** gọi `CancelAsync`, **Then** đơn chuyển `Cancelled` và tính đúng `CancellationRefundDueAmount` nếu đã thanh toán.

---

### User Story 3 — Kiểm thử tích hợp Quản lý Đặt phòng & Cơ sở Khách sạn (`ManagerBookingAppService` & `HotelAppService`) (Priority: P1)

Đội ngũ phát triển có thể xác minh tự động các thao tác quản trị chi nhánh và cô lập phân quyền theo khách sạn.

**Independent Test**: Chạy `dotnet test --filter "ManagerBookingAppServiceTests|HotelAppServiceTests"` → 100% PASS.

**Acceptance Scenarios**:
1. **Given** Hotel Manager được phân công khách sạn H1, **When** tạo đơn đặt phòng trực tiếp (`CreateDirectBookingAsync`) hoặc xác nhận/từ chối đơn của H1, **Then** trạng thái booking & tồn kho cập nhật chính xác.
2. **Given** đơn `Confirmed` thuộc H1, **When** Manager gọi `MarkNoShowAsync` (có và không có `WaivePenalty`), **Then** đơn chuyển `NoShow`, giải phóng phòng, tính đúng `PenaltyAmount` và ghi `StayOperationAuditLog`.
3. **Given** Hotel Manager chỉ được phân công H1, **When** cố truy cập hoặc xử lý booking thuộc H2, **Then** hệ thống ném lỗi `BookingHotel:CrossHotelOperationForbidden`.
4. **Given** quản trị viên gọi `HotelAppService`, **When** tạo mới, cập nhật, tạm ngưng (`Suspend`) và mở lại (`Resume`) khách sạn, **Then** trạng thái `HotelStatus`, mã chi nhánh duy nhất và hồ sơ tạm ngưng được lưu đúng chuẩn.

---

### User Story 4 — Kiểm thử tích hợp Các Service Cấp Chuỗi Tenant (`TenantRatePlanAppService`, `TenantOrganizationAppService`, `TenantDashboardAppService`, `TenantReportAppService`) (Priority: P2)

Đội ngũ phát triển có thể xác minh tự động toàn bộ luồng quản trị cấp chuỗi Tenant.

**Independent Test**: Chạy `dotnet test --filter TenantServicesTests` → 100% PASS.

**Acceptance Scenarios**:
1. **Given** Tenant Admin tạo gói giá chuẩn mới qua `TenantRatePlanAppService.CreateAsync`, **When** kiểm tra dữ liệu, **Then** lưu đúng chính sách hoàn hủy/ăn sáng, chặn trùng mã `Code` (case-insensitive) và cập nhật/xóa mềm đúng chuẩn.
2. **Given** Tenant Admin cập nhật hồ sơ tổ chức qua `TenantOrganizationAppService`, **When** đọc lại hồ sơ, **Then** thông tin tổ chức và giờ nhận/trả phòng mặc định được bảo toàn chính xác.
3. **Given** chuỗi Tenant có nhiều khách sạn và booking, **When** gọi `TenantDashboardAppService` và `TenantReportAppService`, **Then** trả về tổng hợp KPI và doanh thu khớp 100% dữ liệu thực tế trong CSDL (không số liệu giả).

---

### User Story 5 — Bộ Kiểm Thử Đơn Vị Angular (`*.spec.ts` với Vitest + jsdom) (Priority: P1)

Đội ngũ phát triển có thể chạy `npm test -- --watch=false` (hoặc `npx ng test --watch=false`) trong `angular/` để kiểm chứng tự động các thành phần dùng chung, bộ lọc/định dạng ngày song ngữ, route guards và các API services cốt lõi.

**Independent Test**: Chạy `npx ng test --watch=false` trong `BookingHotel/angular/` → toàn bộ test suite chạy headless PASS 100% với **0 Failed**.

**Acceptance Scenarios**:
1. **Given** `BhDatePipe` (`bh-date.pipe.spec.ts`), **When** ngôn ngữ là `vi` thì định dạng `DD/MM/YYYY` (`09/12/2026`), khi ngôn ngữ là `en` thì định dạng `MM/DD/YYYY` (`12/09/2026`), kể cả dạng `datetime` và input null/invalid.
2. **Given** `BhDateInputComponent` (`bh-date-input.component.spec.ts`), **When** mở popover chọn ngày, chọn ngày trong khoảng `[min, max]`, bấm `Clear` / `Today`, hoặc chuyển ngôn ngữ VI/EN, **Then** phát giá trị ISO `YYYY-MM-DD` đúng chuẩn và khóa các ngày ngoài phạm vi.
3. **Given** `role-guards.spec.ts`, **When** người dùng đăng nhập theo các vai trò khác nhau (`Customer`, `Receptionist`, `HotelManager`, `TenantAdmin`, `SystemAdmin`), **Then** guard cho phép đúng phân hệ được cấp quyền và chặn truy cập trái phép.
4. **Given** các HTTP Service tests (`folio.service.spec.ts`, `frontdesk.service.spec.ts`, `booking-payment.service.spec.ts`, `customer-booking.service.spec.ts`), **When** gọi các method nghiệp vụ chính (thêm dịch vụ Folio, quyết toán, No-Show preview/reinstate, khởi tạo thanh toán, tạo/hủy booking), **Then** gửi đúng HTTP method, URL endpoint và payload tới `RestService`.

---

## 3. Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: Giữ nguyên không làm hỏng bất kỳ test hiện có nào trong `BookingHotel.Domain.Tests`, `BookingHotel.Application.Tests`, và `BookingHotel.EntityFrameworkCore.Tests`.
- **FR-002**: Bổ sung bộ Integration Tests (abstract test class trong `BookingHotel.Application.Tests` + concrete `EfCore*Tests` trong `BookingHotel.EntityFrameworkCore.Tests`, tuân theo đúng pattern ABP sẵn có của dự án) cho:
  1. `BookingPaymentAppServiceTests` (luồng tiền & callback HMAC/idempotency).
  2. `CustomerBookingAppServiceTests` (tạo đơn, idempotency, hết phòng, hủy đơn, chống IDOR).
  3. `ManagerBookingAppServiceTests` (đơn trực tiếp, xác nhận/từ chối, No-Show, chống cross-hotel).
  4. `HotelAppServiceTests` (CRUD, trùng mã, tạm ngưng/kích hoạt).
  5. `TenantServicesTests` (`TenantRatePlanAppService`, `TenantOrganizationAppService`, `TenantDashboardAppService`, `TenantReportAppService`).
- **FR-003**: Cấu hình/xác minh `angular.json` và Vitest chạy sạch headless (`npx ng test --watch=false`) trên Windows mà không cần Chrome.
- **FR-004**: Tạo tối thiểu **7 file `*.spec.ts`** có giá trị kiểm chứng thực tế tại `angular/src/app/`:
  1. `shared/pipes/bh-date.pipe.spec.ts`
  2. `shared/components/date-input/bh-date-input.component.spec.ts`
  3. `shared/components/searchable-select/bh-searchable-select.component.spec.ts`
  4. `admin/guards/role-guards.spec.ts`
  5. `admin/services/folio/folio.service.spec.ts`
  6. `admin/services/frontdesk/frontdesk.service.spec.ts`
  7. `public/services/booking-payment.service.spec.ts` (kèm test cho `customer-booking.service.spec.ts`)
- **FR-005**: Mọi test phải độc lập, xác định (*deterministic*, không phụ thuộc mạng ngoài, không phụ thuộc ngày giờ hệ thống ngẫu nhiên gây flaky).

---

## 4. Success Criteria *(mandatory)*

- **SC-001**: `dotnet test test/BookingHotel.Domain.Tests/BookingHotel.Domain.Tests.csproj` đạt **100% PASS**.
- **SC-002**: `dotnet test test/BookingHotel.EntityFrameworkCore.Tests/BookingHotel.EntityFrameworkCore.Tests.csproj` (bao gồm toàn bộ test cũ + 5 bộ Integration Tests mới) đạt **100% PASS** (0 Failed).
- **SC-003**: `npx ng test --watch=false` trong `BookingHotel/angular/` chạy thành công với **≥ 7 file `*.spec.ts`** và **100% PASS** (0 Failed).
- **SC-004**: `npx ngc -p tsconfig.app.json --noEmit` vẫn giữ **0 Errors** (các file `*.spec.ts` không gây lỗi biên dịch app).

---

## 5. Clarifications (Resolved — 2026-12-09)

- **Q1 — Chiến lược Backend Tests**: Sử dụng **ABP EF Core SQLite In-Memory** (`BookingHotel.Application.Tests` abstract test classes + `BookingHotel.EntityFrameworkCore.Tests` concrete `EfCore*Tests`) để test thật toàn bộ Repository, UnitOfWork, khóa đồng thời và nghiệp vụ mà không cần SQL Server ngoài.
- **Q2 — Phạm vi Angular Unit Tests (`*.spec.ts`)**: Tập trung bộ lõi **8 file `*.spec.ts`** chạy headless bằng **Vitest + jsdom**: `BhDatePipe`, `BhDateInputComponent`, `BhSearchableSelectComponent`, `role-guards`, và 4 HTTP Services cốt lõi (`FolioService`, `FrontdeskService`, `BookingPaymentService`, `CustomerBookingService`).

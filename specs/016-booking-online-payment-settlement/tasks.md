# Danh Sách Tác Vụ Triển Khai: Thanh Toán Đặt Phòng Trực Tuyến & Xác Nhận Thu Tiền Quầy Lễ Tân (RM-015)

**Đầu vào**: Tài liệu thiết kế từ `BookingHotel/specs/016-booking-online-payment-settlement/` (`spec.md`, `plan.md`, `data-model.md`, `contracts/booking-payment-api.md`)  
**Tiền đề**: Đã hoàn tất đặc tả, làm rõ và kế hoạch kỹ thuật.

**Quy ước**:
- `[P]` = Có thể chạy song song (tệp độc lập, không phụ thuộc lẫn nhau).
- `[US1]` / `[US2]` / `[US3]` / `[US4]` = Gắn với Câu chuyện người dùng trong `spec.md`.

---

## Giai Đoạn 1: Nền Tảng Domain, EF Core & Song Ngữ (Foundational)

**Mục tiêu**: Xây dựng đầy đủ thực thể `PaymentTransaction`, enum thanh toán, dịch vụ domain cốt lõi, EF Core migration và toàn bộ khóa dịch song ngữ VI/EN trước khi triển khai các User Stories.

- [x] T001 [P] Tạo enum thanh toán `PaymentChannel`, `PaymentMethod`, `PaymentTransactionStatus` trong `BookingHotel/src/BookingHotel.Domain.Shared/Payments/PaymentEnums.cs`
- [x] T002 [P] Tạo thực thể `PaymentTransaction` (`FullAuditedAggregateRoot<Guid>`, `IMultiTenant`) trong `BookingHotel/src/BookingHotel.Domain/Payments/PaymentTransaction.cs`
- [x] T003 Tạo dịch vụ miền `BookingPaymentDomainService` (tính số tiền cần thu từ `Booking`, kiểm tra điều kiện khởi tạo thanh toán online & thu tiền tại quầy, áp dụng kết quả `Paid`/`PartiallyPaid` + chuyển `PendingPayment -> Confirmed`, sinh `TransactionCode`, hủy pending transactions) trong `BookingHotel/src/BookingHotel.Domain/Payments/BookingPaymentDomainService.cs`
- [x] T004 [P] Mở rộng `FrontdeskStayDomainService.ValidateCanCancel` cho phép hủy đơn ở trạng thái `BookingStatus.PendingPayment` trong `BookingHotel/src/BookingHotel.Domain/Bookings/FrontdeskStayDomainService.cs`
- [x] T005 Cấu hình `DbSet<PaymentTransaction>` và bảng `AppPaymentTransactions` (ràng buộc độ dài, `decimal(18,2)`, FK tới `AppBookings`, các index gồm unique `TransactionCode`) trong `BookingHotel/src/BookingHotel.EntityFrameworkCore/EntityFrameworkCore/BookingHotelDbContext.cs`
- [x] T006 Tạo EF Core migration `Add_Booking_Payment_Transactions` và cập nhật CSDL SQL Server bằng `dotnet ef database update`
- [x] T007 [P] Bổ sung đầy đủ khóa dịch tiếng Việt (`Frontdesk:BookingStatus_8`, `Manager:Booking:Status_PendingPayment`, `Payment:*`, `Frontdesk:MarkPaid*`, lỗi nghiệp vụ `BookingHotel:*`) vào `BookingHotel/src/BookingHotel.Domain.Shared/Localization/BookingHotel/vi.json`
- [x] T008 [P] Đồng bộ 100% khóa dịch tiếng Anh tương ứng vào `BookingHotel/src/BookingHotel.Domain.Shared/Localization/BookingHotel/en.json`

**Mốc kiểm tra**: `BookingHotel.Domain` & `BookingHotel.EntityFrameworkCore` biên dịch thành công, bảng `AppPaymentTransactions` đã có trong SQL Server.

---

## Giai Đoạn 2: Câu Chuyện Người Dùng 1 — Khách Hàng Thanh Toán Đặt Phòng Trực Tuyến (Ưu tiên: P1) 🎯 MVP

**Mục tiêu**: Khách hàng bấm **Thanh toán ngay** từ `/booking/confirmation/:id` hoặc `/my-bookings` → hoàn tất thanh toán qua VNPay Sandbox hoặc Cổng mô phỏng nội bộ có ký `HMAC-SHA512` → trang `/booking/payment/return` xác thực chữ ký & tự động cập nhật `PaymentStatus = Paid`, `BookingStatus = Confirmed`.

### Backend — Thanh toán trực tuyến
- [x] T009 [P] [US1] Tạo các DTO thanh toán (`BookingPaymentTransactionDto`, `InitiateBookingPaymentDto`, `InitiateBookingPaymentResultDto`, `CompleteSimulatedPaymentDto`, `CompleteSimulatedPaymentResultDto`, `VerifyPaymentReturnDto`, `VerifyPaymentReturnResultDto`, `VnPayIpnResponseDto`) và `IBookingPaymentAppService` trong `BookingHotel/src/BookingHotel.Application.Contracts/Payments/BookingPaymentDtos.cs` và `IBookingPaymentAppService.cs`
- [x] T010 [P] [US1] Tạo `VnPayOptions` và `VnPaySignatureHelper` (ký & xác thực `HMAC-SHA512` chuẩn VNPay v2.1.0 + Simulated Checkout) trong `BookingHotel/src/BookingHotel.Application/Payments/VnPayOptions.cs` và `VnPaySignatureHelper.cs`
- [x] T011 [US1] Đăng ký `Configure<VnPayOptions>` trong `BookingHotel/src/BookingHotel.Application/BookingHotelApplicationModule.cs` và thêm section `VnPay` mặc định an toàn vào `BookingHotel/src/BookingHotel.HttpApi.Host/appsettings.json`
- [x] T012 [US1] Triển khai `BookingPaymentAppService` (`InitiateOnlinePaymentAsync`, `CompleteSimulatedPaymentAsync`, `VerifyReturnAsync`, `HandleVnPayIpnAsync`, `GetByBookingAsync` kèm khóa chống race condition, idempotency và multi-tenant handling) trong `BookingHotel/src/BookingHotel.Application/Payments/BookingPaymentAppService.cs`
- [x] T013 [US1] Tạo `BookingPaymentController` (`/api/app/booking-payments`: `initiate`, `simulated-complete`, `verify-return`, `vnpay-ipn`, `by-booking/{bookingId}`) trong `BookingHotel/src/BookingHotel.HttpApi/Controllers/Payments/BookingPaymentController.cs`

### Frontend — Customer Payment Portal
- [x] T014 [P] [US1] Cập nhật model thanh toán trong `BookingHotel/angular/src/app/public/models/customer-booking.models.ts` và tạo `BookingPaymentService` trong `BookingHotel/angular/src/app/public/services/booking-payment.service.ts`
- [x] T015 [P] [US1] Xây dựng màn hình Cổng thanh toán mô phỏng nội bộ (`SimulatedPaymentGatewayComponent` — chọn phương thức ATM/Thẻ/QR Pay và 3 hành động Thành công / Thất bại / Hủy) tại `BookingHotel/angular/src/app/public/booking/simulated-payment-gateway/simulated-payment-gateway.component.{ts,html,scss}`
- [x] T016 [P] [US1] Xây dựng trang Kết quả thanh toán (`BookingPaymentReturnComponent` — gọi `verify-return`, hiển thị Thành công/Thất bại/Hủy, mã giao dịch, số tiền, nút quay lại đơn / thử lại) tại `BookingHotel/angular/src/app/public/booking/booking-payment-return/booking-payment-return.component.{ts,html,scss}`
- [x] T017 [US1] Đăng ký route `/booking/payment/simulated` và `/booking/payment/return` trong `BookingHotel/angular/src/app/app.routes.ts`
- [x] T018 [US1] Bổ sung khung CTA **Thanh toán ngay** (khi `PendingPayment` & `Unpaid`) vào trang xác nhận đơn tại `BookingHotel/angular/src/app/public/booking/booking-confirmation/booking-confirmation.component.{ts,html,scss}` và danh sách đơn tại `BookingHotel/angular/src/app/public/booking/my-bookings/my-bookings.component.{ts,html,scss}`

**Mốc kiểm tra**: Khách hàng đặt gói *Thanh toán trước* → bấm **Thanh toán ngay** → hoàn tất thanh toán → tự động chuyển `Paid` & `Confirmed`.

---

## Giai Đoạn 3: Câu Chuyện Người Dùng 2 & 3 — Nhãn Chờ Thanh Toán, Xác Nhận Đã Thu Tiền & Hủy Đơn Bên Lễ Tân (Ưu tiên: P1–P2)

**Mục tiêu**: Lễ tân nhìn rõ nhãn & bộ lọc **Chờ thanh toán**, có nút **Xác nhận đã thu tiền** (cho mọi đơn chưa thanh toán đủ, tự chuyển `PendingPayment -> Confirmed` + `Paid`) và nút **Hủy đơn** cho `PendingPayment` (bắt buộc nhập lý do, hủy luôn pending transactions); Quản lý khách sạn hiển thị đúng nhãn `PendingPayment`.

### Backend — Quầy Lễ tân
- [x] T019 [P] [US2] Bổ sung `MarkFrontdeskBookingPaidDto` và danh sách `PaymentTransactions` vào `FrontdeskReservationDetailDto` trong `BookingHotel/src/BookingHotel.Application.Contracts/Frontdesk/FrontdeskDtos.cs` và thêm `MarkPaidAsync` vào `IFrontdeskReservationAppService.cs`
- [x] T020 [US2] [US3] Cập nhật `FrontdeskReservationAppService`: triển khai `MarkPaidAsync` (tạo `PaymentTransaction` thủ công, cập nhật `Paid`, tự động chuyển `PendingPayment -> Confirmed`, hủy các `Pending` tx cũ), cập nhật `CancelAsync` hủy các `Pending` tx khi hủy đơn `PendingPayment`, và ưu tiên sắp xếp `PendingPayment` trong `GetListAsync` tại `BookingHotel/src/BookingHotel.Application/Frontdesk/FrontdeskReservationAppService.cs`
- [x] T021 [US2] Thêm endpoint `POST {id}/mark-paid` vào `BookingHotel/src/BookingHotel.HttpApi/Controllers/Frontdesk/FrontdeskReservationController.cs`

### Frontend — Quầy Lễ tân & Quản lý khách sạn
- [x] T022 [P] [US2] Cập nhật `BookingStatus.PendingPayment = 8`, `PaymentMethod`, `FrontdeskPaymentTransactionDto` và phương thức `markPaid()` trong `BookingHotel/angular/src/app/admin/services/frontdesk/frontdesk.service.ts`
- [x] T023 [P] [US2] Cập nhật `BookingStatus.PendingPayment = 8` và nhãn hiển thị trạng thái `PendingPayment` trong `BookingHotel/angular/src/app/admin/services/manager/manager-booking.service.ts`, `booking-list.component.ts` và `booking-detail-modal.component.ts`
- [x] T024 [US2] [US3] Cập nhật `BookingHotel/angular/src/app/admin/frontdesk/reservations/frontdesk-reservations.component.{ts,html,scss}`:
  - Thêm `PendingPayment` vào bộ lọc trạng thái và màu badge (`warning`).
  - Thêm nút & modal **Xác nhận đã thu tiền** (chọn Tiền mặt / Chuyển khoản / Thẻ POS, nhập mã tham chiếu & ghi chú) cho mọi đơn đang hiệu lực có `paymentStatus !== Paid`.
  - Mở khóa nút **Hủy đơn** cho đơn `PendingPayment`.

**Mốc kiểm tra**: Lễ tân thấy rõ badge **Chờ thanh toán**, bấm **Xác nhận đã thu tiền** → đơn chuyển ngay `Paid` + `Confirmed` và hiện nút **Gán phòng** & **Check-in**; hoặc bấm **Hủy đơn** có lý do → chuyển `Cancelled`.

---

## Giai Đoạn 4: Câu Chuyện Người Dùng 4 — Lịch Sử Giao Dịch Thanh Toán (Ưu tiên: P3)

**Mục tiêu**: Hiển thị lịch sử giao dịch thanh toán (mã giao dịch, kênh/phương thức, số tiền, trạng thái, thời gian) trong chi tiết đơn của cả Khách hàng và Lễ tân.

- [x] T025 [P] [US4] Bổ sung `PaymentTransactions` vào `CustomerBookingDetailDto` trong `BookingHotel/src/BookingHotel.Application.Contracts/PublicBookings/CustomerBookingDtos.cs` và nạp từ bảng `AppPaymentTransactions` trong `BookingHotel/src/BookingHotel.Application/PublicBookings/CustomerBookingAppService.cs`
- [x] T026 [P] [US4] Hiển thị phần **Lịch sử thanh toán** trong `booking-confirmation.component.html`, modal chi tiết `my-bookings.component.html` và Drawer chi tiết `frontdesk-reservations.component.html`

---

## Giai Đoạn 5: Kiểm Thử, Biên Dịch & Hoàn Thiện (Polish & Verification)

- [x] T027 [P] Viết unit test toàn diện `BookingPaymentDomainServiceTests` (tính số tiền, thanh toán đủ/đặt cọc, idempotency, từ chối sai số tiền/đã thanh toán, thu tiền tại quầy cho `PendingPayment` và `PayAtHotel`, hủy pending tx) tại `BookingHotel/test/BookingHotel.Domain.Tests/Bookings/BookingPaymentDomainServiceTests.cs`
- [x] T028 [P] Bổ sung test case hủy đơn `PendingPayment` vào `BookingHotel/test/BookingHotel.Domain.Tests/Bookings/FrontdeskStayDomainServiceTests.cs` (hoặc trong `BookingPaymentDomainServiceTests.cs`)
- [x] T029 Biên dịch Backend (`dotnet build ... -m:1 -nr:false`), chạy toàn bộ unit tests liên quan (`dotnet test`), kiểm tra kiểu & template Angular (`.\node_modules\.bin\ngc -p tsconfig.app.json --noEmit`), và khởi động lại `BookingHotel.HttpApi.Host` kiểm tra `/health-status`
- [x] T030 Cập nhật trạng thái `RM-015` sang `xong` kèm kết quả kiểm thử trong `docs/roadmap.md`

---

## Tóm Tắt Quy Mô
- **Tổng số tác vụ**: 30 tác vụ (`T001` – `T030`) chia theo 5 giai đoạn.
- **MVP nhanh (US1 + US2)**: `T001`–`T024` giải quyết trọn vẹn thanh toán online tự động chuyển `Paid`/`Confirmed` + nhãn **Chờ thanh toán**, **Xác nhận đã thu tiền** & **Hủy đơn** bên Lễ tân.

# Danh Sách Tác Vụ Triển Khai: Đặt Phòng Khách Hàng (RM-014 / `015-customer-booking-checkout`)

**Đầu vào**: Tài liệu thiết kế tại `BookingHotel/specs/015-customer-booking-checkout/` (`spec.md`, `plan.md`, `research.md`, `data-model.md`, `contracts/customer-booking-api.md`, `quickstart.md`)  
**Điều kiện tiên quyết**: Đã hoàn tất `/speckit.specify`, `/speckit.clarify` (6/6 quyết định đã chốt) và `/speckit.plan` (11/11 cổng Hiến pháp PASS).  
**Tổ chức**: Chia theo từng User Story (`US1` → `US4`) để triển khai và kiểm thử độc lập từng bước.

## Quy Ước Định Dạng: `[ID] [P?] [Story?] Mô tả kèm đường dẫn tệp`

- **[P]**: Có thể thực hiện song song (khác tệp, không phụ thuộc tác vụ chưa hoàn thành)
- **[US1..US4]**: Gắn với User Story tương ứng trong `spec.md`
- Mọi đường dẫn dưới đây tính từ thư mục gốc `BookingHotel/`

---

## Phase 1: Chuẩn Bị & Bản Địa Hóa (Setup)

**Mục tiêu**: Mở rộng enum trạng thái/chính sách thanh toán và bổ sung đầy đủ bộ từ khóa bản địa hóa song ngữ Việt – Anh (cấm tuyệt đối fixed text).

- [ ] T001 Mở rộng `BookingStatus` (thêm `PendingPayment = 8`, giữ nguyên giá trị 1..7) và tạo enum `BookingPaymentPolicy` (`PayAtHotel = 1`, `PayOnline = 2`, `PayDeposit = 3`, `PayFullAmount = 4`) trong `src/BookingHotel.Domain.Shared/Bookings/BookingEnums.cs`
- [ ] T002 [P] Bổ sung toàn bộ khóa ngôn ngữ tiếng Việt `CustomerBooking:*` (nhãn form người đặt, khách từng phòng, yêu cầu đặc biệt + lưu ý không đảm bảo, bước Review, checkbox điều khoản, trạng thái đơn/thanh toán, hướng dẫn thanh toán, trang Confirmation, My Bookings, nội dung email xác nhận và mã lỗi) vào `src/BookingHotel.Domain.Shared/Localization/BookingHotel/vi.json`
- [ ] T003 [P] Bổ sung toàn bộ khóa ngôn ngữ tiếng Anh tương ứng 1:1 `CustomerBooking:*` vào `src/BookingHotel.Domain.Shared/Localization/BookingHotel/en.json`

---

## Phase 2: Nền Tảng Dữ Liệu & Nghiệp Vụ Dùng Chung (Foundational — BLOCKING)

**Mục tiêu**: Hoàn thiện lược đồ CSDL, migration, tính tồn kho chính xác theo `RoomsCount` & `PendingPayment`, Domain Service và bộ hợp đồng DTO/Interface làm nền cho toàn bộ User Story.

**⚠️ QUAN TRỌNG**: Các User Story chỉ bắt đầu sau khi Phase 2 hoàn tất.

- [ ] T004 [P] Tạo thực thể `BookingRoomGuest` (kế thừa `FullAuditedEntity<Guid>, IMultiTenant` với `BookingId`, `RoomIndex` 1..10, `GuestFullName` MaxLength 128 bắt buộc, `GuestNationality` MaxLength 128 nullable, `GuestContactInfo` MaxLength 128 nullable, `IsSameAsBooker` mặc định `true`) tại `src/BookingHotel.Domain/Bookings/BookingRoomGuest.cs`
- [ ] T005 Mở rộng thực thể `Booking` thêm các thuộc tính tương thích ngược (`RatePlanId`, `RatePlanCode` MaxLength 32, `RatePlanName` MaxLength 128, `RoomsCount` default 1, `AdultsCount` default 2, `ChildrenCount` default 0, `BookerCountry` MaxLength 128, `IsBookingForSomeoneElse` default false, `PaymentPolicy` default `PayAtHotel`, `ExpectedPaymentAmount` Precision 18,2, `IdempotencyKey` MaxLength 64, `PricingSnapshotJson` MaxLength 4000, `ICollection<BookingRoomGuest> RoomGuests`) tại `src/BookingHotel.Domain/Bookings/Booking.cs`
- [ ] T006 Cấu hình Fluent API cho các cột mới trên `Booking` (bao gồm index `IX_AppBookings_GuestId_CreationTime` và unique index lọc `UX_AppBookings_Guest_IdempotencyKey`), thêm `DbSet<BookingRoomGuest> BookingRoomGuests` và bảng `AppBookingRoomGuests` (quan hệ Cascade với `Booking`, unique index `IX_AppBookingRoomGuests_Booking_RoomIndex`) tại `src/BookingHotel.EntityFrameworkCore/EntityFrameworkCore/BookingHotelDbContext.cs`
- [ ] T007 Tạo và áp dụng EF Core Code-First Migration `Add_Customer_Booking_Checkout_Fields_And_RoomGuests` thông qua `BookingHotel.EntityFrameworkCore` và `BookingHotel.DbMigrator`
- [ ] T008 [P] Cập nhật logic tính số phòng khả dụng để cộng dồn `Math.Max(1, b.RoomsCount)` và tính cả các đơn đang ở trạng thái `BookingStatus.PendingPayment` tại `src/BookingHotel.Domain/PublicHotels/PublicHotelDiscoveryDomainService.cs` và `src/BookingHotel.Application/PublicHotels/PublicHotelAppService.cs`
- [ ] T009 [P] Tạo `CustomerBookingDomainService` (chuẩn hóa & kiểm tra danh sách `BookingRoomGuest` theo quy tắc Phòng 1 bắt buộc / Phòng 2..N tùy chọn tự mặc định; tính `ExpectedPaymentAmount` với `PayDeposit` mặc định 30% làm tròn 1.000 VNĐ; xác định `BookingStatus` ban đầu `PendingConfirmation` vs `PendingPayment`; ghép chuỗi `SpecialRequests`; sinh `BookingCode` duy nhất) tại `src/BookingHotel.Domain/Bookings/CustomerBookingDomainService.cs`
- [ ] T010 [P] Tạo đầy đủ DTOs kèm DataAnnotations validation (`PrepareCustomerBookingInput`, `CustomerBookingCheckoutContextDto`, `CreateCustomerBookingInput`, `BookerInfoInput`, `BookingRoomGuestInput`, `BookingSpecialRequestsInput`, `CustomerBookingDetailDto`, `CustomerBookingSummaryDto`, `GetMyBookingsInput`) tại `src/BookingHotel.Application.Contracts/PublicBookings/Dtos/CustomerBookingDtos.cs`
- [ ] T011 [P] Tạo interface `ICustomerBookingAppService` (`PrepareAsync`, `CreateAsync`, `GetMyBookingsAsync`, `GetDetailAsync`) tại `src/BookingHotel.Application.Contracts/PublicBookings/ICustomerBookingAppService.cs`

**Điểm kiểm tra (Checkpoint)**: Backend build thành công, migration đã áp dụng vào SQL Server, Domain & Contracts sẵn sàng cho các User Story.

---

## Phase 3: User Story 1 — Nhập Thông Tin Đặt Phòng Cho Một Hoặc Nhiều Phòng (Priority: P1) 🎯 MVP

**Mục tiêu**: Khách hàng đi từ Trang Chi Tiết Khách Sạn sang trang `/booking` (bắt buộc đăng nhập, bảo toàn lựa chọn phòng qua bước đăng nhập), thấy sẵn thông tin người đặt được điền tự động, khai báo đặt hộ & khách từng phòng (Phòng 1..N) và nhập Yêu cầu đặc biệt kèm lưu ý không đảm bảo — chưa tạo Booking.

**Kiểm thử độc lập**: Chuyển từ `/hotels/:id` sang `/booking` khi chưa đăng nhập → đăng nhập xong quay thẳng về `/booking` đúng phòng/gói giá → điền đơn 1 phòng & 2 phòng → kiểm tra validation & lưu ý yêu cầu đặc biệt → chuyển bước Review mà DB chưa phát sinh bản ghi Booking.

- [ ] T012 [US1] Triển khai `PrepareAsync` trong `CustomerBookingAppService` (tắt `IMultiTenant` để xác thực khách sạn `Operating`, phòng trống, CTA/CTD, giá hiện hành qua `PublicHotelDiscoveryDomainService` và điền sẵn `PrefillBooker` từ `IdentityUser` đang đăng nhập) tại `src/BookingHotel.Application/PublicBookings/CustomerBookingAppService.cs`
- [ ] T013 [US1] Tạo `CustomerBookingController` với route `/api/app/customer-bookings`, thuộc tính `[Authorize]` và endpoint `POST prepare` tại `src/BookingHotel.HttpApi/Controllers/PublicBookings/CustomerBookingController.cs`
- [ ] T014 [P] [US1] Tạo bộ TypeScript models khớp 100% Backend DTOs (`PrepareCustomerBookingInput`, `CustomerBookingCheckoutContextDto`, `CreateCustomerBookingInput`, `CustomerBookingDetailDto`, `CustomerBookingSummaryDto`, `BookingPaymentPolicy`, `BookingStatus`, `PaymentStatus`) tại `angular/src/app/public/models/customer-booking.models.ts`
- [ ] T015 [P] [US1] Tạo `CustomerBookingService` gọi REST API `/api/app/customer-bookings` qua `RestService` tại `angular/src/app/public/services/customer-booking.service.ts`
- [ ] T016 [P] [US1] Tạo `BookingCheckoutSessionService` (lưu/đọc/xóa thông số lựa chọn lưu trú trên `sessionStorage`) tại `angular/src/app/public/services/booking-checkout-session.service.ts` và tạo `customerAuthGuard` (chuyển hướng `/auth/login?returnUrl=...` khi chưa đăng nhập) tại `angular/src/app/auth/guards/customer-auth.guard.ts`
- [ ] T017 [US1] Kết nối nút "Tiếp tục đặt phòng" trong modal Tóm tắt lựa chọn lưu trú của Trang Chi Tiết Khách Sạn để lưu phiên vào `BookingCheckoutSessionService` và điều hướng sang `/booking` tại `angular/src/app/public/hotels/hotel-detail/hotel-detail.component.ts` và `angular/src/app/public/hotels/hotel-detail/hotel-detail.component.html`
- [ ] T018 [US1] Xây dựng `BookingCheckoutComponent` (Bước 5 — Biểu mẫu Thông tin người đặt tự điền sẵn, tùy chọn đặt cho người khác, khai báo động khách lưu trú theo từng phòng Phòng 1..N theo quy tắc FR-006, Yêu cầu đặc biệt kèm lưu ý không mặc nhiên đảm bảo, khung tóm tắt giá cố định cột phải theo Concept Đỏ sẫm `#990000` & Đen `#000000`, dấu sao đỏ `*` không in đậm) tại `angular/src/app/public/booking/booking-checkout/booking-checkout.component.ts`, `booking-checkout.component.html`, `booking-checkout.component.scss`

**Điểm kiểm tra (Checkpoint)**: US1 hoạt động độc lập, giữ phiên qua đăng nhập, validate chính xác đơn 1 phòng & nhiều phòng.

---

## Phase 4: User Story 2 — Kiểm Tra Thông Tin Đặt Phòng & Xác Nhận Chính Sách (Priority: P1)

**Mục tiêu**: Cung cấp bước Kiểm tra thông tin đặt phòng (Booking Review) hiển thị toàn bộ thông tin trước khi tạo đơn, cho phép quay lại sửa không mất dữ liệu và chặn xác nhận nếu chưa tick đồng ý điều khoản + chính sách hủy/thanh toán.

**Kiểm thử độc lập**: Hoàn tất US1 → nhấn Tiếp tục sang bước Review → kiểm tra đầy đủ thông tin & bảng giá từng đêm → nhấn Quay lại chỉnh sửa thấy dữ liệu giữ nguyên → xác nhận nút Xác nhận đặt phòng bị chặn khi chưa tick đủ 2 checkbox chính sách.

- [ ] T019 [US2] Bổ sung thanh bước tiến trình (*Stepper*: Thông tin đặt phòng → Kiểm tra & Xác nhận → Hoàn tất) và giao diện Bước 6 (**Booking Review**) hiển thị đầy đủ người đặt, khách từng phòng, yêu cầu đặc biệt (kèm lưu ý), bảng phân tách giá từng đêm, thuế/phí, tổng tiền, chính sách hủy & thanh toán trong `angular/src/app/public/booking/booking-checkout/booking-checkout.component.html` và `booking-checkout.component.scss`
- [ ] T020 [US2] Triển khai chuyển đổi giữa bước Information ↔ Review giữ nguyên toàn bộ trạng thái Reactive Form (`goToReview()`, `backToInformation()`) trong `angular/src/app/public/booking/booking-checkout/booking-checkout.component.ts`
- [ ] T021 [US2] Bổ sung 2 checkbox bắt buộc (Đồng ý điều khoản đặt phòng & Xác nhận chính sách hủy và thanh toán) cùng cảnh báo validation khi khách nhấn Xác nhận mà chưa tick đủ trong `angular/src/app/public/booking/booking-checkout/booking-checkout.component.ts` và `booking-checkout.component.html`

**Điểm kiểm tra (Checkpoint)**: Bước Booking Review hoàn chỉnh, đảm bảo không tạo Booking trước khi khách rà soát và đồng ý chính sách.

---

## Phase 5: User Story 3 — Tạo Đơn Chuẩn Xác, Chống Đặt Trùng Phòng Cuối & Chính Sách Thanh Toán (Priority: P1)

**Mục tiêu**: Triển khai quy trình 6 bước tạo Booking tại Backend với khóa đồng thời chống overbooking phòng cuối, chống gửi trùng bằng `IdempotencyKey`, xử lý đủ 4 chính sách thanh toán (`PayAtHotel`, `PayOnline`, `PayDeposit` 30%, `PayFullAmount`), và kiểm thử tự động chặt chẽ.

**Kiểm thử độc lập**: Xác nhận đơn `PayAtHotel` (kiểm tra `BookingStatus = PendingConfirmation`, `PaymentStatus = Unpaid`), đơn `PayDeposit` (`PendingPayment`, `ExpectedPaymentAmount = 30%` làm tròn 1.000 VNĐ), gửi trùng `IdempotencyKey`, và chạy 2 yêu cầu đồng thời cho phòng cuối cùng đảm bảo 0 overbooking.

- [ ] T022 [US3] Triển khai `CreateAsync` (6 bước xác thực Backend-Authoritative: kiểm tra `IdempotencyKey`, khóa đồng thời theo `(HotelId, RoomTypeId)` dùng `sp_getapplock` trên SQL Server / `SemaphoreSlim` fallback trên InMemory, kiểm tra lại phòng trống + CTA/CTD + tính lại giá chuẩn, phát hiện đổi giá `PriceChangedDuringCheckout`, lưu `Booking` + `BookingRoomGuest` với `TenantId = hotel.TenantId`, ghi `PricingSnapshotJson`, gán `PaymentStatus = Unpaid` & `BookingStatus` theo `PaymentPolicy`) tại `src/BookingHotel.Application/PublicBookings/CustomerBookingAppService.cs`
- [ ] T023 [US3] Expose endpoint `POST /api/app/customer-bookings` nhận `CreateCustomerBookingInput` trả về `CustomerBookingDetailDto` tại `src/BookingHotel.HttpApi/Controllers/PublicBookings/CustomerBookingController.cs`
- [ ] T024 [US3] Kết nối nút "Xác nhận đặt phòng" trên `BookingCheckoutComponent` sinh `idempotencyKey` (UUID), gọi `customerBookingService.create(...)`, xử lý trạng thái loading chống nhấn đúp, hiển thị hộp thoại/cảnh báo thân thiện khi gặp lỗi hết phòng hoặc giá thay đổi (tự động tải lại giá mới để khách xác nhận lại), và xóa phiên checkout + chuyển sang `/booking/confirmation/:id` khi thành công tại `angular/src/app/public/booking/booking-checkout/booking-checkout.component.ts` và `booking-checkout.component.html`
- [ ] T025 [P] [US3] Viết Unit Test kiểm chứng `CustomerBookingDomainService` (quy tắc khách Phòng 1..N, tính cọc 30% làm tròn 1.000 VNĐ, gán trạng thái theo 4 Payment Policy, sinh `BookingCode`, tính phòng trống với `RoomsCount > 1` & `PendingPayment`) tại `test/BookingHotel.Domain.Tests/Bookings/CustomerBookingDomainServiceTests.cs`
- [ ] T026 [US3] Viết Integration Test cho `CustomerBookingAppService` (kiểm tra tạo đơn `PayAtHotel`, tạo đơn `PendingPayment`, từ chối khi giá thay đổi, chống gửi trùng `IdempotencyKey`, và kiểm thử đồng thời 2 request tranh phòng cuối cùng bảo đảm 0 overbooking) tại `test/BookingHotel.Application.Tests/PublicBookings/CustomerBookingAppServiceTests.cs`

**Điểm kiểm tra (Checkpoint)**: Toàn bộ logic tạo đơn, chống overbooking, tính giá Backend-Authoritative và kiểm thử tự động PASS 100%.

---

## Phase 6: User Story 4 — Xác Nhận Đặt Phòng, Gửi Email & My Bookings (Priority: P2)

**Mục tiêu**: Hiển thị trang Xác nhận đặt phòng đầy đủ 9 hạng mục, gửi email xác nhận song ngữ (không làm lỗi đơn khi SMTP sự cố), đồng thời cung cấp trang **My Bookings** (danh sách có lọc trạng thái + xem chi tiết chỉ đọc) và đồng bộ ngay về phân hệ Lễ tân.

**Kiểm thử độc lập**: Hoàn tất đặt phòng → kiểm tra đủ 9 hạng mục trên `/booking/confirmation/:id` → xác nhận email được gọi gửi qua `IEmailSender` → mở `/my-bookings` lọc trạng thái & xem chi tiết đơn → kiểm tra đơn xuất hiện ngay bên Lễ tân `/frontdesk/reservations`.

- [ ] T027 [P] [US4] Tạo `BookingConfirmationEmailBuilder` dựng nội dung HTML email xác nhận đặt phòng song ngữ Việt – Anh (dùng tên thương hiệu `Booking Hotel` viết cách rời, hiển thị Mã đặt phòng, tên khách sạn, phòng & gói giá, ngày nhận–trả phòng, tổng tiền, trạng thái thanh toán & chính sách) tại `src/BookingHotel.Application/PublicBookings/BookingConfirmationEmailBuilder.cs`
- [ ] T028 [US4] Tích hợp gửi email xác nhận qua `IEmailSender` trong khối `try/catch` (ghi log lỗi mà không rollback đơn) sau khi commit tạo Booking, đồng thời triển khai `GetMyBookingsAsync` (lọc theo `BookingStatus`, phân trang, chỉ lấy đơn của `CurrentUser.GetId()`) và `GetDetailAsync` (kiểm tra quyền sở hữu `b.GuestId == CurrentUser.GetId()`) tại `src/BookingHotel.Application/PublicBookings/CustomerBookingAppService.cs`
- [ ] T029 [US4] Expose 2 endpoint `GET /api/app/customer-bookings/my` và `GET /api/app/customer-bookings/{id:guid}` tại `src/BookingHotel.HttpApi/Controllers/PublicBookings/CustomerBookingController.cs`
- [ ] T030 [P] [US4] Xây dựng trang **Booking Confirmation** (`/booking/confirmation/:id`) hiển thị đầy đủ: Mã đặt phòng (`BookingCode`), Tên khách sạn, Phòng & Gói giá, Ngày Check-in/Check-out, Thông tin người đặt & khách từng phòng, Yêu cầu đặc biệt, Tổng tiền, `PaymentStatus`, `BookingStatus`, hướng dẫn thanh toán (nếu `PendingPayment`), chính sách nhận/trả phòng và nút điều hướng sang **My Bookings** / Trang chủ tại `angular/src/app/public/booking/booking-confirmation/booking-confirmation.component.ts`, `booking-confirmation.component.html`, `booking-confirmation.component.scss`
- [ ] T031 [P] [US4] Xây dựng trang **My Bookings** (`/my-bookings`) gồm bộ lọc theo `BookingStatus`, danh sách thẻ đơn đặt phòng phân trang, trạng thái rỗng chuẩn `bh-empty-state`, và modal/drawer **Xem chi tiết đơn đặt phòng (chỉ đọc)** hiển thị đầy đủ chi tiết giá từng đêm, khách từng phòng & yêu cầu đặc biệt tại `angular/src/app/public/booking/my-bookings/my-bookings.component.ts`, `my-bookings.component.html`, `my-bookings.component.scss`
- [ ] T032 [US4] Đăng ký 3 route `/booking`, `/booking/confirmation/:id`, `/my-bookings` (đều gắn `customerAuthGuard` bên trong `CustomerLayoutComponent`) tại `angular/src/app/app.routes.ts`
- [ ] T033 [US4] Bổ sung liên kết "Đơn đặt phòng của tôi" (`/my-bookings`) vào menu tài khoản (User Dropdown) và Mobile Drawer khi khách đã đăng nhập tại `angular/src/app/layout/customer/customer-layout.component.html`
- [ ] T034 [US4] Bổ sung test trong `CustomerBookingAppServiceTests.cs` xác minh `GetMyBookingsAsync`, `GetDetailAsync` (chống IDOR xem trộm đơn người khác), gửi email lỗi không làm hỏng Booking và kiểm tra đơn xuất hiện đúng `TenantId` của khách sạn tại `test/BookingHotel.Application.Tests/PublicBookings/CustomerBookingAppServiceTests.cs`

**Điểm kiểm tra (Checkpoint)**: Toàn bộ hành trình Bước 5 → Bước 9 hoạt động xuyên suốt, đồng bộ 100% giữa Customer Portal và Frontdesk Portal.

---

## Phase 7: Hoàn Thiện & Kiểm Chứng Toàn Hệ Thống (Polish & Cross-Cutting Concerns)

**Mục tiêu**: Đảm bảo chất lượng tuyệt đối theo Hiến pháp dự án (Zero Fixed Text, Concept màu, Build & Tests xanh 100%).

- [ ] T035 [P] Rà soát toàn bộ giao diện `/booking`, `/booking/confirmation/:id`, `/my-bookings` đảm bảo 100% song ngữ `vi.json` / `en.json` (0 fixed text), đúng hệ màu Khách hàng `#990000` & `#000000`, tên thương hiệu `Booking Hotel` viết cách rời và dấu sao bắt buộc `*` màu đỏ không in đậm
- [ ] T036 Chạy toàn bộ bộ test `BookingHotel.Domain.Tests` và `BookingHotel.Application.Tests` (`--filter "CustomerBooking"`) và xác nhận 100% PASS
- [ ] T037 Build toàn bộ Backend (`BookingHotel.HttpApi.Host`) và kiểm tra biên dịch Angular (`ngc -p tsconfig.app.json --noEmit`) đạt 0 lỗi
- [ ] T038 Chạy lại kiểm chứng theo các kịch bản trong `specs/015-customer-booking-checkout/quickstart.md` và cập nhật trạng thái `RM-014` trong `../docs/roadmap.md`

---

## Biểu Đồ Phụ Thuộc & Thứ Tự Thực Thi

### Phụ thuộc theo Phase
- **Phase 1 (Setup)** → bắt đầu ngay lập tức (`T002`, `T003` chạy song song).
- **Phase 2 (Foundational)** → phụ thuộc Phase 1; **CHẶN** tất cả User Stories (`T004`, `T008`, `T009`, `T010`, `T011` có thể làm song song trước khi tạo migration `T007`).
- **Phase 3 (US1 — P1)** → phụ thuộc Phase 2 (`T014`, `T015`, `T016` chạy song song).
- **Phase 4 (US2 — P1)** → mở rộng trực tiếp trên `BookingCheckoutComponent` của US1.
- **Phase 5 (US3 — P1)** → phụ thuộc Phase 2 & Phase 4 (`T025` unit test Domain có thể viết song song với `T022`–`T024`).
- **Phase 6 (US4 — P2)** → phụ thuộc Phase 5 (`T027`, `T030`, `T031` có thể triển khai song song).
- **Phase 7 (Polish)** → chạy sau khi hoàn tất US1–US4.

### Chiến Lược Triển Khai (MVP First)
- **MVP tối thiểu có thể demo**: Phase 1 + Phase 2 + Phase 3 (US1) + Phase 4 (US2) + Phase 5 (US3) — hoàn tất trọn vẹn từ nhập thông tin, review, kiểm tra phòng trống/chống đặt trùng đến tạo đơn `PayAtHotel` lưu xuống CSDL.
- **Hoàn chỉnh bản phát hành RM-014**: Thêm Phase 6 (US4: Confirmation + Email + My Bookings) và Phase 7 (Polish & Verification).

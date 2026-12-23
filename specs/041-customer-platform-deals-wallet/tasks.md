# Danh Sách Công Việc (Tasks): Nhận Ưu Đãi Nền Tảng, Ví Voucher & Cộng Dồn Khi Đặt Phòng (RM-041)

**Input:** Design documents from `BookingHotel/specs/041-customer-platform-deals-wallet/`  
**Prerequisites:** [plan.md](./plan.md), [spec.md](./spec.md), [research.md](./research.md), [data-model.md](./data-model.md), [contracts/customer-platform-deals-api.md](./contracts/customer-platform-deals-api.md), [quickstart.md](./quickstart.md)  
**Database Migrations:** **1 EF Core Migration** (`Add_Customer_Claimed_Promotions_And_Booking_Platform_Fields` — tạo bảng Host `AppCustomerClaimedPromotions` và mở rộng `AppBookings`)

## Quy Ước Định Dạng: `- [ ] T### [P?] [US#?] Mô tả kèm đường dẫn tệp`

- **[P]**: Có thể thực hiện song song (khác tệp, không phụ thuộc task chưa hoàn thành).
- **[US1]–[US4]**: Nhãn User Story tương ứng trong `spec.md` (Setup, Foundational và Polish không gắn nhãn story).

---

## Phase 1: Setup — Enums & Bản Địa Hóa Song Ngữ VI/EN

**Purpose:** Định nghĩa trạng thái Ví ưu đãi và toàn bộ khóa ngôn ngữ VI/EN (bao gồm 5 mã lỗi nghiệp vụ mới) trước khi xây dựng tầng miền và giao diện.

- [X] T001 [P] Thêm enum `CustomerWalletVoucherStatus` (`Available = 1`, `Used = 2`, `ExpiredOrExhausted = 3`) vào `BookingHotel/src/BookingHotel.Domain.Shared/Promotions/PromotionEnums.cs`
- [X] T002 [P] Bổ sung đầy đủ khóa song ngữ mới vào `BookingHotel/src/BookingHotel.Domain.Shared/Localization/BookingHotel/vi.json` và `BookingHotel/src/BookingHotel.Domain.Shared/Localization/BookingHotel/en.json`: 5 mã lỗi (`BookingHotel:PlatformPromotionNotFound`, `BookingHotel:PlatformPromotionNotClaimed`, `BookingHotel:PlatformPromotionCannotClaim`, `BookingHotel:PromotionStackFinalAmountBelowMinimum`, `BookingHotel:CustomerOnlyDealsAction`), điều hướng (`Customer:NavDeals`, `Customer:MenuMyVouchers`), bộ khóa Trang Ưu đãi & Ví (`CustomerDeals:*`), khối Trang chủ (`Home:PlatformDeals*`), và bộ khóa Cộng dồn Checkout / Xác nhận / Đơn của tôi (`CustomerBooking:PlatformPromo*`, `CustomerBooking:AfterHotelSubtotal`, `CustomerBooking:HotelDiscountLabel`, `CustomerBooking:PlatformDiscountLabel`)

---

## Phase 2: Foundational — Thực Thể, Công Thức Cộng Dồn Nối Tiếp, EF Migration & Contracts

**Purpose:** Hạ tầng lõi bắt buộc hoàn tất trước khi triển khai các User Story.

**⚠️ CRITICAL:** Không bắt đầu US1–US4 cho tới khi Migration `Add_Customer_Claimed_Promotions_And_Booking_Platform_Fields` đã áp dụng thành công qua `DbMigrator`.

- [X] T003 [P] Tạo thực thể cấp Host `CustomerClaimedPromotion` (`CreationAuditedEntity<Guid>`, không `IMultiTenant`, gồm `UserId` required và `PlatformPromotionId` required) trong `BookingHotel/src/BookingHotel.Domain/Promotions/CustomerClaimedPromotion.cs`
- [X] T004 [P] Mở rộng thực thể `Booking` trong `BookingHotel/src/BookingHotel.Domain/Bookings/Booking.cs` thêm 3 thuộc tính bất biến đối soát nền tảng: `Guid? PlatformPromotionId`, `string? PlatformPromotionCode` (max 32), `decimal PlatformDiscountAmount` (mặc định `0`)
- [X] T005 [P] Mở rộng `BookingHotel/src/BookingHotel.Domain/Promotions/PromotionDomainService.cs` bổ sung `EvaluatePlatformDiscount(...)` và `TryEvaluatePlatformDiscount(...)` thực thi chính xác `Q1: B` & `Q2: Custom`: kiểm tra `isClaimedInWallet` (`BookingHotel:PlatformPromotionNotClaimed`), tồn tại & chưa xóa (`BookingHotel:PlatformPromotionNotFound`), `IsActive`, hiệu lực ngày theo `UTC+7`, `MaxUsageCount`, `MaxUsagePerCustomer`, `MinNights`, kiểm tra `MinOrderAmount` trên **`originalTotalAmount` (giá phòng gốc ban đầu)**, tính `platformDiscount` trên **`afterHotelAmount = originalTotalAmount - hotelDiscountAmount`** (làm tròn `MidpointRounding.AwayFromZero`, áp trần `MaxDiscountAmount` nếu `%`), và chặn cứng nếu `finalAmount = afterHotelAmount - platformDiscount < 10_000m` (không tự cắt voucher; ném `BookingHotel:PromotionStackFinalAmountBelowMinimum` khi `hotelDiscountAmount > 0m`, ngược lại `BookingHotel:PromotionFinalAmountBelowMinimum`)
- [X] T006 Cấu hình `DbSet<CustomerClaimedPromotion> CustomerClaimedPromotions`, bảng `AppCustomerClaimedPromotions` (FK `DeleteBehavior.Restrict` tới `PlatformPromotion`, Unique Index `UX_AppCustomerClaimedPromotions_User_Promo` trên `(UserId, PlatformPromotionId)`, Index `IX_AppCustomerClaimedPromotions_User` trên `(UserId, CreationTime)`) và 3 cột + Filtered Index `IX_AppBookings_PlatformPromotion_Guest` (`[PlatformPromotionId] IS NOT NULL AND [IsDeleted] = 0`) trên `AppBookings` trong `BookingHotel/src/BookingHotel.EntityFrameworkCore/EntityFrameworkCore/BookingHotelDbContext.cs`, sau đó tạo EF Core Migration `Add_Customer_Claimed_Promotions_And_Booking_Platform_Fields` và chạy `BookingHotel.DbMigrator` áp dụng lên Host & toàn bộ Tenant
- [X] T007 [P] Tạo DTOs (`PublicPlatformPromotionDto`, `ClaimPlatformPromotionResultDto`, `CustomerWalletVoucherItemDto`, `CustomerVoucherWalletDto`) trong `BookingHotel/src/BookingHotel.Application.Contracts/PublicPromotions/CustomerPlatformPromotionDtos.cs` và interface `ICustomerPlatformPromotionAppService` (`GetPublicListAsync`, `ClaimAsync`, `GetMyWalletAsync`) trong `BookingHotel/src/BookingHotel.Application.Contracts/PublicPromotions/ICustomerPlatformPromotionAppService.cs`
- [X] T008 [P] Mở rộng `BookingHotel/src/BookingHotel.Application.Contracts/PublicBookings/Dtos/CustomerBookingDtos.cs`: thêm `CustomerClaimedCheckoutPromotionDto` và `ClaimedPlatformPromotions` vào `CustomerBookingCheckoutContextDto`; đặt `PromotionCode` tùy chọn & thêm `string? PlatformPromotionCode` vào `PreviewCustomerPromotionInput`; bổ sung `AfterHotelAmount`, `PlatformPromotionId`, `PlatformCode`, `PlatformName`, `PlatformDiscountType`, `PlatformDiscountValue`, `PlatformMaxDiscountAmount`, `PlatformDiscountAmount`, `TotalDiscountAmount` vào `CustomerPromotionPreviewDto`; thêm `string? PlatformPromotionCode` vào `CreateCustomerBookingInput`; thêm `PlatformPromotionCode` & `PlatformDiscountAmount` vào `CustomerBookingSummaryDto`
- [X] T009 [P] Tạo Angular service `CustomerPlatformPromotionService` gọi `/api/app/public/platform-promotions` (`getPublicList`, `claim`, `getMyWallet`) trong `BookingHotel/angular/src/app/public/services/customer-platform-promotion.service.ts` và cập nhật models/service trong `BookingHotel/angular/src/app/public/models/customer-booking.models.ts` & `BookingHotel/angular/src/app/public/services/customer-booking.service.ts`

**Checkpoint:** Toàn bộ Domain, Migration `AppCustomerClaimedPromotions` + `AppBookings`, công thức nối tiếp `Q2: Custom`, Contracts và Angular Services đã sẵn sàng.

---

## Phase 3: User Story 1 & User Story 2 — Săn Ưu Đãi, Bấm "Nhận Ưu Đãi" & Ví Ưu Đãi Của Tôi (Priority: P1) 🎯 MVP

**Goal:** Khách hàng thấy ưu đãi nền tảng thật trên Trang chủ `/` và trang `/deals` (lối tắt Header & menu tài khoản), bấm **Nhận ưu đãi** lưu vào Ví cá nhân (không trừ `UsedCount` `Q3: A`, chống nhận trùng) và quản lý Ví theo 3 trạng thái (*Có thể dùng / Đã sử dụng / Hết hạn hoặc Hết lượt*).

**Independent Test:** Mở `/` và `/deals` thấy ưu đãi nền tảng thật; bấm **Nhận ưu đãi** chuyển ngay sang **Đã nhận** (không tăng `UsedCount`); mở tab *Ưu đãi của tôi* thấy đúng phân nhóm trạng thái Zero IDOR; khách vãng lai bấm nhận được điều hướng sang `/auth/login?returnUrl=/deals`.

- [X] T010 [US1] Triển khai `CustomerPlatformPromotionAppService` trong `BookingHotel/src/BookingHotel.Application/PublicPromotions/CustomerPlatformPromotionAppService.cs` (`GetPublicListAsync` `[AllowAnonymous]` lọc `IsActive && platformToday <= EndDate && chưa hết lượt`, sắp xếp `Active` trước `Scheduled`, gắn trạng thái `IsClaimed`/`CustomerUsedCount` nếu đã đăng nhập; `ClaimAsync` `[Authorize]` kiểm tra Customer-only `BookingHotel:CustomerOnlyDealsAction`, kiểm tra ưu đãi khả dụng `BookingHotel:PlatformPromotionCannotClaim`, lưu idempotent vào `AppCustomerClaimedPromotions` **không tăng `UsedCount`**; `GetMyWalletAsync` `[Authorize]` Zero IDOR phân loại `CustomerWalletVoucherStatus` dựa theo `PlatformPromotion` & lượt dùng thực tế trên `AppBookings`)
- [X] T011 [US1] Tạo REST Controller `CustomerPlatformPromotionController` (`[RemoteService(Name = "CustomerPlatformPromotion")]`, `[Area("app")]`, `[Route("api/app/public/platform-promotions")]`) với `GET`, `POST {id:guid}/claim`, `GET my-wallet` trong `BookingHotel/src/BookingHotel.HttpApi/Controllers/PublicPromotions/CustomerPlatformPromotionController.cs`
- [X] T012 [P] [US1] Đăng ký route `deals` (`CustomerDealsComponent`) trong `BookingHotel/angular/src/app/app.routes.ts` và gắn lối tắt **Ưu đãi (`/deals`)** lên Header/mobile drawer cùng mục **Ví ưu đãi của tôi (`/deals?tab=wallet`)** vào menu tài khoản & breadcrumb trong `BookingHotel/angular/src/app/layout/customer/customer-layout.component.ts` và `customer-layout.component.html`
- [X] T013 [US2] Xây dựng trang `CustomerDealsComponent` (`BookingHotel/angular/src/app/public/deals/customer-deals.component.ts`, `.html`, `.scss`) chuẩn Concept Khách hàng (`#990000` / `#000000` / `#FFFFFF`) gồm 2 tab đồng bộ query param `?tab=discover|wallet`: Tab **Săn ưu đãi** (thẻ voucher 100% dữ liệu thật, nút **Nhận ưu đãi** 1 chạm, xử lý khách vãng lai chuyển `/auth/login?returnUrl=/deals`, nút **Xem điều kiện** `<bh-modal>`, nút **Dùng ngay** → `/hotels`) và Tab **Ưu đãi của tôi (Ví Voucher)** (3 pill đếm thật *Có thể dùng / Đã sử dụng / Hết hạn & Hết lượt*, sao chép mã, xem điều kiện, empty state thân thiện)
- [X] T014 [P] [US1] Bổ sung khối **Ưu đãi Toàn Nền tảng từ Booking Hotel** (tối đa 4 thẻ thật qua `getPublicList(4)`, nút 1 chạm **Nhận ưu đãi** / **Đã nhận** và nút **Xem tất cả** → `/deals`, tự ẩn gọn khi 0 ưu đãi thật — Zero Mock Data) vào Trang chủ trong `BookingHotel/angular/src/app/home/home.component.ts`, `home.component.html`, `home.component.scss`

**Checkpoint:** MVP Săn & Nhận ưu đãi + Ví Voucher hoạt động hoàn chỉnh trên `/` và `/deals`.

---

## Phase 4: User Story 3 — Chọn Ưu Đãi Từ Ví & Cộng Dồn Nối Tiếp Trên `/booking` + Hoàn Lượt (Priority: P1)

**Goal:** Khách hàng chọn ưu đãi nền tảng đã nhận trong Ví (`Q1: B`) trên `/booking`, cộng dồn nối tiếp với mã Khách sạn theo đúng 4 bước (`Q2: Custom`), chốt đơn nguyên tử lưu tách 2 khoản giảm giá và tự động hoàn lượt `PlatformPromotion.UsedCount` trên mọi luồng hủy/từ chối/quá hạn.

**Independent Test:** Đơn `2.000.000 ₫` áp mã Khách sạn `20%` (`-400.000 ₫`) + mã Nền tảng đã nhận `10%` (`MinOrderAmount = 2.000.000 ₫`) → tính nối tiếp `-160.000 ₫` trên `1.600.000 ₫` → tổng thanh toán `1.440.000 ₫`; mã chưa nhận bị từ chối; tổng `< 10.000 ₫` bị từ chối không tự cắt; hủy đơn hoàn lại 1 lượt `PlatformPromotion.UsedCount`.

- [X] T015 [US3] Cập nhật `BookingHotel/src/BookingHotel.Application/PublicBookings/CustomerBookingAppService.cs`:
  - Inject `IRepository<PlatformPromotion, Guid>` và `IRepository<CustomerClaimedPromotion, Guid>`.
  - `PrepareAsync`: nạp `ClaimedPlatformPromotions` **chỉ gồm các ưu đãi nền tảng đã nhận trong Ví của `CurrentUser.GetId()`** (`Q1: B`), đính kèm `IsEligible`, `IneligibleReasonCode`, `EstimatedDiscountAmount`.
  - `PreviewPromotionAsync`: hỗ trợ áp độc lập mã Khách sạn, mã Nền tảng (bắt buộc đã nhận vào Ví), hoặc cộng dồn nối tiếp cả hai theo đúng 4 bước `Q2: Custom` (`AfterHotel`, `MinOrderAmount` kiểm tra trên `OriginalPrice`, sàn `>= 10.000 ₫` không tự cắt).
  - `CreateAsync`: tái thẩm định & tính nối tiếp nguyên tử trong khóa `IStayInventoryLockProvider` + transaction, lưu riêng `DiscountAmount` và `PlatformPromotionId`/`PlatformPromotionCode`/`PlatformDiscountAmount` trên `Booking`, tăng `PlatformPromotion.IncrementUsedCount(1)` (tôn trọng Idempotency).
  - `CancelAsync`: hoàn `PlatformPromotion.DecrementUsedCount(1)` khi hủy đơn có `PlatformPromotionId.HasValue`.
  - `MapBookingSummaryDto` / `BuildBookingDetailDtoAsync`: ánh xạ `PlatformPromotionCode` và `PlatformDiscountAmount`.
- [X] T016 [P] [US3] Bổ sung hoàn lượt `PlatformPromotion.DecrementUsedCount(1)` (bọc `DataFilter.Disable<IMultiTenant>()` khi cần để truy cập bảng Host `AppPlatformPromotions`) tại 3 luồng hủy/từ chối/quá hạn còn lại: `BookingHotel/src/BookingHotel.Application/Payments/PendingPaymentExpirationWorker.cs`, `BookingHotel/src/BookingHotel.Application/Manager/Bookings/ManagerBookingAppService.cs` (cả `CancelAsync` và `RejectAsync`), và `BookingHotel/src/BookingHotel.Application/Frontdesk/FrontdeskReservationAppService.cs`
- [X] T017 [US3] Nâng cấp `BookingHotel/angular/src/app/public/booking/booking-checkout/booking-checkout.component.ts`, `.html`, `.scss`:
  - Bổ sung khối **Ưu đãi Nền tảng Booking Hotel** riêng bên dưới khối Khuyến mãi Khách sạn (`RM-039`), **chỉ hiển thị danh sách ưu đãi đã nhận từ Ví (`claimedPlatformPromotions`, `Q1: B`)** với nút **Áp dụng** / **Gỡ mã** và lối tắt **Nhận thêm ưu đãi tại Kho Voucher (`/deals`)**.
  - Hiển thị minh bạch bảng tính nối tiếp 4 bước (`Q2: Custom`): `Giá phòng gốc`, `Giảm giá Khách sạn (CODE): -X ₫`, `Sau giảm khách sạn` (khi cộng dồn cả 2 mã), `Ưu đãi Nền tảng (CODE): -Y ₫` và `Tổng thanh toán cuối cùng` (`#990000`).
  - Tự động gọi `previewPromotion` tính lại cả 2 mã mỗi khi đổi ngày, đổi gói giá, thêm/gỡ mã Khách sạn hoặc thêm/gỡ mã Nền tảng; truyền `platformPromotionCode` khi gọi `create`.

**Checkpoint:** Cộng dồn nối tiếp 2 tầng giảm giá trên `/booking` và hoàn lượt trên toàn bộ 4 luồng hủy/quá hạn hoạt động hoàn chỉnh.

---

## Phase 5: User Story 4 — Hiển Thị Minh Bạch Đối Soát 2 Khoản Giảm Giá Sau Đặt Phòng (Priority: P1)

**Goal:** Tách bạch rõ ràng **Giảm giá Khách sạn** và **Ưu đãi Nền tảng** kèm mã tương ứng trên trang Xác nhận đặt phòng và Đơn đặt phòng của tôi.

**Independent Test:** Mở `/booking/confirmation/:id` và `/my-bookings` cho đơn cộng dồn 2 mã và đơn chỉ áp mã nền tảng → hiển thị chính xác từng dòng giảm giá và tổng thanh toán thực trả.

- [X] T018 [P] [US4] Cập nhật `BookingHotel/angular/src/app/public/booking/booking-confirmation/booking-confirmation.component.html` (và `.ts`/`.scss` nếu cần) hiển thị tách bạch `Giá phòng gốc`, `Giảm giá Khách sạn (PromotionCode)` khi `discountAmount > 0`, `Ưu đãi Nền tảng (PlatformPromotionCode)` khi `platformDiscountAmount > 0`, và `Tổng thanh toán`
- [X] T019 [P] [US4] Cập nhật `BookingHotel/angular/src/app/public/booking/my-bookings/my-bookings.component.html` (và `.ts`/`.scss` nếu cần) hiển thị chip & dòng tách bạch cho cả `promotionCode`/`discountAmount` và `platformPromotionCode`/`platformDiscountAmount` trên thẻ đơn và modal chi tiết đơn

**Checkpoint:** Toàn bộ 4 User Stories (US1–US4) hoàn thành end-to-end.

---

## Phase 6: Polish, Kiểm Thử Tự Động & Nghiệm Thu

**Purpose:** Đồng bộ i18n fallback, viết bộ Integration Tests toàn diện phủ đủ `Q1: B`, `Q2: Custom`, `Q3: A`, chạy hồi quy và cập nhật trạng thái tài liệu.

- [X] T020 [P] Chạy `npm run sync:i18n` cập nhật `BookingHotel/angular/src/app/shared/localization/fallback-localizations.ts` và audit 0 khóa i18n thiếu giữa `vi.json`, `en.json` và toàn bộ tệp Angular/Backend mới
- [X] T021 Tạo bộ Integration Tests `BookingHotel/test/BookingHotel.EntityFrameworkCore.Tests/PublicBookings/CustomerPlatformPromotionTests.cs` kiểm chứng đầy đủ:
  - Danh sách ưu đãi công khai chỉ trả `Active`/`Scheduled`, ẩn `Paused`/`Expired`/`Exhausted`.
  - Claim idempotent (không nhận trùng, không trừ `UsedCount` `Q3: A`, từ chối ưu đãi tạm ngưng/hết hạn/hết lượt, chặn nhân sự nội bộ).
  - Ví ưu đãi Zero IDOR & phân nhóm đúng *Có thể dùng / Đã sử dụng / Hết hạn hoặc Hết lượt*.
  - Bắt buộc nhận vào Ví trước khi dùng (`Q1: B` → `BookingHotel:PlatformPromotionNotClaimed`).
  - Ví dụ chuẩn cộng dồn nối tiếp `Q2: Custom` (`2.000.000 ₫`, Hotel `20%` → `-400.000 ₫`, `AfterHotel = 1.600.000 ₫`, Platform `10%` có `MinOrderAmount = 2.000.000 ₫` vẫn đạt vì so giá gốc → `-160.000 ₫`, `Final = 1.440.000 ₫`, lưu tách riêng `DiscountAmount = 400.000` & `PlatformDiscountAmount = 160.000`).
  - Chặn cứng khi cộng dồn làm `FinalAmount < 10.000 ₫` (`BookingHotel:PromotionStackFinalAmountBelowMinimum`, không tự cắt voucher).
  - Idempotency không tăng `PlatformPromotion.UsedCount` 2 lần, và hoàn lượt `PlatformPromotion.UsedCount` khi hủy đơn / hết hạn thanh toán.
- [X] T022 Chạy toàn bộ cổng kiểm chứng theo `quickstart.md`: `npx ngc -p tsconfig.app.json --noEmit` (0 Errors) → `dotnet build` `DbMigrator`, `HttpApi`, `HttpApi.Host`, `EntityFrameworkCore.Tests` (0 Errors) → `dotnet test` (`CustomerPlatformPromotionTests` + hồi quy `CustomerBookingPromotionTests` + `SystemPromotionAppServiceTests` PASS 100%) → cập nhật `[X]` trong `BookingHotel/specs/041-customer-platform-deals-wallet/tasks.md`, `spec.md` → `Implemented` và `RM-041` → `xong` trong `docs/roadmap.md`

---

## Dependencies & Execution Order

### Phase Dependencies
- **Phase 1 (Setup — T001–T002):** Không phụ thuộc — chạy song song ngay.
- **Phase 2 (Foundational — T003–T009):** Phụ thuộc Phase 1 (`T006` chạy sau `T003`, `T004` để tạo & áp dụng Migration `Add_Customer_Claimed_Promotions_And_Booking_Platform_Fields`). **Chặn toàn bộ Phase 3–5.**
- **Phase 3 (US1 & US2 — T010–T014):** Phụ thuộc Phase 2. Là **MVP** Săn & Nhận ưu đãi + Ví Voucher trên `/` và `/deals`.
- **Phase 4 (US3 — T015–T017):** Phụ thuộc Phase 2 & Phase 3 (sử dụng bản ghi Claimed của Ví trên `/booking`).
- **Phase 5 (US4 — T018–T019):** Phụ thuộc `T008`, `T009`, `T015` (hiển thị 2 dòng giảm giá tách bạch trên xác nhận & đơn của tôi).
- **Phase 6 (Polish — T020–T022):** Phụ thuộc hoàn tất Phase 3–5.

### Parallel Execution Examples
```text
# Phase 1:
T001 (PromotionEnums.cs) | T002 (vi.json + en.json)

# Phase 2 (trước T006 Migration):
T003 (CustomerClaimedPromotion.cs) | T004 (Booking.cs) | T005 (PromotionDomainService.cs) | T007 (PublicPromotions Contracts) | T008 (CustomerBookingDtos.cs) | T009 (Angular services/models)

# Phase 3 (song song Backend & Header/Homepage):
T010 + T011 (CustomerPlatformPromotionAppService + Controller) | T012 (app.routes + customer-layout) | T014 (home.component)

# Phase 5 (song song 2 màn hình hiển thị):
T018 (booking-confirmation) | T019 (my-bookings)
```

### Implementation Strategy
- **MVP First:** Hoàn tất **Phase 1 + Phase 2 + Phase 3 (US1 & US2)** để có ngay luồng Săn ưu đãi trên Trang chủ `/` + `/deals` và Ví Voucher cá nhân.
- **Incremental Delivery:** Tiếp nối **Phase 4 (US3 — Cộng dồn nối tiếp trên `/booking` & hoàn lượt 4 luồng)** → **Phase 5 (US4 — Minh bạch đối soát 2 dòng giảm giá)** → **Phase 6 (Integration Tests & Kiểm chứng hồi quy)**.

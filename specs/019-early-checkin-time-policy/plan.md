# Implementation Plan: Kiểm Soát Giờ Nhận Phòng Tiêu Chuẩn & Early Check-in (RM-019)

**Branch**: `019-early-checkin-time-policy` | **Date**: 2026-11-30 | **Spec**: [spec.md](./spec.md)  
**Input**: Feature specification from `specs/019-early-checkin-time-policy/spec.md` (đã hoàn tất `/speckit.clarify RM-019` — 5/5 quyết định thiết kế đã chốt).

---

## Summary

Triển khai quy trình **Kiểm soát Giờ Nhận Phòng Tiêu Chuẩn & Nhận phòng sớm cùng ngày (Same-Day Early Check-in)** chuẩn vận hành khách sạn trên nền tảng ABP Framework (.NET 10) + Angular:

1. **Chính sách & Biểu phí Nhiều bậc cấp Khách sạn (`Hotel`):** Mở rộng `Hotel` với `AllowEarlyCheckIn` (mặc định `true`), `EarliestAllowedCheckInTime` (mặc định `06:00`), và `EarlyCheckInTiersJson` (mặc định 2 bậc `06:00–10:00`: 50% đêm đầu; `10:00–StandardCheckInTime`: 25% đêm đầu), kèm kiểm tra bất biến phủ kín không chồng lấn (`FR-004`) và cấu hình trực tiếp trên `/manager/hotel-profile`.
2. **Domain Service Thuần (`EarlyCheckInDomainService`):** Đối chiếu thời gian máy chủ theo `Hotel.TimeZoneId`, phân loại `Standard` vs `EarlyCheckIn`, chặn tuyệt đối trước `EarliestAllowedCheckInTime` (`EC-02`) hoặc khi tắt chính sách (`EC-03`), xác minh phòng sạch không xung đột (cho phép nhận ngay khi khách cũ đã Check-out thực tế và phòng đã `Clean`/`Inspected` theo `BR-004`), và tính phụ thu 100% tại Backend (làm tròn 1.000 VNĐ/phòng × `RoomsCount`).
3. **Preview & Confirm Nguyên tử (`FrontdeskReservationAppService`):** Bổ sung API chỉ đọc `POST /api/app/frontdesk/reservations/{id}/check-in/preview` và mở rộng `POST /api/app/frontdesk/reservations/{id}/check-in` chạy trong giao dịch nguyên tử dưới khóa đồng thời `RoomType + Booking`: chống lệch phí giữa Preview và Confirm (`BR-009`), hỗ trợ miễn phụ thu ngoại lệ theo cơ chế **Hybrid** (miễn trực tiếp qua quyền `ApproveException` hoặc tự động áp dụng phiếu `OperationalApprovalTicket` loại `EarlyCheckIn` đã `Approved`), cập nhật `TotalAmount`/`ExpectedPaymentAmount`/`PaymentStatus` (không tạo `PaymentTransaction`), cập nhật `RoomAssignment.PlannedCheckInDateTime = hotelNow` để đồng bộ tức thời sang Timeline (`RM-018`), và ghi `StayOperationAuditLog`.
4. **Minh bạch xuyên suốt 3 cổng & Song ngữ VI/EN:** Hiển thị đồng bộ trên Frontdesk (`/frontdesk/check-in-out`, `/frontdesk/reservations`, `/frontdesk/room-timeline`), Manager (`/manager/hotel-profile`, `/manager/bookings`, `/manager/approvals`), và Customer (`/my-bookings` — chỉ trường an toàn, không lộ lý do/nhân viên nội bộ).

---

## Technical Context

- **Language/Version**: Backend C# / .NET 10 (ABP Framework 10.7+); Frontend TypeScript 5.x (Strict Mode) / Angular 19+ (Standalone Components, Signals, OnPush).
- **Primary Dependencies**: ABP Framework (`Volo.Abp.*`), Entity Framework Core (SQL Server), `IStayInventoryLockProvider`, `HotelTimeZoneHelper`, `BookingPaymentDomainService`, `FrontdeskStayDomainService`, `OperationalApprovalAppService`, Angular Reactive Forms / Signals, custom `<bh-searchable-select>`, `<bh-modal>`.
- **Storage**: SQL Server quản lý 100% qua EF Core Code-First Migrations (`BookingHotel.EntityFrameworkCore` + `BookingHotel.DbMigrator`); không tạo bảng mới, mở rộng các cột trên `AppHotels` (3 cột + SQL backfill) và `AppBookings` (9 cột + 1 filtered index).
- **Testing**: `xUnit` + `Shouldly` trên `BookingHotel.Domain.Tests` (kiểm thử đơn vị toàn bộ nhánh `EarlyCheckInDomainService` — ranh giới giờ, nhiều bậc phí, làm tròn 1.000 VNĐ, fallback `EC-06`, phòng sạch sau Early Check-out `BR-004`, validation cấu hình `FR-004`), kết hợp kiểm thử biên dịch `dotnet build` (`0` warnings/errors) và `ngc --noEmit` (`0` errors).
- **Target Platform**: Windows / Linux Server (ASP.NET Core Kestrel `https://localhost:44386`) + trình duyệt hiện đại (Angular SPA).
- **Project Type**: Full-stack Multi-Tenant Web Application (ABP DDD Modular Monolith + Angular SPA).
- **Performance Goals**: Preview Check-in phản hồi `< 200ms` p95 (tối đa 1 lượt đọc mỗi bảng liên quan trên phạm vi 1 khách sạn); hoàn tất tác nghiệp tại quầy `< 30 giây` (`SC-006`).
- **Constraints**:
  - Thời gian luôn đánh giá theo `Clock.Now` quy đổi sang `Hotel.TimeZoneId` (`BR-001`).
  - Phụ thu tính 100% tại Backend; client không được truyền phí để lưu (`BR-005`).
  - Không tạo `PaymentTransaction` tự động (`BR-007`).
  - Không hỗ trợ nhận phòng sớm trước ngày `CheckInDate` (Out-of-Scope).
  - Zero Fixed Text (bắt buộc đầy đủ `vi.json`, `en.json`, `fallback-localizations.ts`), Zero Mock Data, Zero native `<select>`, dấu `*` đỏ không in đậm.
- **Scale/Scope**: 1 Domain Service mới, 2 Entity mở rộng (`Hotel`, `Booking`), 1 EF Core Migration, 1 API endpoint mới + 3 API mở rộng, 6 màn hình/modal Angular cập nhật, ~25+ test case đơn vị tầng Domain mới.

---

## Constitution Check

*GATE: Đánh giá tuân thủ đầy đủ 11 Nguyên tắc Hiến pháp `BookingHotel` (v1.6.0) — Pre-Research & Post-Design đều ĐẠT (PASS).*

| Nguyên tắc | Yêu cầu kiểm soát | Trạng thái (Pre / Post Design) | Cách đáp ứng trong thiết kế RM-019 |
|---|---|---|---|
| **I. Kiến trúc DDD & ABP** | Tách biệt Domain / Contracts / Application / EFCore / HttpApi | **PASS / PASS** | Tạo `EarlyCheckInDomainService` và Value Object trong `Domain`; enum trong `Domain.Shared`; DTO trong `Application.Contracts`; điều phối trong `FrontdeskReservationAppService` & `ManagerHotelProfileAppService`. |
| **II. Contract-First & Bảo mật** | DTO có DataAnnotations, `[Authorize]`, cô lập Tenant & Hotel | **PASS / PASS** | Toàn bộ hợp đồng định nghĩa tại [contracts/early-checkin-api.yaml](./contracts/early-checkin-api.yaml); tái sử dụng `Hotels.Default`, `Bookings.CheckIn`, `Bookings.ApproveException` + `CheckFrontdeskHotelAccessAsync`/`CheckHotelManagerAccessAsync` + chặn `403 Forbidden` khi vượt quyền. |
| **III. EF Core Migrations** | Schema thay đổi 100% qua Code-First Migration & `DbMigrator` | **PASS / PASS** | Tạo migration `Add_Early_CheckIn_Policy_And_Booking_Fields` cấu hình Fluent API trong `BookingHotelDbContext` kèm SQL backfill dữ liệu mặc định cho `AppHotels`, áp dụng qua `DbMigrator`. |
| **IV. Chuẩn hóa Angular (Thin UI)** | Strict TS, Signals/OnPush, strong-typed service, không tự tính tiền để lưu | **PASS / PASS** | Angular gọi `previewCheckIn` để nhận phí, tổng tiền & công nợ dự kiến từ Backend; không gửi đơn giá tự tính; chỉ gửi `expectedEarlyCheckInFee` để Backend đối chiếu chống lệch giá (`BR-009`). |
| **V. i18n, Zero Fixed Text & Unit Tests** | Đủ `vi.json` + `en.json` + `fallback-localizations.ts`; unit test `Domain.Tests` | **PASS / PASS** | Mọi nhãn, mã lỗi `BookingHotel:EarlyCheckIn*`, tên loại phí & nhật ký kiểm toán khai báo đầy đủ song ngữ VI/EN; viết bộ unit test đầy đủ cho `EarlyCheckInDomainService` tại `BookingHotel.Domain.Tests`. |
| **VI. Backend-Authoritative** | Mọi tính toán tài chính & chuyển trạng thái thực thi tại Backend | **PASS / PASS** | Backend tính độc lập `FeePerRoom`, `CalculatedEarlyCheckInFee`, `TotalAmount`, `PaymentStatus`, xác minh phòng sạch & phiếu duyệt `Approved` ngay trong transaction `CheckInAsync`. |
| **VII. Role-Based UI Concepts** | Customer `#990000/#000000`, Manager `#FFFFFF/#00FFFF/#000000`, Frontdesk `#99FF99/#808080` | **PASS / PASS** | Áp dụng đúng hệ màu cho từng cổng: khối chính sách `/manager/hotel-profile` theo Concept Quản lý; modal Preview Early Check-in theo Concept Lễ tân; chi tiết đơn `/my-bookings` theo Concept Khách hàng. |
| **VIII. Brand Naming (`Booking Hotel`)** | Không viết dính liền trên UI/i18n | **PASS / PASS** | Không thay đổi brand logo; mọi chuỗi i18n mới tuân thủ quy chuẩn tên thương hiệu. |
| **IX. Auth & Session Security** | Không động chạm luồng đăng nhập / pre-fill | **PASS / PASS** | Không ảnh hưởng luồng Auth/Login. |
| **X. Zero Mock Data** | 100% dữ liệu thực từ CSDL, Empty State chuẩn | **PASS / PASS** | Toàn bộ chính sách, biểu phí, danh sách phòng, phiếu duyệt và nhật ký truy xuất từ SQL Server; migration backfill giá trị thực cho cơ sở hiện hữu. |
| **XI. Required Field `*` Standard** | Dấu `*` đỏ (`#dc2626`) không in đậm, chữ label giữ màu tự nhiên | **PASS / PASS** | Áp dụng `<span class="text-danger">*</span>` không in đậm cho giờ sớm nhất, giá trị bậc phí, lý do miễn phí và checkbox xác nhận đồng ý phụ thu; sử dụng `<bh-searchable-select>` thay mọi `<select>` gốc. |

---

## Project Structure

### Documentation (this feature)

```text
BookingHotel/specs/019-early-checkin-time-policy/
├── spec.md                              # Đặc tả đã hoàn tất clarify (5/5 quyết định)
├── checklists/
│   └── requirements.md                  # Spec Quality Checklist (12/12 passing)
├── plan.md                              # Kế hoạch kiến trúc & triển khai (tệp này)
├── research.md                          # Phase 0 — Phân tích & quyết định kỹ thuật
├── data-model.md                        # Phase 1 — Thực thể, Enum, Migration, State Flow
├── quickstart.md                        # Phase 1 — Kịch bản kiểm chứng End-to-End
├── contracts/
│   └── early-checkin-api.yaml           # Phase 1 — Hợp đồng OpenAPI 3.0.3
└── tasks.md                             # Phase 2 — Tạo bởi /speckit.tasks RM-019
```

### Source Code (repository root: `d:\DFT\Booking_Hotel\BookingHotel`)

```text
src/
├── BookingHotel.Domain.Shared/
│   ├── Bookings/
│   │   └── BookingEnums.cs                              # Mở rộng StayOperationAuditActionType (+7, +8), thêm EarlyCheckInFeeType, FrontdeskCheckInMode, EarlyCheckInBlockReason, CheckInRoomUnavailabilityReason
│   └── Localization/BookingHotel/
│       ├── vi.json                                      # Chuỗi i18n & mã lỗi RM-019 (Tiếng Việt)
│       └── en.json                                      # Chuỗi i18n & mã lỗi RM-019 (Tiếng Anh)
├── BookingHotel.Domain/
│   ├── Hotels/
│   │   └── Hotel.cs                                     # Thêm AllowEarlyCheckIn, EarliestAllowedCheckInTime, EarlyCheckInTiersJson
│   └── Bookings/
│       ├── Booking.cs                                   # Thêm 9 thuộc tính EarlyCheckIn* (gồm EarlyCheckInApprovalTicketId)
│       └── EarlyCheckInDomainService.cs                 # [MỚI] Domain Service + Value Objects (EarlyCheckInFeeTier, HotelEarlyCheckInPolicy, kết quả phân loại/tính phí/phòng)
├── BookingHotel.Application.Contracts/
│   ├── Manager/
│   │   ├── Hotels/ManagerHotelProfileDtos.cs            # Mở rộng ManagerHotelProfileDto & UpdateManagerHotelProfileDto với EarlyCheckInPolicy & Tiers
│   │   └── Bookings/ManagerBookingDtos.cs               # Mở rộng ManagerBookingDto với metadata EarlyCheckIn*
│   ├── Frontdesk/
│   │   ├── FrontdeskReservationDtos.cs                  # Thêm PreviewFrontdeskCheckInInputDto/ResultDto, CheckInRoomCandidateDto, EarlyCheckInApprovalTicketSummaryDto; mở rộng FrontdeskCheckInDto & ListItem/DetailDto (+StayAuditLogs)
│   │   ├── IFrontdeskReservationAppService.cs           # Thêm PreviewCheckInAsync
│   │   └── FrontdeskRoomTimelineDtos.cs                 # Thêm IsEarlyCheckIn trên RoomTimelineAssignmentBarDto
│   └── PublicBookings/Dtos/
│       └── CustomerBookingDtos.cs                       # Thêm 4 trường an toàn cho khách (IsEarlyCheckIn, ActualCheckInTime, EarlyCheckInFee, EarlyCheckInWaived)
├── BookingHotel.Application/
│   ├── Manager/
│   │   ├── Hotels/ManagerHotelProfileAppService.cs      # Validate & lưu chính sách Early Check-in nhiều bậc + trả tiers chuẩn hóa
│   │   └── Bookings/ManagerBookingAppService.cs         # Map metadata EarlyCheckIn* trong GetListAsync & GetAsync
│   ├── Frontdesk/
│   │   ├── FrontdeskReservationAppService.cs            # Triển khai PreviewCheckInAsync; nâng cấp CheckInAsync (atomic UoW, fee guard, Hybrid waiver, PlannedCheckInDateTime sync, AuditLog); map Detail/List DTO
│   │   └── FrontdeskRoomTimelineAppService.cs           # Map IsEarlyCheckIn cho thanh Timeline
│   ├── Approvals/
│   │   └── OperationalApprovalAppService.cs             # Siết kiểm tra quyền chi nhánh, lý do >= 5 ký tự & chống trùng phiếu EarlyCheckIn đang mở trong CreateAsync
│   └── PublicBookings/
│       └── CustomerBookingAppService.cs                 # Map 4 trường Early Check-in an toàn sang CustomerBookingDetailDto
├── BookingHotel.EntityFrameworkCore/
│   ├── EntityFrameworkCore/
│   │   └── BookingHotelDbContext.cs                     # Fluent API cho cột mới trên Hotel & Booking + filtered index EarlyCheckInApprovalTicketId
│   └── Migrations/
│       └── <Timestamp>_Add_Early_CheckIn_Policy_And_Booking_Fields.cs  # [MỚI] EF Core Migration + SQL backfill mặc định 2 bậc cho AppHotels
└── BookingHotel.HttpApi/
    └── Controllers/Frontdesk/
        └── FrontdeskReservationController.cs            # Thêm [HttpPost("{id}/check-in/preview")]

test/
└── BookingHotel.Domain.Tests/
    └── Bookings/
        └── EarlyCheckInDomainServiceTests.cs            # [MỚI] Unit tests bao phủ 100% quy tắc giờ, biểu phí nhiều bậc, làm tròn, EC-01..EC-08, BR-004, FR-004

angular/src/app/
├── shared/localization/
│   └── fallback-localizations.ts                        # Bổ sung fallback VI/EN khớp 100% với vi.json & en.json
├── admin/
│   ├── services/
│   │   ├── manager/manager-hotel-profile.service.ts     # Cập nhật DTO chính sách Early Check-in nhiều bậc
│   │   ├── manager/manager-booking.service.ts           # Cập nhật DTO metadata Early Check-in
│   │   └── frontdesk/frontdesk.service.ts               # Thêm previewCheckIn() & mở rộng DTO Check-in/Reservation/Timeline
│   ├── manager/
│   │   ├── hotel-profile/
│   │   │   ├── hotel-profile.component.ts               # Form phản ứng quản lý bật/tắt, giờ sớm nhất, danh sách bậc nối tiếp (sync StandardCheckInTime)
│   │   │   ├── hotel-profile.component.html             # Card Chính sách Early Check-in (Manager Concept, <bh-searchable-select>, * đỏ không in đậm)
│   │   │   └── hotel-profile.component.scss             # Định kiểu bảng bậc phí rõ ràng
│   │   └── bookings/booking-detail-modal/
│   │       └── booking-detail-modal.component.*         # Hiển thị thông tin Early Check-in & nhãn Audit Log EarlyCheckIn / EarlyCheckInFeeWaived
│   └── frontdesk/
│       ├── components/
│       │   └── frontdesk-approval-modal.component.*     # Hỗ trợ preset bookingId, ticketType=EarlyCheckIn, amount, lockTicketType để mở trực tiếp từ Preview
│       ├── check-in-out/
│       │   └── frontdesk-check-in-out.component.*       # Tích hợp Preview Early Check-in tự động, trạng thái từng phòng + gợi ý phòng sạch, Hybrid waiver (trực tiếp / gửi phiếu duyệt), đồng ý phụ thu, tự reload khi phí đổi
│       ├── reservations/
│       │   └── frontdesk-reservations.component.*       # Hiển thị badge/phụ thu Early Check-in & Nhật ký kiểm toán trên chi tiết đơn Lễ tân
│       └── room-timeline/
│           └── room-timeline.component.*                # Hiển thị chỉ báo nhỏ Early Check-in trên thanh lưu trú (thanh đã tự dịch sang PlannedCheckInDateTime)
└── public/booking/my-bookings/
    └── my-bookings.component.*                          # Hiển thị badge nhận phòng sớm & dòng Phụ thu nhận phòng sớm trên chi tiết đơn Khách hàng (không lộ thông tin nội bộ)
```

**Structure Decision**: Kế thừa trọn vẹn cấu trúc phân lớp ABP DDD (`src/BookingHotel.*`, `test/BookingHotel.Domain.Tests`) và Angular Standalone Modules (`angular/src/app/*`). Không tạo thêm project hay bảng CSDL thừa; mọi mở rộng bám sát vị trí chuẩn của `RM-016`, `RM-017`, `RM-018`.

---

## Phased Implementation Roadmap (cho `/speckit.tasks RM-019`)

1. **Giai đoạn A — Domain & Contracts (Core Invariants):**
   - Khai báo Enum trong `BookingHotel.Domain.Shared` và bổ sung thuộc tính trên `Hotel`, `Booking`.
   - Triển khai `EarlyCheckInDomainService` + Value Objects + hoàn thiện bộ unit test `EarlyCheckInDomainServiceTests`.
   - Cập nhật/tạo DTO hợp đồng ở `BookingHotel.Application.Contracts`.
2. **Giai đoạn B — Persistence & Migration:**
   - Cấu hình Fluent API trong `BookingHotelDbContext`, tạo EF Core Migration `Add_Early_CheckIn_Policy_And_Booking_Fields` kèm SQL backfill chính sách mặc định 2 bậc cho cơ sở hiện hữu, chạy `DbMigrator`.
3. **Giai đoạn C — Application Services & HttpApi:**
   - Cập nhật `ManagerHotelProfileAppService` (cấu hình biểu phí nhiều bậc + validate đồng bộ `StandardCheckInTime`).
   - Hardening `OperationalApprovalAppService.CreateAsync` (kiểm tra chi nhánh, lý do >= 5 ký tự, chống trùng phiếu `EarlyCheckIn` trên cùng `BookingId`).
   - Triển khai `PreviewCheckInAsync`, nâng cấp `CheckInAsync` nguyên tử (tính phí, chống lệch giá, Hybrid Waiver, cập nhật `TotalAmount`/`PaymentStatus`, cập nhật `RoomAssignment.PlannedCheckInDateTime`, ghi `StayOperationAuditLog`) và mở rộng `FrontdeskReservationController`.
   - Cập nhật ánh xạ DTO trên `ManagerBookingAppService`, `CustomerBookingAppService` (chỉ 4 trường an toàn), `FrontdeskRoomTimelineAppService`.
4. **Giai đoạn D — Localization & Angular UI (3 Portals):**
   - Khai báo đầy đủ khóa song ngữ tại `vi.json`, `en.json`, `fallback-localizations.ts`.
   - Nâng cấp `/manager/hotel-profile` (UI cấu hình bậc phí dùng `<bh-searchable-select>`).
   - Nâng cấp `FrontdeskApprovalModalComponent` + `/frontdesk/check-in-out` (Preview + phòng sạch + Hybrid Waiver + chống lệch phí).
   - Cập nhật hiển thị Early Check-in & Audit Log trên `/frontdesk/reservations`, `/frontdesk/room-timeline`, `/manager/bookings`, và `/my-bookings`.
5. **Giai đoạn E — Verification & Polish:**
   - Chạy `BookingHotel.Domain.Tests` (100% PASS), `dotnet build` (`0` warnings/errors), Angular `ngc --noEmit` (`0` errors), xác minh zero native `<select>`, zero fixed text, và kiểm thử thực tế theo [quickstart.md](./quickstart.md).

---

## Complexity Tracking

Không có vi phạm Hiến pháp nào cần biện minh (0 violations — toàn bộ 11/11 cổng Hiến pháp đều PASS).

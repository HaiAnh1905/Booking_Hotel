# Kế Hoạch Triển Khai Kỹ Thuật: Nhận Ưu Đãi Nền Tảng, Ví Voucher & Cộng Dồn Khi Đặt Phòng (RM-041)

**Branch:** `041-customer-platform-deals-wallet` | **Date:** 2026-12-22 | **Spec:** [spec.md](./spec.md)  
**Input:** Feature specification from `specs/041-customer-platform-deals-wallet/spec.md`  
**Database Migrations:** **1 EF Core Migration** (`Add_Customer_Claimed_Promotions_And_Booking_Platform_Fields` — tạo bảng Host `AppCustomerClaimedPromotions` và mở rộng `AppBookings` thêm 3 cột đối soát ưu đãi nền tảng)

---

## Summary

Hoàn thiện trọn vẹn luồng **Săn & Nhận Ưu đãi Toàn Nền tảng (`RM-040`), Ví Ưu đãi Cá nhân và Cộng dồn Nối tiếp 2 Tầng Khuyến mãi trên `/booking`** dành cho Khách hàng chuẩn Concept **Booking Hotel** (`#990000` / `#000000` / `#FFFFFF`), tuân thủ tuyệt đối 3 quyết định đã chốt:
- **Q1 (`B`):** Bắt buộc khách hàng bấm **Nhận ưu đãi** vào Ví trước khi chọn áp dụng trên `/booking`; Backend từ chối bằng `BookingHotel:PlatformPromotionNotClaimed` nếu chưa nhận.
- **Q2 (`Custom`):** Cộng dồn nối tiếp 4 bước (`HotelDiscount` trên `OriginalPrice` → `AfterHotel` → `PlatformDiscount` trên `AfterHotel` → `FinalAmount`), cả hai mã đều kiểm tra `MinOrderAmount` trên `OriginalPrice` ban đầu, chặn cứng khi `FinalAmount < 10.000 ₫` (không tự cắt voucher), lưu tách riêng `DiscountAmount` (Khách sạn) và `PlatformDiscountAmount` (Nền tảng) trên `Booking` phục vụ đối soát Platform ↔ Hotel.
- **Q3 (`A`):** Bấm Nhận ưu đãi không trừ `UsedCount` trước (chỉ trừ khi chốt đơn, hoàn lượt khi hủy/từ chối/quá hạn), và trưng bày ưu đãi tại cả **Trang Ưu đãi & Ví riêng (`/deals`)** lẫn **Khối Ưu đãi nổi bật trên Trang chủ (`/`)**.

---

## Technical Context

- **Language/Version:** C# / .NET 10 (ABP Framework 10.7+), Strict TypeScript / Angular Standalone Components.
- **Primary Dependencies:** ABP Framework (`Volo.Abp.Ddd.Domain`, `Volo.Abp.EntityFrameworkCore`, `@abp/ng.core`), EF Core, `IStayInventoryLockProvider`, Angular Signals, Shared UI (`<bh-modal>`, `<bh-empty-state>`, `<bh-loading-spinner>`, `BhDatePipe`, `BhToastrService`).
- **Storage:** SQL Server qua 1 EF Core Migration mới (`AppCustomerClaimedPromotions` cấp Host + 3 cột `PlatformPromotionId`, `PlatformPromotionCode`, `PlatformDiscountAmount` trên `AppBookings`).
- **Testing:** xUnit + ABP EF Core Integration Tests (`CustomerPlatformPromotionTests` + hồi quy `CustomerBookingPromotionTests` & `SystemPromotionAppServiceTests`), Angular `npx ngc -p tsconfig.app.json --noEmit`, `npm run sync:i18n`.
- **Target Platform:** Web Application (ASP.NET Core API + Angular SPA, Desktop & Mobile responsive).
- **Project Type:** Full-stack DDD Web Application (ABP Layered Architecture + Angular SPA).
- **Performance Goals:** Tải danh sách ưu đãi / Ví và xem trước tính cộng dồn < 250ms cục bộ; khóa đồng thời chống race condition theo `(HotelId, RoomTypeId)`.
- **Constraints:** Customer-only enforcement, Zero IDOR theo `CurrentUser.GetId()`, 100% Backend-Authoritative, Zero Mock Data, Zero Hardcoded Text (song ngữ VI/EN), Zero Native Controls.
- **Scale/Scope:** 1 trang mới `/deals` (2 tab Săn ưu đãi & Ví của tôi), 1 khối mới trên Trang chủ `/`, nâng cấp `/booking`, `/booking/confirmation/:id`, `/my-bookings`, 1 AppService/Controller mới + mở rộng `CustomerBookingAppService` & 4 luồng hoàn lượt.

---

## Constitution Check

*GATE: Đã kiểm tra trước Phase 0 và tái kiểm tra sau Phase 1 Design.*

| Điều khoản Hiến pháp | Trạng thái | Ghi chú tuân thủ |
| --- | --- | --- |
| **I. Kiến trúc phân lớp DDD & ABP** | PASS | `Domain.Shared` (Enums, i18n), `Domain` (`CustomerClaimedPromotion`, `Booking`, `PromotionDomainService`), `Application.Contracts` (DTOs, Interfaces), `Application` (`CustomerPlatformPromotionAppService`, `CustomerBookingAppService` + 4 luồng refund), `EntityFrameworkCore` (DbSet, Mapping, Migration), `HttpApi` (`CustomerPlatformPromotionController`). |
| **II. Contract-First & Bảo mật mặc định** | PASS | DTO định kiểu mạnh; `[Authorize]` + kiểm tra Customer-only & Zero IDOR cho Ví/Nhận mã/Đặt phòng; Unique Index chống nhận trùng. |
| **III. Quản lý CSDL qua EF Core Migrations** | PASS | 1 Migration duy nhất áp dụng qua `BookingHotel.DbMigrator`. |
| **IV. Chuẩn hóa Frontend Angular** | PASS | Strict TypeScript, Signals, Thin Presentation Layer — mọi phép tính nối tiếp do Backend trả về. |
| **V. Đa ngôn ngữ & Cấm Fixed Text** | PASS | 100% chuỗi hiển thị và mã lỗi mới có đủ cả `vi.json`, `en.json` và đồng bộ `npm run sync:i18n`. |
| **VI. Backend-Authoritative** | PASS | Kiểm tra đã nhận trong Ví (`Q1: B`), `MinOrderAmount` trên giá gốc, công thức nối tiếp 4 bước, sàn `10.000 ₫` không tự cắt (`Q2: Custom`), tăng/hoàn `UsedCount` nguyên tử hoàn toàn tại Backend. |
| **VII. Concept Màu Sắc Theo Phân Hệ** | PASS | Cổng Khách hàng tuân thủ tuyệt đối Đỏ sẫm `#990000`, Đen `#000000`, Nền Trắng `#FFFFFF`. |
| **VIII. Tên Thương Hiệu `Booking Hotel`** | PASS | Viết tách rời `Booking Hotel` trên toàn bộ giao diện & i18n. |
| **X. Zero Mock Data** | PASS | Khối Trang chủ, `/deals`, Ví và `/booking` lấy 100% từ DB thật; trạng thái trống dùng `<bh-empty-state>` (khối Trang chủ ẩn gọn nếu chưa có ưu đãi). |
| **XI. Đánh dấu trường bắt buộc (`*` đỏ)** | PASS | Áp dụng nhất quán trên mọi trường nhập nếu có. |

*Kết quả Gate:* **10/10 PASS — Không có ngoại lệ cần ghi vào Complexity Tracking.**

---

## Project Structure

### Documentation (this feature)

```text
BookingHotel/specs/041-customer-platform-deals-wallet/
├── spec.md                                   # Đặc tả đã chốt (Q1: B, Q2: Custom, Q3: A)
├── plan.md                                   # Kế hoạch kỹ thuật (tệp này)
├── research.md                               # Phase 0 — Phân tích & quyết định kỹ thuật
├── data-model.md                             # Phase 1 — CustomerClaimedPromotion & Booking extensions
├── quickstart.md                             # Phase 1 — Hướng dẫn kiểm chứng tự động & E2E
├── contracts/
│   └── customer-platform-deals-api.md        # Phase 1 — Hợp đồng REST API
├── checklists/
│   └── requirements.md                       # Checklist chất lượng spec (16/16 PASS)
└── tasks.md                                  # Phase 2 — Tạo bởi /speckit.tasks RM-041
```

### Source Code (repository root: `BookingHotel/`)

```text
src/
├── BookingHotel.Domain.Shared/
│   ├── Promotions/
│   │   └── PromotionEnums.cs                              # + CustomerWalletVoucherStatus
│   └── Localization/BookingHotel/
│       ├── vi.json                                        # + CustomerDeals:*, CustomerBooking:PlatformPromo*, mã lỗi mới
│       └── en.json                                        # + Bản dịch tiếng Anh 1-1
├── BookingHotel.Domain/
│   ├── Promotions/
│   │   ├── CustomerClaimedPromotion.cs                    # [NEW] Thực thể cấp Host lưu Ví ưu đãi khách hàng
│   │   └── PromotionDomainService.cs                      # + EvaluatePlatformDiscount & TryEvaluatePlatformDiscount (Q2 Custom)
│   └── Bookings/
│       └── Booking.cs                                     # + PlatformPromotionId, PlatformPromotionCode, PlatformDiscountAmount
├── BookingHotel.Application.Contracts/
│   ├── PublicPromotions/
│   │   ├── CustomerPlatformPromotionDtos.cs               # [NEW] PublicPlatformPromotionDto, ClaimResultDto, WalletDto
│   │   └── ICustomerPlatformPromotionAppService.cs        # [NEW] GetPublicListAsync, ClaimAsync, GetMyWalletAsync
│   └── PublicBookings/Dtos/
│       └── CustomerBookingDtos.cs                         # + ClaimedPlatformPromotions, PlatformPromotionCode, PlatformDiscountAmount, AfterHotelAmount
├── BookingHotel.Application/
│   ├── PublicPromotions/
│   │   └── CustomerPlatformPromotionAppService.cs         # [NEW] Săn ưu đãi, Claim idempotent (không trừ UsedCount), Ví Zero IDOR
│   ├── PublicBookings/
│   │   └── CustomerBookingAppService.cs                   # + PrepareAsync(ClaimedPlatformPromotions), PreviewPromotionAsync(stacking), CreateAsync(stacking+UsedCount), CancelAsync(refund)
│   ├── Payments/
│   │   └── PendingPaymentExpirationWorker.cs              # + Hoàn PlatformPromotion.UsedCount khi quá hạn PendingPayment
│   ├── Manager/Bookings/
│   │   └── ManagerBookingAppService.cs                    # + Hoàn PlatformPromotion.UsedCount khi Manager hủy/từ chối
│   └── Frontdesk/
│       └── FrontdeskReservationAppService.cs              # + Hoàn PlatformPromotion.UsedCount khi Lễ tân hủy
├── BookingHotel.EntityFrameworkCore/
│   ├── EntityFrameworkCore/
│   │   └── BookingHotelDbContext.cs                       # + DbSet<CustomerClaimedPromotion>, AppCustomerClaimedPromotions, Booking columns & index
│   └── Migrations/
│       └── *_Add_Customer_Claimed_Promotions_And_Booking_Platform_Fields.cs  # [NEW] 1 Migration duy nhất
└── BookingHotel.HttpApi/
    └── Controllers/PublicPromotions/
        └── CustomerPlatformPromotionController.cs         # [NEW] /api/app/public/platform-promotions

test/
└── BookingHotel.EntityFrameworkCore.Tests/
    └── PublicBookings/
        └── CustomerPlatformPromotionTests.cs              # [NEW] Integration tests đầy đủ Q1(B), Q2(Custom), Q3(A), refund, idempotency

angular/src/app/
├── app.routes.ts                                          # + Route 'deals' (CustomerDealsComponent)
├── layout/customer/
│   ├── customer-layout.component.ts/.html                 # + Link Header 'Ưu đãi' (/deals) & dropdown 'Ví ưu đãi của tôi' (/deals?tab=wallet)
├── home/
│   └── home.component.ts/.html/.scss                      # + Khối Ưu đãi Toàn Nền tảng nổi bật (Q3: A)
├── public/
│   ├── services/
│   │   ├── customer-platform-promotion.service.ts         # [NEW] Gọi /api/app/public/platform-promotions
│   │   └── customer-booking.service.ts                    # + Cập nhật previewPromotion & create hỗ trợ platformPromotionCode
│   ├── models/
│   │   └── customer-booking.models.ts                     # + Interface ClaimedPlatformPromotion, PlatformDiscountAmount, AfterHotelAmount
│   ├── deals/
│   │   ├── customer-deals.component.ts/.html/.scss        # [NEW] Trang /deals gồm Tab Săn ưu đãi & Tab Ví ưu đãi của tôi
│   └── booking/
│       ├── booking-checkout/                              # + Khu vực Ưu đãi Nền tảng từ Ví (Q1: B) + hiển thị cộng dồn nối tiếp 4 bước (Q2: Custom)
│       ├── booking-confirmation/                          # + Hiển thị tách 2 dòng Giảm Khách sạn & Ưu đãi Nền tảng
│       └── my-bookings/                                   # + Hiển thị tách 2 dòng Giảm Khách sạn & Ưu đãi Nền tảng
└── shared/localization/
    └── fallback-localizations.ts                          # Cập nhật qua npm run sync:i18n
```

---

## Complexity Tracking

*Không có vi phạm Hiến pháp nào cần ngoại lệ.*

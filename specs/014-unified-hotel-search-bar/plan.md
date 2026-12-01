# Implementation Plan: Thanh Tìm Kiếm Khách Sạn Hợp Nhất 3 Ô & Bảo Toàn Phiên Tìm Kiếm

**Branch**: `014-unified-hotel-search-bar` | **Date**: 2026-11-25 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `/specs/014-unified-hotel-search-bar/spec.md` (with 3/3 clarifications integrated from `/speckit-clarify`)

---

## Summary

Nâng cấp trải nghiệm tìm kiếm khách sạn trên **Trang chủ (`/`)** và **Trang danh sách khách sạn (`/hotels`)** thành **thanh tìm kiếm hợp nhất 3 ô** (theo bố cục ảnh 2 & ảnh 3, giữ nguyên nhận diện Khách hàng Đỏ sẫm `#990000` & Đen `#000000` của **Booking Hotel**, sử dụng Bootstrap Icons loại bỏ hoàn toàn lỗi ô vuông `[X]`):
1. **Component dùng chung `<bh-hotel-search-bar>`** (`variant="hero"` trên Trang chủ, `variant="compact"` trên Trang danh sách):
   - **Ô 1 — Địa điểm muốn đến** (*bắt buộc nhập khi bấm Tìm kiếm, gắn dấu `*` đỏ bình thường theo Hiến pháp XI*): nhập tự do thành phố/đất nước/tên khách sạn kèm gợi ý điểm đến thực tế từ CSDL và nút xóa nhanh.
   - **Ô 2 — Ngày nhận phòng và trả phòng (gộp 1 ô)**: hiển thị gọn ngày nhận – ngày trả kèm số đêm theo ngôn ngữ hiện hành (`Intl.DateTimeFormat`), mở **Calendar Range Picker Popover** tương tác chọn cả ngày nhận và ngày trả trong 1 khung.
   - **Ô 3 — Khách và Phòng (gộp 1 ô)**: hiển thị `Người lớn, Trẻ em, Phòng`, mở **Stepper Popover** tăng/giảm (`Adults 1..20`, `Children 0..10`, `Rooms 1..min(10, Adults)`, tổng khách `<= 20`).
2. **Vòng đời lưu giữ & tự xóa phiên tìm kiếm (`ListingSearchSessionService`)**:
   - Sử dụng `window.sessionStorage` (`bh_hotel_listing_search_session_v1`) để **bảo toàn 100%** tiêu chí 3 ô khi nhấn `F5` / làm mới trang tại `/hotels`, cập nhật ngay khi sửa trực tiếp trên `/hotels`, **tự xóa sạch** trong `HotelListComponent.ngOnDestroy()` khi rời khỏi `/hotels` sang bất kỳ route nào khác, và tự hủy hoàn toàn khi đóng tab/trình duyệt.
   - Mở **Trang chi tiết khách sạn (`/hotels/:id`)** ở **tab trình duyệt mới** (`target="_blank"`) khi người dùng chọn khách sạn từ `/hotels`, giúp tab danh sách không bị rời trang và giữ nguyên tiêu chí tìm kiếm.
3. **Mở rộng Backend kiểm tra số `Rooms` + sức chứa `TotalGuests`**:
   - Bổ sung tham số `Rooms` (`1..10`, mặc định `1`) vào `PublicHotelDiscoveryDomainService`, `PublicHotelAppService`, và DTOs; đánh giá sức chứa mỗi phòng $\lceil \text{TotalGuests} / \text{Rooms} \rceil$ và số phòng trống thực tế `>= Rooms` (thêm mã `PublicRateUnavailableReason.InsufficientRooms = 6`), không cần EF Core migration mới.

---

## Technical Context

**Language/Version**: C# / .NET 10 (ABP v10.7+), TypeScript 6.x / Angular 22 Standalone Components with Signals  
**Primary Dependencies**: Existing ABP Framework (`Volo.Abp.Ddd.Domain`, `@abp/ng.core`), Bootstrap 5 + Bootstrap Icons (`bi-*`), existing `PublicHotelService` & `BhToastrService` — **zero new npm/NuGet packages**  
**Storage**: Existing EF Core tables (no migrations) + browser `window.sessionStorage` (tab-scoped listing search state)  
**Testing**: xUnit + Shouldly (`PublicHotelDiscoveryDomainServiceTests`), `dotnet build`, `npx ngc -p tsconfig.app.json --noEmit`, `npm run build`  
**Target Platform**: Responsive Web SPA (Desktop / Tablet / Mobile) + ASP.NET Core REST API  
**Project Type**: Full-stack Web Application (ABP DDD Backend + Angular SPA Frontend)  
**Performance Goals**: Instant popover interaction (`< 50ms`), search result refresh `< 2s` (`SC-004`)  
**Constraints**: Zero Mock Data, Zero Fixed Text (full VI/EN localization), Customer `#990000` / `#000000` palette, Brand Name `Booking Hotel` spaced, Required field red `*` normal weight, Zero broken icons (`[X]`), Backend-Authoritative room & capacity availability  
**Scale/Scope**: 1 Backend domain/DTO extension + unit tests, 1 reusable Angular `<bh-hotel-search-bar>` component, 1 `ListingSearchSessionService`, updates to `HomeComponent`, `HotelListComponent`, `HotelDetailComponent`, and bilingual localization files

---

## Constitution Check

*GATE: Evaluated before Phase 0 research and re-checked after Phase 1 design.*

| Principle | Gate Requirement | Pre-Design | Post-Design |
|-----------|-----------------|------------|-------------|
| **I. DDD & ABP Layers** | Multi-room & occupancy rules in `Domain`; DTOs in `Contracts`; orchestration in `Application`. | PASS | PASS — `PublicHotelDiscoveryDomainService` owns `Rooms` validation, `MinRequiredOccupancyPerRoom`, and `InsufficientRooms`. |
| **II. Contract-First & Security** | `[Range(1, 10)]` on `Rooms`; `[AllowAnonymous]` public read-only endpoints; zero internal field leakage. | PASS | PASS — Validated DTOs + zero internal data exposure. |
| **III. EF Core Migrations** | No manual DB changes. | PASS | PASS — Zero schema changes needed. |
| **IV. Angular Thin Frontend** | Strict TypeScript, Signals, zero client-side price/availability fabrication. | PASS | PASS — All availability & pricing verified on Backend; Frontend only manages 3-box UX & tab session state. |
| **V. Zero Fixed Text & Domain Integrity** | All new keys in `vi.json`, `en.json`, `fallback-localizations.ts`; Domain unit tests updated. | PASS | PASS — Full VI/EN parity for calendar, guest/room steppers, validation toasts, and `InsufficientRooms` + xUnit tests. |
| **VI. Backend-Authoritative** | Multi-room availability & capacity verified solely by Backend. | PASS | PASS — `Rooms` & `TotalGuests` checked in `PublicHotelDiscoveryDomainService` & `PublicHotelAppService`. |
| **VII. Role-Based UI Concept** | Customer Portal uses `#990000` + `#000000` on clean light surface (adapting reference layout, not blue theme). | PASS | PASS — 3-box search bar & calendar range highlights use `#990000` / `#000000`. |
| **VIII. Brand Naming** | Always spaced `Booking Hotel`. | PASS | PASS — Preserved across UI and i18n. |
| **IX. Auth & Session Security** | Session storage holds only non-sensitive search criteria; cleared on leave/close. | PASS | PASS — Zero credentials/tokens touched; `sessionStorage` cleared on leave & tab close. |
| **X. Zero Mock Data** | City suggestions populated strictly from active DB hotels (`GET /api/app/public/hotels/cities`). | PASS | PASS — Zero hardcoded city arrays. |
| **XI. Required Field UI Standard** | Red `*` (`<span class="text-danger">*</span>`) with normal-weight dark label on mandatory Box 1, Box 2, Box 3. | PASS | PASS — Normal-weight `#1e293b` labels + red `*` on all 3 required fields. |

**Gate Result**: **ALL 11 CONSTITUTION PRINCIPLES PASS (0 violations)**.

---

## Project Structure

### Documentation (this feature)

```text
specs/014-unified-hotel-search-bar/
├── spec.md                                        # Clarified feature specification (3/3)
├── plan.md                                        # This implementation plan
├── research.md                                    # Phase 0 decisions (icons, sessionStorage lifecycle, calendar, multi-room)
├── data-model.md                                  # Phase 1 domain/DTO extensions & UnifiedHotelSearchCriteria
├── quickstart.md                                  # Phase 1 automated & manual validation guide
├── contracts/
│   └── unified-search-bar-contracts.md            # Phase 1 component, session & API contracts
├── checklists/
│   └── requirements.md                            # Spec quality checklist (16/16 pass)
└── tasks.md                                       # Phase 2 output (/speckit-tasks)
```

### Source Code (repository root: `d:\DFT\Booking_Hotel\BookingHotel`)

```text
src/
├── BookingHotel.Domain.Shared/
│   ├── PublicHotels/
│   │   └── PublicHotelEnums.cs                    # Add PublicRateUnavailableReason.InsufficientRooms = 6
│   └── Localization/BookingHotel/
│       ├── vi.json                                # Add 3-box search, calendar, stepper, InsufficientRooms & error keys
│       └── en.json                                # Matching English keys
│
├── BookingHotel.Domain/
│   └── PublicHotels/
│       └── PublicHotelDiscoveryDomainService.cs   # Add Rooms support, MinRequiredOccupancyPerRoom, InsufficientRooms
│
├── BookingHotel.Application.Contracts/
│   └── PublicHotels/Dtos/
│       ├── GetPublicHotelsInput.cs                # Add [Range(1, 10)] Rooms
│       ├── GetPublicHotelDetailInput.cs           # Add [Range(1, 10)] Rooms
│       └── PublicHotelDtos.cs                     # Add Rooms to PublicHotelListResultDto & PublicHotelDetailDto
│
└── BookingHotel.Application/
    └── PublicHotels/
        └── PublicHotelAppService.cs               # Pass Rooms into domain service & compute multi-room HasBookableRooms

test/
└── BookingHotel.Domain.Tests/
    └── PublicHotels/
        └── PublicHotelDiscoveryDomainServiceTests.cs # Add multi-room validation, occupancy split & InsufficientRooms tests

angular/src/app/
├── shared/localization/
│   └── fallback-localizations.ts                  # Sync VI/EN fallback keys for 014
├── public/
│   ├── models/
│   │   └── public-hotel.models.ts                 # Add UnifiedHotelSearchCriteria, Rooms fields, InsufficientRooms enum
│   ├── services/
│   │   ├── public-hotel.service.ts                # Forward rooms param to GET /hotels and GET /hotels/{id}
│   │   └── listing-search-session.service.ts      # NEW: tab-scoped sessionStorage save/load/clear + date/guest sanitization
│   ├── components/
│   │   └── hotel-search-bar/
│   │       ├── bh-hotel-search-bar.component.ts   # NEW: 3-box unified bar + dual-month calendar range picker + guests/rooms stepper
│   │       ├── bh-hotel-search-bar.component.html # NEW: 'hero' & 'compact' variants with Bootstrap Icons & red '*' labels
│   │       └── bh-hotel-search-bar.component.scss # NEW: Customer #990000/#000000 responsive styles & popovers
│   └── hotels/
│       ├── hotel-list/
│       │   ├── hotel-list.component.ts            # Integrate <bh-hotel-search-bar variant="compact">, ListingSearchSessionService (persist on F5, clear in ngOnDestroy), open Detail in new tab
│       │   ├── hotel-list.component.html          # Replace old 4-field strip with compact 3-box search bar + rooms context
│       │   └── hotel-list.component.scss          # Refine banner spacing for compact 3-box search bar
│       └── hotel-detail/
│           ├── hotel-detail.component.ts          # Support rooms query param & InsufficientRooms reason key
│           └── hotel-detail.component.html        # Display Rooms selector/summary & InsufficientRooms badge
└── home/
    ├── home.component.ts                          # Integrate <bh-hotel-search-bar variant="hero"> + save to ListingSearchSessionService → /hotels
    ├── home.component.html                        # Replace old 4-field card with unified 3-box search bar
    └── home.component.scss                        # Refine hero search container spacing for 3-box bar
```

**Structure Decision**: Extends the existing RM-013 `PublicHotels` Backend modules and `angular/src/app/public/` folder cleanly by adding one reusable `<bh-hotel-search-bar>` component and one `ListingSearchSessionService`, avoiding any duplicate datepicker/stepper logic between Home and Hotel Listing.

---

## Complexity Tracking

*No Constitution violations — table intentionally left empty.*

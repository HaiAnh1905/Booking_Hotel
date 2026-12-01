# Implementation Plan: 3 Trang Cơ Bản Dành Cho Khách Hàng (RM-013)

**Branch**: `013-customer-hotel-discovery` | **Date**: 2026-11-25 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `/specs/013-customer-hotel-discovery/spec.md` (with 3/3 clarifications integrated from `/speckit-clarify RM-013`)

---

## Summary

Thiết kế và triển khai trọn gói **3 trang khám phá khách sạn công khai dành cho Khách hàng** trên nền tảng **Booking Hotel**:
1. **Trang chủ (`/`)**: Nâng cấp `HomeComponent` với thanh tìm kiếm nhanh (điểm đến/tên khách sạn, ngày nhận–trả, số khách), khu vực **Khách sạn nổi bật** lấy 100% từ dữ liệu khách sạn đang hoạt động thực tế trong CSDL và khu vực giới thiệu tiện ích nền tảng.
2. **Trang danh sách khách sạn (`/hotels`)**: Tìm kiếm, lọc đa tiêu chí (từ khóa, thành phố sinh động từ CSDL, hạng sao 1–5, khoảng giá mỗi đêm, ngày nhận–trả phòng, số khách), sắp xếp 4 tiêu chí, phân trang và đồng bộ toàn bộ tiêu chí lên URL query params.
3. **Trang xem chi tiết khách sạn & danh sách hạng phòng (`/hotels/:id`)**: Hồ sơ công khai đầy đủ của khách sạn (đọc cả `ExtraProperties`: mô tả, tiện ích, nội quy), thanh cập nhật ngày lưu trú & số khách tại chỗ, danh sách **Hạng phòng** kèm số phòng trống thực tế (tuyệt đối ẩn số phòng vật lý nội bộ), bảng **Gói giá đang mở bán** tính tại Backend (tái sử dụng `RoomPricingDomainService` RM-011 + fallback **Giá tiêu chuẩn** từ `BasePrice` khi chưa bật `HotelRatePlan`), kiểm tra `CTA`/`CTD` & sức chứa, và **Modal Tóm tắt lựa chọn lưu trú** (`<bh-modal>`, không tạo booking giả).

Kiến trúc áp dụng **0 thay đổi lược đồ CSDL** (không cần EF Core migration mới), tách biệt hoàn toàn một nhánh dịch vụ đọc công khai `PublicHotels` (`[AllowAnonymous]`) xuyên tenant (`DataFilter.Disable<IMultiTenant>()` kết hợp lọc `HotelStatus.Operating` và Tenant đang tồn tại), cùng `PublicHotelDiscoveryDomainService` được kiểm thử đơn vị đầy đủ trong `BookingHotel.Domain.Tests`.

---

## Technical Context

**Language/Version**: C# / .NET 10 (Backend ABP v10.7+), TypeScript 5.x / Angular 19+ Standalone Components with Signals (Frontend)  
**Primary Dependencies**: ABP Framework (`Volo.Abp.Ddd.Domain`, `Volo.Abp.MultiTenancy`, `Volo.Abp.TenantManagement`, `Volo.Abp.AspNetCore.Mvc`), Entity Framework Core, `@abp/ng.core`, Bootstrap 5 + FontAwesome 6, shared `<bh-*>` UI components (`bh-modal`, `bh-empty-state`, `bh-loading-spinner`, `BhToastrService`)  
**Storage**: Existing SQL Server / EF Core tables (`AppHotels`, `AbpTenants`, `AppRoomTypes`, `AppRooms`, `AppRoomClosures`, `AppRatePlans`, `AppHotelRatePlans`, `AppRoomPriceOverrides`, `AppBookings`, `AppRoomAssignments`) — **no new migrations required**  
**Testing**: xUnit + Shouldly (`BookingHotel.Domain.Tests` for `PublicHotelDiscoveryDomainServiceTests`), `dotnet build`, `npx ngc -p tsconfig.app.json --noEmit`, `npm run build`  
**Target Platform**: Web application (Responsive Desktop / Tablet / Mobile browsers) + ASP.NET Core REST API  
**Project Type**: Full-stack Web Application (ABP DDD Backend + Angular SPA Frontend)  
**Performance Goals**: Listing search/filter and Detail date-change recalculation respond in `< 2s` (`SC-004`); batched repository queries per request (zero N+1 queries per room/hotel)  
**Constraints**: Zero Mock/Fake Data, Zero Fixed Text (full VI/EN localization), Backend-Authoritative pricing & availability, Customer Concept `#990000` + `#000000`, Brand Name `Booking Hotel` spaced, Zero internal data exposure (no room numbers, staff, bookings, internal notes, or pricing audit logs)  
**Scale/Scope**: 1 Domain Service, 1 Public AppService + 1 Explicit HttpApi Controller (4 GET endpoints), 1 Angular Public Service, 3 Customer Pages (`HomeComponent`, `HotelListComponent`, `HotelDetailComponent`) + `CustomerLayoutComponent` nav updates + bilingual localization keys

---

## Constitution Check

*GATE: Evaluated before Phase 0 research and re-checked after Phase 1 design.*

| Principle | Gate Requirement | Pre-Design Status | Post-Design Verification |
|-----------|-----------------|-------------------|--------------------------|
| **I. DDD & ABP Layered Architecture** | Domain logic in `Domain`, DTOs/Interfaces in `Application.Contracts`, orchestration in `Application`, REST controller in `HttpApi`. | PASS | Verified: `PublicHotelDiscoveryDomainService` in `Domain`, `IPublicHotelAppService` & DTOs in `Application.Contracts`, `PublicHotelAppService` in `Application`, `PublicHotelController` in `HttpApi`. |
| **II. Contract-First & Security by Default** | Validated DTOs (`[Range]`, `[StringLength]`), explicit auth attribute, zero data leakage. | PASS | Verified: Explicit `[AllowAnonymous]` on read-only public discovery endpoints (`FR-001`) with dedicated public DTOs stripping all internal fields (`TenantId`, `ManagerName`, `RoomNumber`, `Booking`, `InternalGuestNote`). |
| **III. EF Core Migrations** | No manual DBMS edits; schema changes via EF Core migrations. | PASS | Verified: Zero schema changes needed; reuses existing entities & `Hotel.ExtraProperties`. |
| **IV. Angular Thin Frontend** | Strict TypeScript, strong-typed service, Signals, zero client-side financial calculation. | PASS | Verified: `PublicHotelService` strong-typed against contracts; all nightly prices, stay totals, availability counts, and `CTA`/`CTD` flags computed by Backend. |
| **V. Zero Fixed Text & Domain Integrity** | 100% localized in `vi.json`, `en.json`, `fallback-localizations.ts`; Domain unit tests in `BookingHotel.Domain.Tests`. | PASS | Verified: Dedicated `PublicDiscovery:*` keys across all 3 localization files + `PublicHotelDiscoveryDomainServiceTests` in `BookingHotel.Domain.Tests`. |
| **VI. Backend-Authoritative Pricing & State** | Pricing, stay totals, and availability computed solely on server. | PASS | Verified: Reuses `RoomPricingDomainService` inside `PublicHotelDiscoveryDomainService`; Stay Selection Summary Modal displays server-calculated total only. |
| **VII. Role-Based UI Concept** | Customer Portal uses `#990000` (Deep Red) + `#000000` (Black) on clean light surfaces. | PASS | Verified: All 3 pages render inside `CustomerLayoutComponent` using `--bh-brand-red` (`#990000`), `#000000` dark accents, and clean white/light cards. |
| **VIII. Brand Naming Standard** | Always spaced `Booking Hotel` (never `BookingHotel` in UI/i18n). | PASS | Verified: Checked across hero badge, page titles, breadcrumbs, empty states, and i18n strings. |
| **IX. Auth & Session Security** | Zero credential pre-filling; anonymous browsing supported. | PASS | Verified: No auth form modifications; summary modal merely links unauthenticated visitors to `/auth/login` or `/auth/register`. |
| **X. Zero Mock / Fake Data** | 100% real DB-driven data + `<bh-empty-state>`. | PASS | Verified: Removes legacy `SampleRoom` placeholder from `HomeComponent`; all 3 pages bind strictly to `PublicHotelController` APIs and render `<bh-empty-state>` when 0 results exist. |
| **XI. Required Field UI Standard** | Red `*` (`<span class="text-danger">*</span>`) with normal-weight dark labels. | PASS | Verified: Required stay criteria fields (Check-in, Check-out, Guests) follow `<label class="form-label">... <span class="text-danger">*</span></label>` with normal font-weight and dark text. |

**Gate Result**: **ALL 11 CONSTITUTION PRINCIPLES PASS (0 violations)** — No entries required in Complexity Tracking.

---

## Project Structure

### Documentation (this feature)

```text
specs/013-customer-hotel-discovery/
├── spec.md                                    # Feature specification (clarified 3/3)
├── plan.md                                    # This implementation plan
├── research.md                                # Phase 0 technical decisions
├── data-model.md                              # Phase 1 entities, value objects, DTOs, invariants
├── quickstart.md                              # Phase 1 validation & test scenarios
├── contracts/
│   └── public-hotel-discovery-api.md          # Phase 1 REST API & route contracts
├── checklists/
│   └── requirements.md                        # Spec quality checklist (16/16 pass)
└── tasks.md                                   # Phase 2 output (/speckit-tasks RM-013)
```

### Source Code (repository root: `d:\DFT\Booking_Hotel\BookingHotel`)

```text
src/
├── BookingHotel.Domain.Shared/
│   ├── PublicHotels/
│   │   └── PublicHotelEnums.cs                # PublicHotelSortBy, PublicRateUnavailableReason
│   └── Localization/BookingHotel/
│       ├── vi.json                            # Bilingual Vietnamese keys (PublicDiscovery:*, Menu:Hotels, Error codes)
│       └── en.json                            # Bilingual English keys
│
├── BookingHotel.Domain/
│   └── PublicHotels/
│       └── PublicHotelDiscoveryDomainService.cs # Stay validation, availability counting, rate quoting + Standard Base Rate fallback
│
├── BookingHotel.Application.Contracts/
│   └── PublicHotels/
│       ├── IPublicHotelAppService.cs          # Public discovery service interface
│       └── Dtos/
│           ├── GetPublicHotelsInput.cs        # Search/filter/sort/paging input DTO
│           ├── GetPublicHotelDetailInput.cs   # Detail date/guest input DTO
│           ├── PublicHotelSummaryDto.cs       # Featured & listing card DTO
│           ├── PublicFeaturedHotelsDto.cs     # Home featured payload DTO
│           ├── PublicHotelListResultDto.cs    # Paged listing + cities + stay window DTO
│           ├── PublicHotelDetailDto.cs        # Full hotel profile + room types DTO
│           ├── PublicRoomTypeDetailDto.cs     # Room type specs + availability + quotes DTO
│           └── PublicRatePlanQuoteDto.cs      # Rate plan pricing + CTA/CTD + availability DTO
│
├── BookingHotel.Application/
│   └── PublicHotels/
│       └── PublicHotelAppService.cs           # Cross-tenant [AllowAnonymous] read service (batched queries, zero N+1)
│
└── BookingHotel.HttpApi/
    └── Controllers/PublicHotels/
        └── PublicHotelController.cs           # [AllowAnonymous] REST controller at api/app/public/hotels

test/
└── BookingHotel.Domain.Tests/
    └── PublicHotels/
        └── PublicHotelDiscoveryDomainServiceTests.cs # Comprehensive unit tests for availability, pricing, fallback & CTA/CTD

angular/src/app/
├── app.routes.ts                              # Register '', 'hotels', 'hotels/:id' under CustomerLayoutComponent
├── layout/customer/
│   └── customer-layout.component.html         # Add 'Danh sách khách sạn' link in desktop nav, mobile drawer, footer
├── shared/localization/
│   └── fallback-localizations.ts              # Sync VI/EN fallback localization keys
├── home/
│   ├── home.component.ts                      # Upgrade to real featured hotels API + full search handover (incl. guests)
│   ├── home.component.html                    # Real featured hotels grid + empty state + "Xem tất cả khách sạn" CTA
│   └── home.component.scss                    # Refined Customer #990000/#000000 styling for featured hotel cards
└── public/
    ├── models/
    │   └── public-hotel.models.ts             # Strong-typed TS interfaces & enums matching Backend DTOs
    ├── services/
    │   └── public-hotel.service.ts            # ABP RestService wrapper for /api/app/public/hotels/*
    └── hotels/
        ├── hotel-list/
        │   ├── hotel-list.component.ts        # Signal-based listing, URL query sync, multi-criteria filters, sort, paging
        │   ├── hotel-list.component.html      # Responsive filter sidebar/drawer, hotel cards, pagination, empty state
        │   └── hotel-list.component.scss      # Customer #990000/#000000 listing styles
        └── hotel-detail/
            ├── hotel-detail.component.ts      # Signal-based hotel detail, stay bar recalculation, Stay Summary Modal
            ├── hotel-detail.component.html    # Full hotel profile, Room Types + Rate Plan quotes, <bh-modal> summary
            └── hotel-detail.component.scss    # Customer #990000/#000000 detail & room quote table styles
```

**Structure Decision**: Follows the established ABP multi-project DDD layout (`Domain.Shared` → `Domain` → `Application.Contracts` → `Application` → `HttpApi`) and Angular standalone feature folder pattern (`angular/src/app/public/hotels/...` rendered inside `CustomerLayoutComponent`). No new projects or database migrations are introduced.

---

## Key Implementation Highlights & Batched Query Strategy

To guarantee `< 2s` response time (`SC-004`) without N+1 database roundtrips:
1. **`PublicHotelAppService` Batched Loading**:
   - Load active `Tenant` IDs once (single query) and filter `Hotel` records (`Status == HotelStatus.Operating` and `(TenantId == null || activeTenantIds.Contains(TenantId.Value))`) inside `using (DataFilter.Disable<IMultiTenant>())`.
   - For the candidate active hotels (or single hotel on Detail), execute **at most 7 bulk queries** (for `RoomType`, `Room`, `RoomClosure`, `RatePlan`, `HotelRatePlan`, `RoomPriceOverride` overlapping `[checkIn, checkOut]`, and active `Booking` + `RoomAssignment` overlapping `[checkIn, checkOut)`), then group in memory by `HotelId` / `RoomTypeId` and delegate all calculations to `PublicHotelDiscoveryDomainService`.
   - Compute `StartingNightlyPrice` & `AvailableRoomCount` before applying `MinPrice`/`MaxPrice` filters and `PriceAsc`/`PriceDesc` sorting, then slice `SkipCount`/`MaxResultCount` cleanly.
2. **Amenity & ExtraProperties Defensive Parsing**:
   - Helper method parses `AmenitiesJson` cleanly whether stored as JSON array `["Wifi","Pool"]` or comma-separated string, deduplicating and trimming blanks.
   - `ShortDescription` truncates `Description` cleanly at word boundary (~180 chars) for listing cards.
3. **Angular UX Polish**:
   - Date inputs enforce `min` = today (`checkIn`) and `min` = `checkIn + 1 day` (`checkOut`), automatically advancing `checkOut` if user selects `checkIn >= checkOut` while still displaying a localized validation toast if manually submitted invalid.
   - All cards use tasteful architectural CSS hero placeholders themed in Deep Red (`#990000`) & Charcoal (`#111111`) with hotel code / star rating badges so cards look crisp and luxury-grade without fake stock images.

---

## Complexity Tracking

*No Constitution violations — table intentionally left empty.*

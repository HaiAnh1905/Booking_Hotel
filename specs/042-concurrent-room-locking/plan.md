# Kế Hoạch Triển Khai Kỹ Thuật: Xử Lý Khóa Phòng Đồng Thời & Chống Đặt Trùng (RM-042)

**Branch:** `042-concurrent-room-locking` | **Date:** 2026-12-23 | **Spec:** [spec.md](./spec.md)  
**Input:** Feature specification from `specs/042-concurrent-room-locking/spec.md`  
**Database Migrations:** **1 EF Core Migration** (`Add_Room_Inventory_Holds_And_Assignment_Concurrency` — tạo bảng `AppRoomInventoryHolds` kèm chỉ mục tối ưu và bổ sung `ConcurrencyStamp` cho `AppRoomAssignments`)

---

## Summary

Triển khai đồng bộ kiến trúc **Khóa Phòng Đồng Thời & Chống Đặt Trùng (Concurrent Room Locking & Anti-Overbooking)** trên toàn hệ thống **Booking Hotel**, tuân thủ tuyệt đối 3 quyết định đã chốt:
- **Q1 (`A`):** **Soft Hold 10 phút** tự động cấp ngay khi Khách hàng bước vào `/booking` (đếm ngược theo đồng hồ máy chủ UTC), chuyển đổi nguyên tử `Active -> Converted` khi chốt đơn `Booking` và nối tiếp liền mạch **15 phút Payment Hold** cho đơn trả trước (`PendingPayment`) mà không tạo khe hở hay trừ trùng tồn kho.
- **Q2 (`A`):** Giới hạn **tối đa 1 phiên giữ phòng đang hoạt động trên mỗi tài khoản Khách hàng** — tải lại (F5) cùng lựa chọn sẽ tái sử dụng phiên hiện có (giữ nguyên `ExpiresAt`), mở lựa chọn khác tự động nhả phiên cũ (`Released`) và cấp phiên mới; riêng đổi ngày trực tiếp trên `/booking` nếu ngày mới hết phòng vẫn bảo toàn phiên cũ.
- **Q3 (`A`):** Nâng cấp `IStayInventoryLockProvider` từ `SemaphoreSlim` nội bộ sang **SQL Server Application Lock (`sp_getapplock`, `@LockOwner = 'Session'` trên kết nối chuyên biệt có timeout mặc định 10 giây, tự động nhả khi giải phóng hoặc tiến trình crash; tự fallback sang `SemaphoreSlim` có timeout khi chạy test SQLite in-memory)** kết hợp **Optimistic Concurrency (`ConcurrencyStamp`)** và **thứ tự lấy khóa tất định** (`RoomType -> PhysicalRooms[] tăng dần -> Booking`) bao phủ toàn bộ điểm ghi chạm tồn kho & phân bổ phòng vật lý.

---

## Technical Context

- **Language/Version:** C# / .NET 10 (ABP Framework 10.7+), Strict TypeScript / Angular Standalone Components.
- **Primary Dependencies:** ABP Framework (`Volo.Abp.Ddd.Domain`, `Volo.Abp.EntityFrameworkCore`, `@abp/ng.core`), EF Core, `Microsoft.Data.SqlClient` (qua EF Core SqlServer đã có sẵn — không cần cài Redis hay package ngoài), ASP.NET Core SignalR (`RM-029`), Angular Signals, `BhToastrService`.
- **Storage:** SQL Server qua 1 EF Core Migration mới (`AppRoomInventoryHolds` có `IMultiTenant`, chỉ mục tổng hợp theo `(HotelId, RoomTypeId, Status, ExpiresAtUtc)` và `(UserId, Status)` + cột `ConcurrencyStamp` trên `AppRoomAssignments`).
- **Testing:** xUnit + ABP EF Core Integration Tests (`ConcurrentRoomLockingTests` mô phỏng 10 luồng song song đặt 1 phòng cuối cùng, vòng đời Soft Hold 10m + Q2 max 1 hold + đổi ngày + F5 + chuyển đổi nguyên tử sang Booking + 2 Lễ tân gán trùng 1 phòng vật lý + timeout lock + worker dọn Hold hết hạn), kết hợp hồi quy `CustomerBookingAppServiceTests`, `CustomerBookingPromotionTests`, `FrontdeskReservationAppServiceTests`; Angular `npx ngc -p tsconfig.app.json --noEmit`, `npm run sync:i18n`.
- **Target Platform:** Web Application (ASP.NET Core API + Angular SPA, hỗ trợ triển khai đa tiến trình / nhiều API instance trên cùng SQL Server).
- **Performance Goals:** Chi phí lấy/nhả `sp_getapplock` < 50ms ở điều kiện bình thường; timeout khóa 10 giây cấu hình được; Background Worker quét nhả Hold hết hạn mỗi 30 giây (đồng thời mọi truy vấn tồn kho lọc trực tiếp `ExpiresAtUtc > utcNow` nên giải phóng tức thì ở giây thứ 0).
- **Constraints:** 100% Backend-Authoritative, Zero Overbooking, Zero Deadlock, Zero Mock Data, Zero Hardcoded Text (VI/EN), tương thích ngược với mọi test gọi `CreateAsync` trực tiếp (khi `HoldId == null`).

---

## Constitution Check

*GATE: Đã kiểm tra trước Phase 0 và tái kiểm tra sau Phase 1 Design.*

| Điều khoản Hiến pháp | Trạng thái | Ghi chú tuân thủ |
| --- | --- | --- |
| **I. Kiến trúc phân lớp DDD & ABP** | PASS | `Domain.Shared` (Enums, Consts, RealtimeEventType, i18n), `Domain` (`RoomInventoryHold`, `RoomAssignment` ConcurrencyStamp, mở rộng `PublicHotelDiscoveryDomainService.CalculateAvailableRoomCount`), `Application.Contracts` (DTOs, Hold endpoints), `Application` (`StayInventoryLockProvider` nâng cấp, `RoomInventoryHoldService` / tích hợp `CustomerBookingAppService`, `PublicHotelAppService`, `FrontdeskReservationAppService`, `ManagerRoomAppService`, `RoomInventoryHoldExpirationWorker`), `EntityFrameworkCore` (`SqlServerInventoryLockExecutor`, DbContext mapping, 1 Migration), `HttpApi` (`CustomerBookingController`). |
| **II. Contract-First & Bảo mật mặc định** | PASS | DTO có validation rõ ràng (`[Required]`, `[Range]`); Zero IDOR — chỉ chủ sở hữu (`hold.UserId == CurrentUser.GetId()`) mới được tái sử dụng/nhả/chuyển đổi Hold của mình; Customer-only cho luồng đặt phòng & giữ phòng. |
| **III. Quản lý CSDL qua EF Core Migrations** | PASS | 1 EF Core Migration duy nhất áp dụng qua `BookingHotel.DbMigrator`. |
| **IV. Chuẩn hóa Frontend Angular** | PASS | Strict TypeScript, Signals, Thin Presentation Layer — đồng hồ đếm ngược tính từ `holdExpiresAtUtc` + `serverNowUtc` của Backend, tuyệt đối không tự quyết định còn phòng hay tự gia hạn phía client. |
| **V. Đa ngôn ngữ & Cấm Fixed Text** | PASS | 100% nhãn banner giữ phòng, đếm ngược, cảnh báo sắp hết giờ, hết giờ, nút hành động và mã lỗi mới có đủ cả `vi.json`, `en.json` và đồng bộ `npm run sync:i18n`. |
| **VI. Backend-Authoritative** | PASS | Mọi quyết định giữ phòng, trừ tồn kho, kiểm tra hết hạn, chuyển đổi thành Booking và khóa phòng vật lý đều thực thi tại Backend trong vùng khóa `sp_getapplock`. |
| **VII. Concept Màu Sắc Theo Phân Hệ** | PASS | Thanh đếm ngược giữ phòng trên `/booking` tuân thủ Concept Khách hàng (`#990000` / `#000000` / `#FFFFFF`), chuyển sắc cảnh báo rõ ràng khi `< 2 phút` hoặc hết giờ; thông báo Lễ tân giữ chuẩn Frontdesk. |
| **VIII. Tên Thương Hiệu `Booking Hotel`** | PASS | Viết tách rời `Booking Hotel` trên toàn bộ UI & i18n. |
| **X. Zero Mock Data** | PASS | 100% trạng thái Hold & số phòng khả dụng đọc từ CSDL thật. |
| **XI. Đánh dấu trường bắt buộc (`*` đỏ)** | PASS | Bảo toàn nguyên chuẩn trên mọi form hiện hữu. |

*Kết quả Gate:* **10/10 PASS — Không có ngoại lệ cần ghi vào Complexity Tracking.**

---

## Project Structure

### Documentation (this feature)

```text
BookingHotel/specs/042-concurrent-room-locking/
├── spec.md                                   # Đặc tả đã chốt (Q1: A, Q2: A, Q3: A)
├── plan.md                                   # Kế hoạch kỹ thuật (tệp này)
├── research.md                               # Phase 0 — Phân tích kiến trúc sp_getapplock, Hold TTL & chống deadlock
├── data-model.md                             # Phase 1 — RoomInventoryHold, RoomAssignment ConcurrencyStamp & State Machine
├── quickstart.md                             # Phase 1 — Hướng dẫn kiểm chứng tự động & E2E
├── contracts/
│   └── room-locking-api.md                   # Phase 1 — Hợp đồng REST API, Error Codes & SignalR Events
├── checklists/
│   └── requirements.md                       # Checklist chất lượng spec (16/16 PASS)
└── tasks.md                                  # Phase 2 — Tạo bởi /speckit.tasks RM-042
```

### Source Code (repository root: `BookingHotel/`)

```text
src/
├── BookingHotel.Domain.Shared/
│   ├── Bookings/
│   │   └── RoomInventoryHoldConsts.cs                     # [NEW] DefaultHoldMinutes = 10, DefaultLockTimeoutSeconds = 10, Status enum
│   ├── Realtime/
│   │   └── RealtimeEventType.cs                           # + RoomInventoryHoldChanged = 203
│   └── Localization/BookingHotel/
│       ├── vi.json                                        # + CustomerBooking:Hold*, BookingHotel:InventoryLockTimeout, RoomHoldExpired, PhysicalRoomConcurrencyConflict
│       └── en.json                                        # + Bản dịch tiếng Anh 1-1
├── BookingHotel.Domain/
│   ├── Bookings/
│   │   ├── RoomInventoryHold.cs                           # [NEW] FullAuditedAggregateRoot<Guid>, IMultiTenant
│   │   └── RoomAssignment.cs                              # + IHasConcurrencyStamp (ConcurrencyStamp)
│   └── PublicHotels/
│       └── PublicHotelDiscoveryDomainService.cs           # + Tham số tùy chọn activeHoldsForHotel, excludeHoldId, utcNow trong CalculateAvailableRoomCount
├── BookingHotel.Application.Contracts/
│   └── PublicBookings/
│       ├── ICustomerBookingAppService.cs                  # + ReleaseHoldAsync, ReacquireHoldAsync
│       └── Dtos/
│           └── CustomerBookingDtos.cs                     # + RoomInventoryHoldDto, HoldId trên CreateCustomerBookingInput & PrepareCustomerBookingInput, ReleaseRoomHoldInput
├── BookingHotel.Application/
│   ├── Concurrency/
│   │   ├── IInventoryLockBackend.cs                       # [NEW] Abstraction cho khóa phân tán (SQL Server sp_getapplock / In-Process fallback)
│   │   └── StayInventoryLockProvider.cs                   # Nâng cấp: AcquirePhysicalRoomsLockAsync, AcquireFullStayLockAsync, thứ tự khóa tất định, timeout 10s
│   ├── Bookings/
│   │   └── RoomInventoryHoldExpirationWorker.cs           # [NEW] BackgroundService dọn Hold hết hạn mỗi 30s & phát SignalR
│   ├── PublicHotels/
│   │   └── PublicHotelAppService.cs                       # Trừ Active RoomInventoryHolds khi tính số phòng trống trên /hotels & /hotels/:id
│   ├── PublicBookings/
│   │   └── CustomerBookingAppService.cs                   # Acquire/Reuse/Replace Hold (Q1:A, Q2:A) trong PrepareAsync; Convert Hold nguyên tử trong CreateAsync; ReleaseHoldAsync; ReacquireHoldAsync; SignalR publish
│   ├── Frontdesk/
│   │   ├── FrontdeskReservationAppService.cs              # + Khóa phòng vật lý (AcquireRoomTypePhysicalRoomsAndBookingLockAsync) + bắt AbpDbConcurrencyException -> lỗi thân thiện
│   │   ├── FrontdeskReservationAppService.CheckIn.cs      # + Khóa phòng vật lý đồng thời khi Check-in / gán nhiều phòng
│   │   ├── FrontdeskReservationAppService.ExtendStay.cs   # + Trừ Active Holds khi kiểm tra tồn kho gia hạn & khóa phòng vật lý
│   │   └── FrontdeskReservationAppService.AddRoom.cs      # + Trừ Active Holds khi kiểm tra tồn kho thêm phòng & khóa phòng vật lý
│   └── Manager/Rooms/
│       └── ManagerRoomAppService.cs                       # + AcquireRoomTypeAndPhysicalRoomsLockAsync khi tạo Planned/Emergency Closure & đổi trạng thái phòng
├── BookingHotel.EntityFrameworkCore/
│   ├── Concurrency/
│   │   └── SqlServerInventoryLockBackend.cs               # [NEW] Thực thi SQL Server sp_getapplock (@LockOwner='Session') trên SqlConnection chuyên biệt + fallback SemaphoreSlim cho SQLite test
│   ├── EntityFrameworkCore/
│   │   ├── BookingHotelDbContext.cs                       # + DbSet<RoomInventoryHold>, cấu hình AppRoomInventoryHolds + index & ConcurrencyStamp trên AppRoomAssignments
│   │   └── BookingHotelEntityFrameworkCoreModule.cs       # Đăng ký SqlServerInventoryLockBackend
│   └── Migrations/
│       └── *_Add_Room_Inventory_Holds_And_Assignment_Concurrency.cs  # [NEW] 1 Migration duy nhất
├── BookingHotel.HttpApi/
│   └── Controllers/PublicBookings/
│       └── CustomerBookingController.cs                   # + POST holds/release, POST holds/reacquire
└── BookingHotel.HttpApi.Host/
    └── BookingHotelHttpApiHostModule.cs                   # + AddHostedService<RoomInventoryHoldExpirationWorker>()

test/
└── BookingHotel.EntityFrameworkCore.Tests/
    └── Concurrency/
        └── ConcurrentRoomLockingTests.cs                  # [NEW] 10 luồng song song đặt 1 phòng cuối, Soft Hold Q1/Q2, đổi ngày, F5, hết hạn, 2 Lễ tân gán trùng 1 phòng vật lý

angular/src/app/
├── shared/
│   ├── services/realtime/realtime.models.ts               # + RoomInventoryHoldChanged = 203
│   └── localization/fallback-localizations.ts             # Cập nhật qua npm run sync:i18n
└── public/
    ├── models/customer-booking.models.ts                  # + RoomInventoryHoldDto, holdId, activeHold, serverNowUtc
    ├── services/customer-booking.service.ts               # + releaseHold(), reacquireHold()
    ├── hotels/
    │   └── hotel-detail/hotel-detail.component.ts         # + Subscribe SignalR Rooms module để tự cập nhật số phòng trống khi có Hold mới/nhả
    └── booking/
        └── booking-checkout/
            ├── booking-checkout.component.ts              # + Đếm ngược 10 phút từ serverNowUtc, cảnh báo < 2m, khóa xác nhận khi hết giờ, nút Giữ lại phòng, nhả hold khi rời trang (ngOnDestroy/backToHotel)
            ├── booking-checkout.component.html            # + Thanh trạng thái giữ phòng & banner hết giờ chuẩn Concept #990000/#000000/#FFFFFF
            └── booking-checkout.component.scss            # + Styling tinh gọn cho thanh đếm ngược giữ phòng & trạng thái cảnh báo/hết giờ
```

---

## Complexity Tracking

*Không có vi phạm Hiến pháp nào cần ngoại lệ.*

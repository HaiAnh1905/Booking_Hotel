# Danh Sách Công Việc (Tasks): Xử Lý Khóa Phòng Đồng Thời & Chống Đặt Trùng (RM-042)

**Input:** Design documents from `BookingHotel/specs/042-concurrent-room-locking/`  
**Prerequisites:** [plan.md](./plan.md), [spec.md](./spec.md), [research.md](./research.md), [data-model.md](./data-model.md), [contracts/room-locking-api.md](./contracts/room-locking-api.md), [quickstart.md](./quickstart.md)  
**Database Migrations:** **1 EF Core Migration** (`Add_Room_Inventory_Holds_And_Assignment_Concurrency` — tạo bảng `AppRoomInventoryHolds` kèm 3 chỉ mục và bổ sung `ConcurrencyStamp` cho `AppRoomAssignments`)

## Quy Ước Định Dạng: `- [ ] T### [P?] [US#?] Mô tả kèm đường dẫn tệp`

- **[P]**: Có thể thực hiện song song (khác tệp, không phụ thuộc task chưa hoàn thành).
- **[US1]–[US4]**: Nhãn User Story tương ứng trong `spec.md` (Setup, Foundational và Polish không gắn nhãn story).

---

## Phase 1: Setup — Hằng Số, Enum, SignalR Event & Song Ngữ VI/EN

**Purpose:** Chuẩn bị hằng số, enum vòng đời giữ phòng, sự kiện SignalR và bộ khóa song ngữ VI/EN trước khi xây dựng tầng miền và dịch vụ.

- [X] T001 [P] Tạo hằng số `RoomInventoryHoldConsts` (`DefaultHoldDurationMinutes = 10`, `WarningThresholdSeconds = 120`, `DefaultLockTimeoutSeconds = 10`, `DefaultCleanupIntervalSeconds = 30`) và enum `RoomInventoryHoldStatus` (`Active = 1`, `Converted = 2`, `Released = 3`, `Expired = 4`) trong `BookingHotel/src/BookingHotel.Domain.Shared/Bookings/RoomInventoryHoldConsts.cs`
- [X] T002 [P] Thêm sự kiện `RoomInventoryHoldChanged = 203` vào `BookingHotel/src/BookingHotel.Domain.Shared/Realtime/RealtimeEventType.cs`, thêm nhóm công khai không chứa PII `RealtimeGroupNames.PublicHotel(Guid hotelId)` (`F1`) vào `RealtimeGroupNames.cs`, đồng bộ enum tương ứng trong `BookingHotel/angular/src/app/shared/services/realtime/realtime.models.ts`, và bổ sung `JoinPublicHotelAvailabilityAsync` / `LeavePublicHotelAvailabilityAsync` trên `BookingHotel/src/BookingHotel.HttpApi/Realtime/BookingHotelRealtimeHub.cs` + `joinPublicHotelAvailability` / `leavePublicHotelAvailability` trên `BookingHotel/angular/src/app/shared/services/realtime/realtime-connection.service.ts`
- [X] T003 [P] Bổ sung đầy đủ khóa song ngữ mới vào `BookingHotel/src/BookingHotel.Domain.Shared/Localization/BookingHotel/vi.json` và `BookingHotel/src/BookingHotel.Domain.Shared/Localization/BookingHotel/en.json`: 4 mã lỗi nghiệp vụ (`BookingHotel:InventoryLockTimeout`, `BookingHotel:InventoryLockFailed`, `BookingHotel:RoomHoldExpired`, `BookingHotel:PhysicalRoomConcurrencyConflict`) và bộ nhãn UI giữ phòng / đếm ngược (`CustomerBooking:HoldActiveBanner`, `CustomerBooking:HoldWarningBanner`, `CustomerBooking:HoldExpiredTitle`, `CustomerBooking:HoldExpiredDesc`, `CustomerBooking:HoldReacquireBtn`, `CustomerBooking:HoldReacquiring`, `CustomerBooking:HoldReacquiredToast`, `CustomerBooking:HoldBackToHotelBtn`)

---

## Phase 2: Foundational — Domain Entity, ConcurrencyStamp, Khóa `sp_getapplock`, Migration & Contracts

**Purpose:** Hạ tầng lõi bắt buộc hoàn tất trước khi triển khai các User Story.

**⚠️ CRITICAL:** Không bắt đầu Phase 3–4 cho tới khi Migration `Add_Room_Inventory_Holds_And_Assignment_Concurrency` đã được tạo và áp dụng thành công qua `BookingHotel.DbMigrator`.

- [X] T004 [P] Tạo thực thể `RoomInventoryHold` (`FullAuditedAggregateRoot<Guid>`, `IMultiTenant`) gồm đầy đủ thuộc tính và hành vi miền (`MatchesSelection`, `IsCurrentlyActive`, `UpdateSelection`, `MarkConverted`, `MarkReleased`, `MarkExpired`) trong `BookingHotel/src/BookingHotel.Domain/Bookings/RoomInventoryHold.cs`
- [X] T005 [P] Mở rộng thực thể `RoomAssignment` triển khai `IHasConcurrencyStamp` (`public virtual string ConcurrencyStamp { get; set; }`) trong `BookingHotel/src/BookingHotel.Domain/Bookings/RoomAssignment.cs`
- [X] T006 [P] Mở rộng `PublicHotelDiscoveryDomainService.CalculateAvailableRoomCount` trong `BookingHotel/src/BookingHotel.Domain/PublicHotels/PublicHotelDiscoveryDomainService.cs` nhận thêm tham số tùy chọn (`IReadOnlyList<RoomInventoryHold>? activeHoldsForHotel = null`, `Guid? excludeHoldId = null`, `DateTime? utcNow = null`), tự động trừ tổng `RoomsCount` của các Hold `Active && ExpiresAtUtc > utcNow` trùng khoảng ngày (loại trừ `excludeHoldId`), giữ 100% tương thích ngược với caller cũ
- [X] T007 Tạo abstraction `IInventoryLockBackend` trong `BookingHotel/src/BookingHotel.Application/Concurrency/IInventoryLockBackend.cs` và nâng cấp `StayInventoryLockProvider` trong `BookingHotel/src/BookingHotel.Application/Concurrency/StayInventoryLockProvider.cs` hỗ trợ thứ tự lấy khóa tất định 3 tầng (`1:rt:{hotelId}:{roomTypeId}` → `2:rm:{hotelId}:{roomId}` tăng dần → `3:bk:{bookingId}`), bổ sung các phương thức `AcquirePhysicalRoomsLockAsync`, `AcquireRoomTypeAndPhysicalRoomsLockAsync`, `AcquireRoomTypePhysicalRoomsAndBookingLockAsync` và timeout cấu hình mặc định `10` giây
- [X] T008 Triển khai `SqlServerInventoryLockBackend` trong `BookingHotel/src/BookingHotel.EntityFrameworkCore/Concurrency/SqlServerInventoryLockBackend.cs` thực thi **SQL Server `sp_getapplock` (`@LockMode = 'Exclusive'`, `@LockOwner = 'Session'`)** giải chuỗi kết nối qua ABP `IConnectionStringResolver.ResolveAsync()` dưới `CurrentTenant.Change(null)` (`F3`, bảo đảm Host & Tenant khóa chung namespace, kiểm soát `@Resource <= 255` ký tự) trên duy nhất 1 `SqlConnection` chuyên biệt cho tập khóa đã sắp xếp (tự gọi `sp_releaseapplock` khi `Dispose`, ném `BookingHotel:InventoryLockTimeout` khi `-1`, `BookingHotel:InventoryLockFailed` khi `< -1`; tự động fallback sang `SemaphoreSlim` có timeout khi chuỗi kết nối là SQLite in-memory test) và đăng ký DI trong `BookingHotel/src/BookingHotel.EntityFrameworkCore/EntityFrameworkCore/BookingHotelEntityFrameworkCoreModule.cs`
- [X] T009 Cấu hình `DbSet<RoomInventoryHold> RoomInventoryHolds`, ánh xạ bảng `AppRoomInventoryHolds` kèm 3 composite index (`IX_AppRoomInventoryHolds_Inventory`, `IX_AppRoomInventoryHolds_User_Status`, `IX_AppRoomInventoryHolds_Status_ExpiresAtUtc`) và `.IsConcurrencyToken()` cho `RoomAssignment.ConcurrencyStamp` trong `BookingHotel/src/BookingHotel.EntityFrameworkCore/EntityFrameworkCore/BookingHotelDbContext.cs`, sau đó tạo 1 EF Core Migration `Add_Room_Inventory_Holds_And_Assignment_Concurrency` và chạy `BookingHotel.DbMigrator` áp dụng lên Host & toàn bộ Tenant
- [X] T010 [P] Cập nhật Backend Contracts (`BookingHotel/src/BookingHotel.Application.Contracts/PublicBookings/Dtos/CustomerBookingDtos.cs` & `ICustomerBookingAppService.cs`) bổ sung `RoomInventoryHoldDto`, `ReleaseRoomHoldInput`, `ActiveHold`, `ServerNowUtc`, `HoldId`, `ExistingHoldId`, `PreserveExistingHoldOnFailure`, `SkipHoldMutation` (`F2`), `ReleaseHoldAsync`, `ReacquireHoldAsync` và đồng bộ Frontend models/service trong `BookingHotel/angular/src/app/public/models/customer-booking.models.ts` & `BookingHotel/angular/src/app/public/services/customer-booking.service.ts`

**Checkpoint:** Toàn bộ Domain, khóa `sp_getapplock`, Migration `AppRoomInventoryHolds` + `AppRoomAssignments.ConcurrencyStamp`, Contracts và Angular Service đã sẵn sàng.

---

## Phase 3: User Story 1, 2 & 4 — Soft Hold 10 Phút, Chống Đặt Trùng, Giới Hạn 1 Phiên/Khách & Đếm Ngược UI (Priority: P1) 🎯 MVP

**Goal:** Khách hàng vào `/booking` tự động được giữ phòng tạm thời 10 phút (`Q1: A`) với giới hạn tối đa 1 phiên/tài khoản (`Q2: A`), khách khác nhìn thấy tồn kho đã trừ tức thì, chốt đơn chuyển đổi nguyên tử sang `Booking` (nối tiếp 15 phút `PendingPayment` nếu trả trước), và hết giờ tự động nhả phòng.

**Independent Test:** Hạng phòng còn 1 phòng: Khách A vào `/booking` thấy đếm ngược 10 phút, Khách B thấy 0 phòng; Khách A F5 vẫn giữ đúng phiên cũ; Khách A chốt đơn thành công hoặc thoát/hết giờ trả lại 1 phòng cho Khách B.

- [X] T011 [US1] Cập nhật `BookingHotel/src/BookingHotel.Application/PublicHotels/PublicHotelAppService.cs` nạp danh sách `RoomInventoryHold` đang hoạt động (`Status == Active && ExpiresAtUtc > utcNow`) và truyền vào `CalculateAvailableRoomCount` ở cả `GetListAsync` và `GetDetailAsync` (loại trừ Hold của chính `CurrentUser` đang xem cùng khoảng ngày nếu đã đăng nhập `Customer`)
- [X] T012 [US1] Nâng cấp `BookingHotel/src/BookingHotel.Application/PublicBookings/CustomerBookingAppService.cs`:
  - Inject `IRepository<RoomInventoryHold, Guid>` và `IRealtimeEventPublisher?`.
  - `PrepareAsync`: thực thi trong `AcquireRoomTypeLockAsync(hotelId, roomTypeId)` + transaction — nếu `SkipHoldMutation = true` (`F2`), chỉ đọc Hold khớp hiện có mà không tạo mới/nhả Hold; ngược lại tái sử dụng Hold khớp nếu còn hạn (F5 không gia hạn vô tận; đổi `RatePlanId` cùng hạng phòng/ngày/số phòng cập nhật `RatePlanId` giữ nguyên `ExpiresAtUtc`), nếu khác lựa chọn thực thi `Q2: A` (nhả Hold cũ `ReplacedByNewHold` và cấp Hold mới 10 phút, trừ trường hợp `PreserveExistingHoldOnFailure = true` khi đổi ngày trên `/booking` mà ngày mới hết phòng thì bảo toàn Hold cũ `FR-007`); trả về `ActiveHold` + `ServerNowUtc`; phát SignalR `RoomInventoryHoldChanged` tới cả `Hotel:{hotelId}` & `PublicHotel:{hotelId}` (`F1`) cho **cả `oldHold.HotelId` (nếu có nhả cũ) lẫn `newHold.HotelId`** (`F4`).
  - `CreateAsync`: trong `AcquireRoomTypeLockAsync` + transaction — **luôn kiểm tra `IdempotencyKey` trước** (`F4`); nếu `input.HoldId.HasValue`, xác thực Zero IDOR & còn hạn (nếu hết hạn/nhả ném `BookingHotel:RoomHoldExpired`), loại trừ `hold.Id` khi đánh giá tồn kho, chuyển `hold.MarkConverted(booking.Id, utcNow)` nguyên tử cùng lệnh `InsertAsync(booking)`; nếu `input.HoldId == null`, tự động tìm & convert Hold khớp nếu có (giữ 100% tương thích ngược).
  - Triển khai `ReleaseHoldAsync` (idempotent, Zero IDOR, nhả phòng + phát SignalR tới `Hotel` & `PublicHotel`) và `ReacquireHoldAsync` (giữ lại 10 phút sau khi hết giờ).
- [X] T013 [P] [US2] Bổ sung 2 endpoints `POST holds/release` và `POST holds/reacquire` vào `BookingHotel/src/BookingHotel.HttpApi/Controllers/PublicBookings/CustomerBookingController.cs`
- [X] T014 [P] [US2] Tạo Background Worker `RoomInventoryHoldExpirationWorker` (`BackgroundService` định kỳ mỗi 30 giây chuyển các Hold có `Status == Active && ExpiresAtUtc <= utcNow` sang `Expired`, bọc khóa `AcquireRoomTypeLockAsync` theo từng hạng phòng để tránh tranh chấp giây cuối và phát SignalR `RoomInventoryHoldChanged` tới cả `Hotel:{hotelId}` & `PublicHotel:{hotelId}` `F1`) trong `BookingHotel/src/BookingHotel.Application/Bookings/RoomInventoryHoldExpirationWorker.cs` và đăng ký `AddHostedService<RoomInventoryHoldExpirationWorker>()` trong `BookingHotel/src/BookingHotel.HttpApi.Host/BookingHotelHttpApiHostModule.cs`
- [X] T015 [US2] Nâng cấp giao diện đặt phòng `BookingCheckoutComponent` (`BookingHotel/angular/src/app/public/booking/booking-checkout/booking-checkout.component.ts`, `.html`, `.scss`) chuẩn Concept Khách hàng (`#990000` / `#000000` / `#FFFFFF`):
  - Hiển thị thanh trạng thái giữ phòng & đồng hồ đếm ngược 10 phút (`MM:SS`) dựa trên `serverNowUtc` & `expiresAtUtc` của Backend, đổi sắc cảnh báo khi còn `<= 2 phút`.
  - Khi hết giờ (`00:00`) hoặc gặp lỗi `BookingHotel:RoomHoldExpired`: khóa thao tác xác nhận đặt phòng, hiển thị banner hết giờ kèm 2 nút **Giữ lại phòng** (`reacquireHold`) và **Quay lại chọn phòng khác**.
  - Truyền `holdId` trong `create`; truyền `existingHoldId` + `preserveExistingHoldOnFailure: true` trong `applyNewDates`; truyền `existingHoldId` trong `switchRatePlan`; truyền `skipHoldMutation: true` trong `syncPromotionsSilently` (`F2`); và gọi `releaseHold` (best-effort) khi khách bấm **Quay lại** rời khỏi luồng đặt phòng.
- [X] T016 [P] [US2] Đăng ký tham gia nhóm công khai `PublicHotel:{hotelId}` (`joinPublicHotelAvailability` / `leavePublicHotelAvailability` trong `ngOnDestroy`, `F1`) và lắng nghe sự kiện `RoomInventoryHoldChanged` khớp `hotelId` trên `BookingHotel/angular/src/app/public/hotels/hotel-detail/hotel-detail.component.ts` để tự động làm mới số phòng trống mà không cần F5

**Checkpoint:** MVP khóa phòng đồng thời + Soft Hold 10 phút + đếm ngược UI + SignalR sync hoạt động hoàn chỉnh end-to-end.

---

## Phase 4: User Story 3 — Khóa Phòng Vật Lý Đồng Thời Phía Lễ Tân & Quản Lý Đóng Phòng (Priority: P1)

**Goal:** Chống 2 Lễ tân gán/check-in trùng 1 phòng vật lý, trừ Active Holds khi gia hạn/thêm phòng, và tuần tự hóa đóng bảo trì phòng bên Quản lý với luồng đặt phòng online.

**Independent Test:** 2 Lễ tân gán đồng thời phòng `P101` cho 2 đơn trùng lịch → đúng 1 đơn thành công, đơn còn lại nhận `BookingHotel:PhysicalRoomConcurrencyConflict`; Lễ tân không thể gia hạn/thêm phòng đè lên phòng cuối đang được khách online giữ tạm.

- [X] T017 [P] [US3] Nâng cấp `BookingHotel/src/BookingHotel.Application/Frontdesk/FrontdeskReservationAppService.cs` và `BookingHotel/src/BookingHotel.Application/Frontdesk/FrontdeskReservationAppService.CheckIn.cs` sử dụng `AcquireRoomTypePhysicalRoomsAndBookingLockAsync` cho gán phòng đơn, gán đa phòng (`RoomsCount > 1`), đổi phòng và Check-in; bắt `AbpDbConcurrencyException` chuyển thành `BusinessException("BookingHotel:PhysicalRoomConcurrencyConflict")`
- [X] T018 [P] [US3] Nâng cấp `BookingHotel/src/BookingHotel.Application/Frontdesk/FrontdeskReservationAppService.ExtendStay.cs` và `BookingHotel/src/BookingHotel.Application/Frontdesk/FrontdeskReservationAppService.AddRoom.cs` trừ các `RoomInventoryHold` đang hoạt động khi kiểm tra tồn kho khả dụng và khóa phòng vật lý đích qua `AcquireRoomTypePhysicalRoomsAndBookingLockAsync`
- [X] T019 [P] [US3] Nâng cấp `BookingHotel/src/BookingHotel.Application/Manager/Rooms/ManagerRoomAppService.cs` bọc các thao tác tạo `PlannedClosure`, `EmergencyClosure` và đổi trạng thái vận hành phòng trong `AcquireRoomTypeAndPhysicalRoomsLockAsync` để tuần tự hóa với đặt phòng trực tuyến

**Checkpoint:** Toàn bộ 4 User Stories (US1–US4) đồng nhất từ Khách hàng, Lễ tân tới Quản lý khách sạn.

---

## Phase 5: Polish, Kiểm Thử Đồng Thời Tự Động & Nghiệm Thu

**Purpose:** Đồng bộ i18n fallback, viết bộ Concurrency Integration Tests kiểm chứng định lượng `SC-001`–`SC-005`, chạy build/test hồi quy và chốt tài liệu.

- [X] T020 [P] Chạy `npm run sync:i18n` cập nhật `BookingHotel/angular/src/app/shared/localization/fallback-localizations.ts` và kiểm tra 0 khóa thiếu giữa `vi.json`, `en.json` và toàn bộ tệp Angular/Backend mới
- [X] T021 Tạo bộ Integration Tests đồng thời `BookingHotel/test/BookingHotel.EntityFrameworkCore.Tests/Concurrency/ConcurrentRoomLockingTests.cs` kiểm chứng đủ 7 kịch bản:
  1. `10` luồng song song đặt `1` phòng cuối cùng (`SC-001`) → đúng `1` thành công, `9` thất bại `BookingHotel:RoomNoLongerAvailable`, 0 overbooking.
  2. Soft Hold 10 phút (`Q1: A`) chặn khách thứ 2 trên `PublicHotelAppService` & `PrepareAsync`.
  3. F5 tái sử dụng đúng Hold cũ không gia hạn vô tận + không tự chặn chính mình (`Q2: A`).
  4. Giới hạn tối đa 1 Hold / tài khoản (`Q2: A`): mở đặt phòng khác tự nhả Hold cũ & trả phòng ngay cho khách B; đổi ngày thất bại với `PreserveExistingHoldOnFailure = true` giữ nguyên Hold cũ (`FR-007`).
  5. Chuyển đổi nguyên tử `Active -> Converted` trong `CreateAsync` + chặn `BookingHotel:RoomHoldExpired` nếu `HoldId` đã hết hạn.
  6. `RoomInventoryHoldExpirationWorker` chuyển Hold quá hạn sang `Expired` và mở lại tồn kho.
  7. 2 luồng Lễ tân gán đồng thời cùng 1 phòng vật lý cho 2 đơn trùng lịch (`SC-002`) → đúng `1` thành công, 0 double assignment.
- [X] T022 Chạy toàn bộ cổng kiểm chứng theo `quickstart.md`: `npx ngc -p tsconfig.app.json --noEmit` (0 Errors) → `dotnet build` `DbMigrator`, `HttpApi`, `HttpApi.Host`, `EntityFrameworkCore.Tests` (0 Errors) → `DbMigrator` áp dụng thành công Host & Tenant → `dotnet test` (`ConcurrentRoomLockingTests` + hồi quy `CustomerBookingAppServiceTests`, `CustomerBookingPromotionTests` PASS 100%) → cập nhật `[X]` trong `tasks.md`, `spec.md` → `Implemented` và `RM-042` → `xong` trong `docs/roadmap.md`

---

## Dependencies & Execution Order

### Phase Dependencies
- **Phase 1 (Setup — T001–T003):** Không phụ thuộc — chạy song song ngay.
- **Phase 2 (Foundational — T004–T010):** Phụ thuộc Phase 1 (`T009` chạy sau `T004`, `T005` để tạo & áp dụng Migration duy nhất). **Chặn toàn bộ Phase 3–4.**
- **Phase 3 (US1, US2, US4 — T011–T016):** Phụ thuộc Phase 2. Là **MVP** chống đặt trùng + Soft Hold 10 phút + đếm ngược UI + SignalR.
- **Phase 4 (US3 — T017–T019):** Phụ thuộc Phase 2 (`T005`, `T007`, `T008`, `T009`) — 3 task hoàn toàn độc lập, chạy song song được.
- **Phase 5 (Polish — T020–T022):** Phụ thuộc hoàn tất Phase 3–4.

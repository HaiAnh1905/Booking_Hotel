# Nghiên Cứu & Quyết Định Kiến Trúc (Phase 0): RM-042 Khóa Phòng Đồng Thời

**Feature:** `042-concurrent-room-locking` | **Date:** 2026-12-23  
**Decisions Locked:** `Q1: A` (Soft Hold 10 phút + Payment Hold 15 phút), `Q2: A` (Tối đa 1 phiên giữ phòng/khách tự thay thế phiên cũ), `Q3: A` (SQL Server `sp_getapplock` + Optimistic Concurrency)

---

## 1. Kiến Trúc SQL Server `sp_getapplock` Cho Đa Tiến Trình (`Q3: A`)

### Vấn đề hiện tại
- `StayInventoryLockProvider` hiện đang sử dụng `ConcurrentDictionary<string, SemaphoreSlim>` trong RAM — chỉ bảo vệ được các luồng bên trong **1 tiến trình duy nhất**, không có timeout (có thể chờ vô hạn) và chưa có hàm khóa theo **Phòng vật lý (`PhysicalRoom`)**.
- Hơn 20 điểm gọi hiện có trong `CustomerBookingAppService`, `FrontdeskReservationAppService`, `BookingPaymentAppService`, `ManagerBookingAppService`, `NoShowProcessingService`, `PendingPaymentExpirationWorker` đều mở khóa **bên ngoài** `UnitOfWorkManager.Begin(requiresNew: true, isTransactional: true)`.

### Quyết định kỹ thuật
- Tách tầng thực thi khóa qua interface `IInventoryLockBackend` (đặt tại `BookingHotel.Application/Concurrency/IInventoryLockBackend.cs`) và triển khai mặc định `SqlServerInventoryLockBackend` tại `BookingHotel.EntityFrameworkCore/Concurrency/SqlServerInventoryLockBackend.cs`:
  - **Trên SQL Server (Development / Staging / Production):**
    - Resolve chuỗi kết nối qua ABP `IConnectionStringResolver.ResolveAsync()` bên trong `CurrentTenant.Change(null)` (`F3`) để Host (Customer) và Tenant (Frontdesk/Manager) luôn dùng chung một SQL Server lock namespace duy nhất (đảm bảo độ dài `@Resource <= 255` ký tự).
    - Mở một `SqlConnection` chuyên biệt, gọi `EXEC @res = sp_getapplock @Resource = @resource, @LockMode = 'Exclusive', @LockOwner = 'Session', @LockTimeout = @timeoutMs`.
    - Kiểm tra giá trị trả về: `>= 0` (`0` = lấy khóa ngay, `1` = lấy khóa sau khi chờ) → thành công; `-1` = hết timeout → đóng kết nối và ném `BusinessException("BookingHotel:InventoryLockTimeout")`; `< -1` (`-2`, `-3`, `-999`) → đóng kết nối và ném `BusinessException("BookingHotel:InventoryLockFailed")`.
    - Vì `@LockOwner = 'Session'` gắn với phiên kết nối chuyên biệt đó:
      1. Hoàn toàn tương thích với toàn bộ 20+ call site hiện hữu đang mở `using (await _lockProvider.Acquire...Async(...))` **trước** `UnitOfWorkManager.Begin(...)`.
      2. Không bị ảnh hưởng khi UoW con rollback hoặc commit nhiều lần bên trong khối khóa.
      3. Khi `Dispose()` chạy: gọi `sp_releaseapplock` và đóng/trả `SqlConnection` về pool. Nếu tiến trình API bị crash đột ngột, SQL Server tự động thu hồi toàn bộ Session lock ngay khi kết nối TCP đứt — **tuyệt đối không để lại khóa mồ côi (orphan lock)**.
      4. Khi cần lấy nhiều khóa cùng lúc (ví dụ: `RoomType` + nhiều `PhysicalRoom` + `Booking`), tái sử dụng **duy nhất 1 `SqlConnection`** cho toàn bộ danh sách tài nguyên đã sắp xếp thứ tự tất định để tiết kiệm connection pool và tránh connection starvation!
  - **Trên SQLite In-Memory (Automated Tests — `BookingHotelEntityFrameworkCoreTestModule`):**
    - Tự động nhận diện chuỗi kết nối không phải SQL Server (ví dụ chứa `Data Source=:memory:` / `Mode=Memory` / `.db` hoặc không chứa `Server=`/`Data Source=` kiểu SQL Server) → tự fallback sang `SemaphoreSlim` theo tên tài nguyên kèm `WaitAsync(timeoutMs)` (cũng ném đúng `BookingHotel:InventoryLockTimeout` khi vượt ngưỡng). Nhờ đó bộ test tích hợp chạy nhanh, ổn định và không cần SQL Server thật cho unit/EF tests, đồng thời kiểm thử được đầy đủ logic tranh chấp 10 luồng song song.

---

## 2. Thứ Tự Lấy Khóa Tất Định Chống Deadlock (Deterministic Lock Ordering)

Mọi yêu cầu lấy nhiều khóa qua `IStayInventoryLockProvider` đều đi qua một hàm hợp nhất `AcquireResourcesAsync(IEnumerable<string> resourceKeys, CancellationToken ct)` thực hiện:
1. Loại bỏ trùng lặp (`Distinct`).
2. Chuẩn hóa tiền tố theo thứ tự ưu tiên cố định **1 → 2 → 3**:
   - **Tầng 1 — Hạng phòng:** `1:rt:{hotelId:N}:{roomTypeId:N}`
   - **Tầng 2 — Phòng vật lý:** `2:rm:{hotelId:N}:{roomId:N}` (nhiều phòng tự sắp xếp theo chuỗi tăng dần `StringComparer.Ordinal`)
   - **Tầng 3 — Đơn đặt phòng:** `3:bk:{bookingId:N}`
3. Lấy khóa tuần tự theo thứ tự đã sắp xếp; nếu khóa sau lỗi/timeout thì giải phóng ngay toàn bộ khóa đã lấy trước đó theo thứ tự ngược lại.

→ **Chứng minh chống deadlock:** Mọi luồng (Checkout, Lễ tân gán đa phòng, Đổi phòng, Check-in, Gia hạn, Thêm phòng, Đóng bảo trì phòng, No-Show, Hết hạn thanh toán) đều tuân cùng một thứ tự toàn phần (total order), nên không thể tồn tại chu trình chờ khóa.

---

## 3. Vòng Đời Soft Hold 10 Phút (`Q1: A`) & Giới Hạn 1 Phiên/Khách (`Q2: A`)

### Luồng tương tác trọn vẹn
1. **Khách vào `/booking` (`POST /api/app/customer-bookings/prepare`):**
   - Bên trong `AcquireRoomTypeLockAsync(hotelId, roomTypeId)` + transactional UoW:
     - Tìm các `RoomInventoryHold` đang `Active` của `currentUserId`.
     - Nếu có Hold cũ trùng khớp hoàn toàn `(HotelId, RoomTypeId, CheckInDate, CheckOutDate, RoomsCount)` và `ExpiresAtUtc > utcNow`: **tái sử dụng** (giữ nguyên `ExpiresAtUtc` — chống F5 kéo dài vô hạn!).
     - Nếu có Hold cũ khác lựa chọn (`Q2: A`):
       - **Chế độ mặc định (mở luồng đặt phòng mới):** Kiểm tra tồn kho cho lựa chọn mới trước; nếu đủ phòng → đánh dấu Hold cũ `Released`, tạo Hold mới TTL **10 phút** (`ExpiresAtUtc = utcNow.AddMinutes(10)`). Nếu lựa chọn mới hết phòng:
         - Trường hợp khách đang đổi ngày trực tiếp trên cùng trang `/booking` (`PreserveExistingHoldOnFailure = true`): **giữ nguyên Hold cũ** và trả `IsAvailable = false` để UI giữ lại ngày cũ + báo lỗi (`FR-007`).
         - Trường hợp khách mở phòng mới từ `/hotels/:id` (`PreserveExistingHoldOnFailure = false`): nhả Hold cũ và báo lựa chọn mới đã hết phòng.
   - Đánh giá giá, khuyến mãi và trả `ActiveHold` (`HoldId`, `ExpiresAtUtc`, `ServerNowUtc`, `RemainingSeconds`) trong `CustomerBookingCheckoutContextDto`.
   - Nếu có tạo mới hoặc nhả Hold → phát SignalR `RealtimeEventType.RoomInventoryHoldChanged` tới nhóm `Hotel:{hotelId}` (và `Hotel:{oldHotelId}` nếu khác khách sạn).
2. **Chốt đơn (`POST /api/app/customer-bookings` — `CreateAsync`):**
   - Bên trong `AcquireRoomTypeLockAsync(hotelId, roomTypeId)` + transactional UoW:
     - Nếu `input.HoldId` được truyền lên: truy vấn Hold theo `Id` & `UserId == currentUserId`.
       - Nếu không tồn tại, đã `Released`/`Expired`, hoặc `ExpiresAtUtc <= utcNow` → ném `BusinessException("BookingHotel:RoomHoldExpired")`.
       - Nếu Hold đã `Converted` nhưng trùng `IdempotencyKey` → nhánh Idempotency ở đầu `CreateAsync` đã trả về đơn cũ an toàn!
       - Nếu Hold khớp lựa chọn (`HotelId`, `RoomTypeId`, `CheckInDate`, `CheckOutDate`, `RoomsCount`): truyền `excludeHoldId: hold.Id` vào `EvaluateSelectionAsync`, tạo `Booking`, và gọi `hold.MarkConverted(booking.Id, utcNow)` trong **cùng transaction** → chuyển giao liền mạch 0ms sang `Booking` (và 15 phút `PendingPayment` nếu trả trước).
     - Nếu `input.HoldId == null` (tương thích ngược với API/Test cũ): tự động tìm Hold khớp đang `Active` của chính user (nếu có) để convert, hoặc kiểm tra trực tiếp tồn kho trống (`excludeHoldId: null`) trong vùng khóa.
3. **Nhả chủ động (`POST /api/app/customer-bookings/holds/release`) & Giữ lại phòng (`POST /api/app/customer-bookings/holds/reacquire`):**
   - Khi khách bấm nút Quay lại / chọn phòng khác trên `/booking`, gọi `releaseHold` (best-effort) để nhả phòng tức thì + phát SignalR.
   - Khi đồng hồ đếm ngược về `00:00`, UI khóa nút Xác nhận và hiển thị nút **Giữ lại phòng** → gọi `reacquireHold` (hoặc `prepare` tạo Hold mới 10 phút) nếu còn phòng.
4. **Dọn tự động nền (`RoomInventoryHoldExpirationWorker`):**
   - Chạy định kỳ mỗi **30 giây** (`RoomHold:ExpirationCheckIntervalSeconds = 30`), tìm các Hold có `Status == Active && ExpiresAtUtc <= utcNow`, chuyển sang `Status = Expired` và phát SignalR `RoomInventoryHoldChanged` cho từng `HotelId` bị ảnh hưởng.
   - Quan trọng: Mọi truy vấn tồn kho đều lọc `h.Status == Active && h.ExpiresAtUtc > utcNow`, nên ngay tại giây thứ 0 sau khi hết hạn, phòng **đã tự động trống trở lại** cho khách khác mà không cần chờ tới chu kỳ 30 giây của Worker!

---

## 4. Tính Toán Tồn Kho Đồng Nhất Toàn Hệ Thống

Mọi nơi tính số phòng trống của hạng phòng đều phải trừ `Active RoomInventoryHold` (`Status == Active && ExpiresAtUtc > utcNow`):
1. `PublicHotelDiscoveryDomainService.CalculateAvailableRoomCount` (bổ sung tham số tùy chọn `activeHoldsForHotel`, `excludeHoldId`, `utcNow`).
2. `PublicHotelAppService.GetListAsync` & `GetDetailAsync` (tải active holds theo tập `hotelIds` và truyền vào `CalculateAvailableRoomCount`; nếu user đã đăng nhập `Customer` có hold của chính mình ở `/hotels/:id`? Chú ý: trên `/hotels` & `/hotels/:id` trừ toàn bộ active holds của mọi người — hoặc loại trừ chính mình? Tốt nhất: trên `/hotels/:id` hiển thị tồn kho thực tế trừ mọi hold khác, và loại trừ hold của chính `CurrentUser` nếu cùng khoảng ngày đang xem để khách quay lại xem không hiểu nhầm mình làm hết phòng, còn khách B luôn thấy đã bị trừ!).
3. `CustomerBookingAppService.EvaluateSelectionAsync` (truyền `activeHolds` + `excludeHoldId` của chính khách hàng hiện tại).
4. `FrontdeskReservationAppService.ExtendStay` & `AddRoom` (truyền `activeHolds` vào kiểm tra tồn kho hạng phòng để Lễ tân không gia hạn/thêm phòng đè lên phòng khách online đang giữ).
5. `ManagerRoomAppService.CreatePlannedClosureAsync` / `CreateEmergencyClosureAsync` / `ChangeOperationalStatusAsync` (bọc trong `AcquireRoomTypeAndPhysicalRoomsLockAsync` để tuần tự hóa với đặt phòng online).

---

## 5. Khóa Phòng Vật Lý Đồng Thời & Optimistic Concurrency Phía Lễ Tân

- `RoomAssignment` hiện kế thừa `FullAuditedEntity<Guid>` chưa có `ConcurrencyStamp`. Ta triển khai thêm `IHasConcurrencyStamp` (`public string ConcurrencyStamp { get; set; }`) trên `RoomAssignment` và cấu hình `.IsConcurrencyToken()` trong `BookingHotelDbContext`.
- Tại tất cả thao tác gán/đổi/check-in phòng vật lý (`AssignRoomAsync`, `AssignMultipleRoomsAsync`, `ReassignRoomAsync`, `CheckInAsync`, `ExtendStayAsync`, `AddRoomAsync` trong `FrontdeskReservationAppService`):
  - Dùng `AcquireRoomTypePhysicalRoomsAndBookingLockAsync(hotelId, roomTypeId, targetRoomIds, bookingId)` để lấy khóa cả hạng phòng + tập phòng vật lý đích (đã sort ID tăng dần) + đơn đặt phòng.
  - Bên trong transaction kiểm tra lại xung đột `RoomAssignment` & `RoomClosure` theo ngày+giờ (có turnover buffer `RM-018`). Nếu trùng → ném `BusinessException("BookingHotel:PhysicalRoomConcurrencyConflict")`.
  - Bắt `AbpDbConcurrencyException` (nếu có xung đột lạc quan) và chuyển đổi thành `BusinessException("BookingHotel:PhysicalRoomConcurrencyConflict")` thân thiện song ngữ VI/EN.

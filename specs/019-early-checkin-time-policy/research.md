# Nghiên cứu Kỹ thuật (Phase 0 Research): Kiểm Soát Giờ Nhận Phòng Tiêu Chuẩn & Early Check-in (RM-019)

**Feature Branch:** `019-early-checkin-time-policy`  
**Ngày hoàn thiện:** 2026-11-30  
**Spec nguồn:** [spec.md](./spec.md)

---

## 1. Lưu trữ Chính sách & Biểu phí Nhiều Bậc Early Check-in trên `Hotel`

- **Decision:** Mở rộng thực thể `Hotel` (`AppHotels`) với 2 cột vô hướng (`AllowEarlyCheckIn` kiểu `bool` mặc định `true`, `EarliestAllowedCheckInTime` kiểu `TimeSpan` mặc định `06:00:00`) và 1 cột JSON cấu trúc chặt (`EarlyCheckInTiersJson`, `nvarchar(4000)`, nullable), ánh xạ qua các Domain Value Object `EarlyCheckInFeeTier` và `HotelEarlyCheckInPolicy` cùng enum `EarlyCheckInFeeType` (`Free = 0`, `PercentageOfFirstNight = 1`, `FixedPerRoom = 2`). Đồng thời điền sẵn dữ liệu JSON mặc định 2 bậc (`06:00–10:00`: 50%, `10:00–StandardCheckInTime`: 25%) cho mọi cơ sở hiện hữu ngay trong EF Core Migration (`Up()`) và trong constructor `Hotel`.
- **Rationale:**
  - Số bậc khung giờ của mỗi khách sạn rất nhỏ (thường `1–6` bậc) và luôn được đọc/ghi nguyên tử cùng với `StandardCheckInTime` và `EarliestAllowedCheckInTime` của `Hotel`.
  - Tránh thêm JOIN khi truy vấn `PreviewCheckInAsync`/`CheckInAsync`/`GetAsync` và tránh lỗi đồng bộ tập con EF Core (`DbUpdateConcurrencyException`) khi Quản lý thêm/xóa/sắp xếp lại bậc giờ.
  - Nhất quán hoàn toàn với các mẫu thiết kế sẵn có trong `BookingHotelDbContext` (`TenantOrganizationProfile.CancellationPolicyJson`, `Booking.PricingSnapshotJson`).
  - Backfill trực tiếp trong EF Core Migration đảm bảo nguyên tắc Zero Mock Data (Hiến pháp X): 100% cơ sở hiện hữu có dữ liệu thực trong CSDL ngay sau khi chạy `DbMigrator`.
- **Alternatives considered:**
  - *Tạo bảng con chuẩn hóa `AppHotelEarlyCheckInTiers`:* Phù hợp nếu cần truy vấn phân tích SQL xuyên chuỗi theo từng bậc giờ, nhưng hiện tại không có yêu cầu lọc/báo cáo theo từng tier; gây thêm JOIN, tăng phức tạp cập nhật toàn bộ danh sách bậc nối tiếp khi sửa `StandardCheckInTime`.

---

## 2. Phân tách Tầng Domain — `EarlyCheckInDomainService`

- **Decision:** Tạo Domain Service chuyên biệt `EarlyCheckInDomainService : DomainService` tại `src/BookingHotel.Domain/Bookings/EarlyCheckInDomainService.cs` (tương tự mô hình `BookingStayExtensionDomainService` của `RM-016`) để đóng gói toàn bộ quy tắc thuần nghiệp vụ:
  1. `GetDefaultPolicy(TimeSpan standardCheckInTime)` & `ResolveEffectivePolicy(Hotel hotel)` (xử lý an toàn cả các edge case `StandardCheckInTime <= 10:00` hoặc `<= 06:00`).
  2. `ValidateAndSerializePolicy(...)` — xác thực đầy đủ bất biến `FR-004` (nối tiếp, không chồng lấn, phủ kín `[EarliestAllowedCheckInTime, StandardCheckInTime)`, biên hợp lệ `0..100%`, phí cố định `>= 0`).
  3. `EvaluateCheckInTiming(Booking booking, Hotel hotel, DateTime utcNow)` — chuyển đổi `utcNow` qua `HotelTimeZoneHelper.GetHotelNow` để phân loại `Standard` vs `EarlyCheckIn` và tính `EarlyCheckInMinutes`.
  4. `ResolveFirstNightUnitPrice(Booking booking, RoomType? roomType)` — đọc `PricingSnapshotJson.DailyPrices[0].Price` (không phân biệt hoa/thường), fallback `TotalAmount / (Nights * RoomsCount)` rồi `RoomType.BasePrice` (`EC-06`).
  5. `CalculateEarlyCheckInFee(...)` — khớp bậc `[FromTime, ToTime)`, làm tròn phí mỗi phòng đến `1.000 VNĐ` (`MidpointRounding.AwayFromZero`) rồi nhân `RoomsCount` để bảo đảm `FeePerRoom * RoomsCount == TotalFee` và tổng phí luôn chẵn `1.000 VNĐ`.
  6. `EvaluateRoomCandidateForCheckIn(...)` — kiểm tra điều kiện phòng sạch (`Clean`/`Inspected`), không `Occupied`, không bảo trì/`RoomClosure`, không xung đột Booking khác còn hiệu lực (`Confirmed`/`CheckedIn`), và cho phép nhận ngay khi khách cũ đã Check-out thực tế (`IsActive = false`) & phòng đã `Clean`/`Inspected` (`BR-004`, `EC-04`).
- **Rationale:** Giữ `FrontdeskStayDomainService` (đã 450 dòng) gọn gàng, tuân thủ nguyên tắc DDD (Hiến pháp I) và cho phép viết bộ unit test nhanh, độc lập, bao phủ 100% nhánh biên trong `BookingHotel.Domain.Tests` (Hiến pháp V & `SC-007`).
- **Alternatives considered:**
  - *Nhét toàn bộ logic vào `FrontdeskReservationAppService`:* Vi phạm nguyên tắc DDD (tầng Application chỉ điều phối), khó viết unit test tầng Domain thuần.
  - *Gộp vào `FrontdeskStayDomainService`:* Làm lớp phình to trên 700 dòng, pha trộn trách nhiệm Timeline/RoomRack với biểu phí nhiều bậc Early Check-in.

---

## 3. Đồng bộ `RoomAssignment.PlannedCheckInDateTime` & Kiểm tra Xung đột Khi Check-in Sớm

- **Decision:** Trong `FrontdeskReservationAppService.CheckInAsync`, khi chế độ là `EarlyCheckIn`:
  - Sử dụng `effectiveCheckInWindowStart = hotelNow` (theo múi giờ khách sạn) khi kiểm tra xung đột phòng với các `RoomAssignment` còn hiệu lực (`IsActive == true`) của Booking khác trên cùng phòng vật lý.
  - Cập nhật `assign.PlannedCheckInDateTime = hotelNow` cho **tất cả** `RoomAssignment` đang hoạt động của Booking (bao gồm cả các phòng đã được gán trước đó lẫn các phòng mới chọn thay thế khi Check-in).
  - Bọc toàn bộ giao dịch ghi trong `UnitOfWorkManager.Begin(requiresNew: true, isTransactional: true)` bên trong khóa đồng thời `_lockProvider.AcquireRoomTypeAndBookingLockAsync(input.HotelId, lockRoomTypeId, id)` (cùng mẫu nguyên tử đã chứng minh của `ExtendStayAsync` `RM-016`).
- **Rationale:**
  - Khắc phục điểm mù hiện tại của `AssignRoomsInternalAsync` (trước đây giữ nguyên `PlannedCheckInDateTime = 14:00` trên các assignment có sẵn và kiểm tra xung đột theo `14:00` thay vì `10:00`).
  - Bảo đảm khi khách cũ vẫn đang `CheckedIn` (chưa trả phòng) trên phòng 201 đến `12:00`, yêu cầu Early Check-in lúc `10:00` lập tức bị đánh dấu `DirectOverlap` kèm thông tin `ConflictingBookingCode`; ngược lại khi khách cũ đã Check-out thực tế (assignment cũ đã chuyển `IsActive = false`) và phòng đã `Clean`/`Inspected`, phòng sẵn sàng nhận ngay mà không bị vướng `TurnoverBufferMinutes` (`BR-004`).
  - Bảo đảm Lịch phân bổ phòng Timeline (`RM-018`) hiển thị ngay đầu trái thanh lưu trú tại đúng `hotelNow` (`SC-005`).
- **Alternatives considered:**
  - *Chỉ cập nhật `Booking.ActualCheckInTime` mà không cập nhật `RoomAssignment.PlannedCheckInDateTime`:* Thanh trên Timeline vẫn vẽ từ `14:00`, sai thực tế vận hành và không phản ánh khoảng chiếm phòng sớm cho các thuật toán phát hiện xung đột nối tiếp.

---

## 4. Tái sử dụng Phân quyền RBAC & Phân hệ `OperationalApprovalTicket (EarlyCheckIn)`

- **Decision:**
  - **Không cần tạo mới ABP Permission:** Tái sử dụng nguyên vẹn ma trận quyền đã seed trong `BookingHotelDataSeedContributor`:
    - `BookingHotelPermissions.Hotels.Default` + `CheckHotelManagerAccessAsync`: Chỉ `HotelManager` và `TenantAdmin` có quyền này (`Receptionist` nhận `403 Forbidden` khi gọi `PUT /api/app/manager/hotel-profile`).
    - `BookingHotelPermissions.Bookings.CheckIn`: Dành cho `Receptionist`, `HotelManager`, `TenantAdmin` khi gọi `PreviewCheckInAsync` và `CheckInAsync`.
    - `BookingHotelPermissions.Bookings.ApproveException`: Chỉ `HotelManager` và `TenantAdmin` có quyền này — dùng để cho phép miễn phụ thu trực tiếp và duyệt phiếu `OperationalApprovalTicket`.
  - **Tích hợp Hybrid Waiver với `OperationalApprovalTicket`:**
    - `PreviewCheckInAsync` truy vấn phiếu `OperationalApprovalTicket` mới nhất có `HotelId == booking.HotelId && BookingId == booking.Id && TicketType == ApprovalTicketType.EarlyCheckIn && Status != Cancelled`.
    - Nếu tồn tại phiếu ở trạng thái `Approved`: Preview và Confirm tự động nhận diện miễn phụ thu (`EffectiveEarlyCheckInFee = 0`), cho phép Lễ tân hoàn tất Check-in miễn phí mà không cần quyền `ApproveException`, đồng thời lưu `EarlyCheckInApprovalTicketId = ticket.Id`, `EarlyCheckInWaivedByUserId = ticket.ReviewedByManagerId`, `EarlyCheckInWaivedByUserName = ticket.ReviewedByManagerName`, `EarlyCheckInWaivedReason = ticket.Reason`.
    - Nếu KHÔNG có phiếu `Approved` và client gửi `WaiveEarlyCheckInFee = true`: Backend kiểm tra `AuthorizationService.IsGrantedAsync(BookingHotelPermissions.Bookings.ApproveException)`; nếu không có quyền thì ném `AbpAuthorizationException` (`403 Forbidden`, đạt `SC-004`).
    - Đồng thời tăng cường bảo mật cho `OperationalApprovalAppService.CreateAsync`: bổ sung `EnsureUserHasAccessToHotelAsync(input.HotelId)`, yêu cầu `Reason.Trim().Length >= 5`, và ngăn tạo trùng phiếu `Pending` loại `EarlyCheckIn` trên cùng một `BookingId`.
- **Rationale:** Tận dụng tối đa hạ tầng phiếu phê duyệt sẵn có (`/manager/approvals`, `OperationalApprovalAppService`, `FrontdeskApprovalModalComponent`) giúp luồng thực tế tại quầy hoàn chỉnh mà không làm phình ma trận quyền hay buộc quản trị viên cấp lại quyền thủ công cho các Tenant đang chạy.
- **Alternatives considered:**
  - *Tạo quyền mới `BookingHotel.Bookings.WaiveEarlyCheckInFee`:* Đòi hỏi chạy lại seeder quyền cho tất cả các tenant hiện có và trùng lặp về ngữ nghĩa với `BookingHotel.Bookings.ApproveException` vốn đã dùng cho mọi ngoại lệ đặt phòng.

---

## 5. Tài chính, Công nợ & Chống sai lệch phí giữa Preview và Confirm

- **Decision:**
  - Khi `EffectiveEarlyCheckInFee > 0` (Early Check-in có phí và không được miễn):
    - Cộng trực tiếp vào `Booking.TotalAmount` và cập nhật `Booking.ExpectedPaymentAmount = Booking.TotalAmount` (nhất quán với `ExtendStayAsync` trong `RM-016`).
    - Tính lại `Booking.PaymentStatus` qua `BookingPaymentDomainService.CalculatePaymentSummary(booking.TotalAmount, paymentTransactions).DerivedPaymentStatus`.
    - Tuyệt đối không tạo mới `PaymentTransaction` (`BR-007`, `FR-011`).
  - Bảo vệ chống sai lệch giá (`BR-009`, `FR-009`):
    - Client gửi `ExpectedEarlyCheckInFee` lấy từ kết quả Preview.
    - Tại `CheckInAsync`, Backend tính lại `CalculatedEarlyCheckInFee` hoàn toàn độc lập; nếu `!isWaived && (!input.ExpectedEarlyCheckInFee.HasValue || Math.Abs(calculatedFee - input.ExpectedEarlyCheckInFee.Value) >= 1m)`, ném `BusinessException("BookingHotel:EarlyCheckInFeeChanged").WithData("UpdatedFee", calculatedFee)` để Frontend tự làm mới Preview và thông báo Lễ tân xác nhận lại với khách.
  - Minh bạch thông tin khách hàng (`FR-017`):
    - `CustomerBookingDetailDto` chỉ trả thêm 4 trường an toàn (`IsEarlyCheckIn`, `ActualCheckInTime`, `EarlyCheckInFee`, `EarlyCheckInWaived`); tuyệt đối không lộ `EarlyCheckInWaivedReason`, `EarlyCheckInWaivedByUserName` hay `EarlyCheckInApprovalTicketId`.
- **Rationale:** Nhất quán 100% với mô hình kế toán công nợ của `RM-016` và `RM-017`, bảo vệ tuyệt đối nguyên tắc Backend-Authoritative (Hiến pháp VI) và bảo mật dữ liệu nội bộ khách sạn.
- **Alternatives considered:**
  - *Lưu phụ thu Early Check-in vào bảng riêng ngoài `Booking.TotalAmount`:* Làm sai lệch công thức `OutstandingAmount = TotalAmount - TotalPaidAmount` đang dùng thống nhất trên cả 3 cổng và luồng `PayOutstanding` online (`RM-016`) / `MarkPaid` (`RM-017`).

---

## 6. Giao diện Angular & Ràng buộc Trải nghiệm Người dùng

- **Decision:**
  - **Cấu hình Quản lý (`/manager/hotel-profile`):** Nhúng trực tiếp khối **"Chính sách Nhận phòng sớm (Early Check-in)"** vào `HotelProfileComponent` (ngay sau phần Giờ nhận/trả phòng tiêu chuẩn & `TurnoverBufferMinutes`), cho phép lưu nguyên tử cùng `StandardCheckInTime` trên 1 lần bấm Lưu. Dùng `<bh-searchable-select>` cho loại phí từng bậc (`Free` / `% giá đêm đầu` / `Cố định mỗi phòng`) — không dùng `<select>` gốc; tự động đồng bộ mốc đầu tiên theo `EarliestAllowedCheckInTime` và mốc cuối cùng theo `StandardCheckInTime`.
  - **Check-in Lễ tân (`/frontdesk/check-in-out`):** Mở rộng modal Check-in gọi `previewCheckIn` ngay khi mở modal (và khi đổi danh sách phòng chọn), hiển thị rõ chế độ Standard/Early Check-in, trạng thái từng phòng (cảnh báo cụ thể nếu phòng gán sẵn đang `Occupied`/`Dirty`/trùng khách trả phòng cùng ngày + gợi ý phòng sạch cùng hạng), khối phụ thu + công nợ dự kiến, luồng miễn phí (tick trực tiếp cho Quản lý / nút gửi phiếu `FrontdeskApprovalModalComponent` + tự động nhận diện phiếu `Approved` cho Lễ tân), và hộp kiểm xác nhận khách đồng ý phụ thu.
  - **Nhật ký Kiểm toán (`StayOperationAuditLog`):** Bổ sung `StayAuditLogs` vào `FrontdeskReservationDetailDto` (bên cạnh `ManagerBookingDto` vốn đã có) và bổ sung bản dịch cho `EarlyCheckIn = 7` và `EarlyCheckInFeeWaived = 8` trên cả `vi.json`, `en.json`, `fallback-localizations.ts`.
- **Rationale:** Tuân thủ tuyệt đối Hiến pháp IV, V, VII (Role-Based Color Concepts), VIII (`Booking Hotel`), X (Zero Mock Data), XI (dấu `*` đỏ không in đậm) và tiêu chuẩn custom control (`<bh-searchable-select>`).
- **Alternatives considered:**
  - *Tạo trang riêng `/manager/early-checkin-policy`:* Tách rời `StandardCheckInTime` và `EarlyCheckInTiers` thành 2 màn hình sẽ gây nguy cơ lệch đồng bộ khi Quản lý đổi `StandardCheckInTime` mà quên cập nhật mốc cuối của biểu phí Early Check-in.

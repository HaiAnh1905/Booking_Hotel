# ĐẶC TẢ TÍNH NĂNG: LỊCH PHÂN BỔ PHÒNG DÒNG THỜI GIAN & GÁN ĐA PHÒNG (RM-018)

**Feature Branch:** `018-room-assignment-timeline`  
**Ngày tạo:** 2026-11-30  
**Trạng thái:** Clarified — Ready for Planning  
**Mã Roadmap:** `RM-018`  
**Wave:** Wave 1 — Vận hành nâng cao (All-in-One OTA + Integrated PMS)  
**Module:** Frontdesk / Booking & Stay Management  
**Priority:** P1  
**Input:** `/speckit.specify RM-018` (dựa trên Roadmap – Booking & Stay Management và `docs/roadmap.md#RM-018`)

---

## 1. Tổng quan (Overview)

### 1.1. Mục tiêu

Nâng cấp năng lực phân bổ phòng vật lý từ mức theo dõi trạng thái tức thời theo từng ngày sang **Quản lý Lịch phân bổ phòng theo Dòng thời gian (Room Assignment Timeline)**, đồng thời hoàn thiện triệt để nghiệp vụ **phân bổ và nhận phòng cho Booking nhiều phòng (`RoomsCount > 1`)**.

Tính năng này vừa trực tiếp giải quyết bài toán điều phối buồng phòng hằng ngày của quầy Lễ tân, vừa đóng vai trò **nền tảng dữ liệu và quy tắc khung giờ** cho các hạng mục tiếp theo trong Wave 1 (`RM-019` Early Check-in, `RM-020` Early/Late Check-out, `RM-021` Đặt thêm phòng khi đang lưu trú):

- Theo dõi toàn bộ lịch sử dụng của từng phòng vật lý theo dòng thời gian nhiều ngày (Gantt Timeline) theo hạng phòng và tầng.
- Cho phép một phòng vật lý được phân bổ cho **nhiều Booking nối tiếp nhau** (back-to-back cùng ngày trả – nhận) nhưng tuyệt đối **ngăn chặn mọi khoảng thời gian sử dụng bị trùng lặp**.
- Kiểm tra **khoảng đệm chuyển giao (Turnover Buffer)** giữa Booking trả phòng trước và Booking nhận phòng sau trên cùng phòng để phòng có đủ thời gian dọn dẹp và tránh xung đột.
- Phát hiện sớm và hiển thị hướng dẫn điều phối khi khung giờ trả/nhận có nguy cơ xung đột với Booking kế tiếp (ví dụ tiền đề cho yêu cầu Late Check-out khi phòng đã có Booking kế tiếp).
- Hoàn thiện gán **nhiều phòng vật lý cùng lúc**, đổi từng phòng riêng lẻ và Check-in toàn bộ các phòng của Booking có nhiều phòng (`RoomsCount > 1`).
- Tự động cập nhật đồng bộ dòng thời gian ngay khi Booking được tạo, gán/đổi phòng, gia hạn, Check-in, Check-out, hủy đơn, No-Show hoặc khi có lịch đóng/bảo trì phòng.

### 1.2. Đối tượng sử dụng

- **Receptionist (Lễ tân):**
  - Theo dõi lịch sử dụng phòng trên màn hình **Dòng thời gian phòng (Room Assignment Timeline)**, chuyển đổi nhanh giữa chế độ lưới trạng thái (Room Rack) và dòng thời gian (Timeline).
  - Gán một hoặc nhiều phòng vật lý cho Booking (bao gồm đơn chờ gán phòng hoặc gán thiếu phòng), đổi từng phòng khi cần điều phối xung đột, và Check-in toàn bộ phòng của đơn.
  - Xem cảnh báo xung đột hoặc khoảng đệm chuyển giao hẹp giữa hai Booking nối tiếp và chủ động chuyển phòng cho Booking liên quan.
- **Hotel Manager (Quản lý khách sạn):**
  - Thiết lập thời gian đệm chuyển giao phòng (`TurnoverBufferMinutes`) cùng khung giờ nhận/trả phòng tiêu chuẩn ngay trên thanh công cụ Timeline của từng khách sạn phụ trách (đồng bộ với cấu hình chi nhánh).
  - Truy cập màn hình Timeline chuyên biệt (`/manager/room-timeline` — dùng chung trải nghiệm điều phối với Frontdesk trong không gian Manager) để theo dõi dòng thời gian phân bổ phòng, gán/đổi phòng và tạo Direct Booking nhiều phòng được tự động gán đủ số phòng khả dụng.
- **Customer (Khách hàng):**
  - Không truy cập giao diện Timeline nội bộ.
  - Được bảo vệ nhất quán khỏi tình trạng trùng phòng/overbooking và xem chính xác trạng thái đơn đặt phòng nhiều phòng của mình.

### 1.3. Nguyên tắc nghiệp vụ cốt lõi (Business Rules)

- **BR-001 (Khung giờ sử dụng theo ngày + giờ):** Mỗi lượt phân bổ phòng vật lý mang khoảng thời gian sử dụng hiệu lực `[PlannedCheckInDateTime, PlannedCheckOutDateTime)` tính theo múi giờ của khách sạn (mặc định giờ nhận = `StandardCheckInTime`, giờ trả = `StandardCheckOutTime`).
- **BR-002 (Booking nối tiếp hợp lệ & Khoảng đệm chuyển giao):** Một phòng vật lý có thể được gán cho nhiều Booking nối tiếp nhau nếu thời điểm nhận dự kiến của Booking sau lớn hơn hoặc bằng thời điểm trả dự kiến của Booking trước cộng thêm thời gian đệm chuyển giao của khách sạn (`Next.PlannedCheckInDateTime >= Prev.PlannedCheckOutDateTime + TurnoverBufferMinutes`).
- **BR-003 (Chặn trùng lặp tuyệt đối):** Không cho phép bất kỳ hai phân bổ phòng đang hiệu lực nào trên cùng một phòng vật lý có khoảng thời gian chồng lấn nhau hoặc vi phạm khoảng đệm chuyển giao; đồng thời không cho phép phân bổ phòng trùng với lịch đóng/bảo trì phòng (`RoomClosure` ở trạng thái đang chờ hoặc đang hiệu lực).
- **BR-004 (Đa phòng cho Booking có `RoomsCount > 1`):**
  - Một Booking đặt `N` phòng (`N >= 1`) được phép có tối đa `N` phân bổ phòng vật lý đang hiệu lực, tất cả các phòng phải khác nhau và cùng đúng hạng phòng (`RoomType`) của Booking.
  - Trạng thái phân bổ phòng của Booking phản ánh chính xác tiến độ:
    - `Unassigned`: chưa gán phòng nào (`0` phòng).
    - `PartiallyAssigned`: đã gán một phần nhưng chưa đủ (`0 < số phòng đang gán < N`).
    - `Assigned`: đã gán đủ toàn bộ `N` phòng (`số phòng đang gán == N`).
  - Đối với đơn **chưa Check-in** (`PendingConfirmation`, `PendingPayment`, `Confirmed`): cho phép gán từng phần (`PartiallyAssigned`), gỡ bớt hoặc chọn lại danh sách phòng linh hoạt trong khoảng `0` đến `N` phòng.
  - Đối với đơn **đang lưu trú (`CheckedIn`)**: bắt buộc luôn giữ đủ đúng `N` phòng đang hiệu lực (không được gỡ trống phòng xuống dưới `N`); chỉ cho phép thao tác **đổi phòng 1-đổi-1** sang phòng sạch/sẵn sàng khác cùng hạng.
  - Việc **Check-in** chỉ được phép khi Booking đã ở trạng thái `Assigned` (đủ `N` phòng) và **tất cả `N` phòng** đều sẵn sàng bàn giao (đang hoạt động, không bảo trì/khóa, sạch sẽ và không bị chiếm bởi khách khác).
- **BR-005 (Đổi từng phòng riêng lẻ trong đơn nhiều phòng):** Khi Receptionist đổi một phòng trong Booking nhiều phòng (ví dụ đơn đặt 2 phòng gồm 201 và 202, muốn đổi 202 sang 205), hệ thống chỉ hủy kích hoạt phân bổ của phòng bị thay thế (202) và tạo phân bổ cho phòng mới (205), **giữ nguyên** các phòng còn lại (201) không bị mất gán.
- **BR-006 (Không tự động đổi phòng của Booking khác):** Khi phát hiện xung đột nối tiếp hoặc xung đột với Booking kế tiếp trên cùng một phòng, hệ thống hiển thị đầy đủ thông tin xung đột và danh sách phòng trống thay thế để nhân sự chủ động mở Booking liên quan và điều phối đổi phòng; không tự ý thay đổi phòng của khách khác trong nền.
- **BR-007 (Cập nhật tức thời & nguyên tử):** Mọi thao tác gán đa phòng, đổi phòng, Check-in đa phòng, Check-out, Gia hạn (`RM-017`), Hủy đơn, No-Show phải cập nhật lịch phân bổ phòng trong giao dịch nguyên tử có kiểm soát truy cập đồng thời (chống hai nhân viên cùng gán một phòng cho hai đơn khác nhau tại cùng thời điểm).
- **BR-008 (Phạm vi phân quyền theo chi nhánh):** Receptionist và Hotel Manager chỉ được xem Timeline và thực hiện phân bổ phòng cho các khách sạn mà mình được phân công phụ trách; mọi truy cập trái phép ngoài chi nhánh đều bị từ chối ở cấp hệ thống.
- **BR-009 (Toàn quyền quyết định thuộc Backend & Đa ngôn ngữ):** Mọi kiểm tra xung đột, tính khoảng đệm, danh sách phòng khả dụng và chuyển đổi trạng thái phân bổ phòng đều do hệ thống phía máy chủ quyết định; toàn bộ giao diện Timeline và thông báo lỗi hỗ trợ đầy đủ song ngữ Việt – Anh, không dùng dữ liệu giả lập.

---

## Clarifications

### Session 2026-11-30

- Q: Với Booking đặt nhiều phòng (`RoomsCount > 1`), hệ thống nên cho phép gán từng phần và gỡ bớt phòng như thế nào ở trạng thái chưa Check-in so với trạng thái đang lưu trú (`CheckedIn`)? → A: Đơn chưa Check-in (`PendingConfirmation`, `PendingPayment`, `Confirmed`) cho phép gán từng phần (`PartiallyAssigned`), gỡ bớt hoặc thay danh sách phòng linh hoạt từ `0` đến `RoomsCount` (bắt buộc đủ `RoomsCount` phòng sạch mới được Check-in); đơn `CheckedIn` bắt buộc luôn giữ đủ đúng `RoomsCount` phòng đang hiệu lực và chỉ cho phép đổi phòng 1-đổi-1 sang phòng sạch khác.
- Q: Vai trò Hotel Manager nên truy cập Lịch phân bổ phòng dòng thời gian (Timeline) và cấu hình thời gian đệm chuyển giao (`TurnoverBufferMinutes`) ở đâu và với mức quyền thao tác nào? → A: Cung cấp màn hình Timeline cho cả Lễ tân (`/frontdesk/room-timeline`) và Quản lý (`/manager/room-timeline`, dùng chung component với quyền xem và gán/đổi phòng trong chi nhánh phụ trách); Hotel Manager cấu hình trực tiếp `TurnoverBufferMinutes` ngay trên thanh công cụ Timeline (đồng bộ với cấu hình chi nhánh).
- Q: Trong phạm vi `RM-018` (trước khi triển khai `RM-020` tính phụ thu & duyệt Late Check-out), người dùng nên kiểm tra và xử lý xung đột khung giờ với Booking kế tiếp theo cơ chế nào? → A: Kết hợp cả hai cơ chế: (1) tự động hiển thị chỉ báo khoảng đệm chuyển giao giữa hai Booking nối tiếp cùng phòng ngay trên Timeline (xanh khi đạt buffer, đỏ/cảnh báo khi thiếu buffer hoặc chồng lấn), và (2) cung cấp công cụ mô phỏng "Kiểm tra xung đột đổi khung giờ" trong Drawer chi tiết thanh Booking (chọn giờ trả/nhận thử nghiệm để xem Booking kế tiếp bị ảnh hưởng, danh sách phòng trống cùng hạng và nút chuyển phòng nhanh; chỉ mô phỏng kiểm tra, không lưu đổi giờ/phí vì phần phê duyệt & tính phí thuộc `RM-020`).
- Q: Khi Hotel Manager cấu hình thời gian đệm chuyển giao (`TurnoverBufferMinutes`) lớn hơn khoảng trống giữa giờ trả và giờ nhận tiêu chuẩn (ví dụ trả `12:00` – nhận `14:00` = `120 phút`, nhưng Manager nhập `150 phút`), hệ thống nên xử lý thế nào? → A: Cho phép lưu trong phạm vi `0–240 phút`; nếu `TurnoverBufferMinutes` vượt quá khoảng trống tiêu chuẩn (`StandardCheckInTime - StandardCheckOutTime`), hệ thống hiển thị cảnh báo trực quan nêu rõ tác động lên các đơn nối tiếp cùng ngày và yêu cầu xác nhận trước khi lưu.
- Q: Trên màn hình Room Assignment Timeline và danh sách Đơn chờ gán phòng, hệ thống nên hiển thị mặc định các trạng thái Booking nào? → A: Dòng thời gian mặc định hiển thị `Confirmed`, `CheckedIn` (kèm khối `RoomClosure`) và có nút bật/tắt đơn `Completed` cho ngày quá khứ (mặc định bật khi khung ngày chứa ngày quá khứ); danh sách Đơn chờ gán phòng mặc định hiển thị `Confirmed` (`Unassigned`/`PartiallyAssigned`) và có bộ lọc bổ sung để hiện `PendingConfirmation` / `PendingPayment` (cho phép gán trước cho `PendingConfirmation`; luôn loại trừ `Cancelled`/`Rejected`/`NoShow`).

---

## 2. Kịch bản người dùng & kiểm thử (User Scenarios & Testing) *(mandatory)*

### User Story 1 — Lễ tân theo dõi lịch phân bổ phòng theo dòng thời gian (Priority: P1)

**Là Receptionist**, tôi muốn xem sơ đồ lịch phân bổ phòng theo dòng thời gian nhiều ngày (từng phòng vật lý theo hàng, từng ngày theo cột) để quan sát ngay phòng nào đang có khách, phòng nào có nhiều Booking nối tiếp nhau, phòng nào bị đóng bảo trì và những đơn nào chưa được gán đủ phòng.

**Why this priority**: Đây là lõi quan sát trực quan của phân hệ Room Assignment Timeline; nếu không nhìn thấy dòng thời gian theo phòng, Lễ tân không thể phát hiện sớm điểm nghẽn nối tiếp hoặc phòng trống nối ngày để điều phối.

**Independent Test**: Có thể kiểm thử độc lập bằng cách mở màn hình Dòng thời gian phòng của một khách sạn đã có dữ liệu phòng, Booking `Confirmed`/`CheckedIn`/`Completed`, Booking nối tiếp cùng phòng và lịch đóng phòng `RoomClosure`, sau đó kiểm tra hiển thị theo khoảng 7/14/30 ngày và bộ lọc hạng phòng/tầng/từ khóa.

**Acceptance Scenarios**:

1. **Given** khách sạn có nhiều hạng phòng, các phòng vật lý và các Booking đang hoạt động (`Confirmed`, `CheckedIn`) trong khoảng 14 ngày tới, **When** Receptionist mở màn hình **Lịch phân bổ phòng (Room Timeline)** (từ thanh điều hướng Lễ tân hoặc chuyển tab từ Room Rack), **Then** hệ thống hiển thị bảng dòng thời gian với danh sách phòng vật lý nhóm theo hạng phòng/tầng ở cột trái và trục ngày ở phía trên, mỗi lượt phân bổ phòng hiển thị thành thanh ngang kéo dài chính xác từ ngày nhận đến ngày trả kèm mã Booking, tên khách và trạng thái màu phân biệt.
2. **Given** phòng 201 có Booking A (`01/12 → 03/12`, `CheckedIn`) và Booking B (`03/12 → 05/12`, `Confirmed`) nối tiếp nhau, **When** Receptionist xem Timeline trong tuần `01/12 → 07/12`, **Then** cả hai thanh Booking A và Booking B cùng xuất hiện nối tiếp nhau trên hàng của phòng 201 mà không che khuất hay ghi đè nhau, đồng thời thể hiện rõ mốc chuyển giao ngày `03/12` (giờ trả dự kiến của A → giờ nhận dự kiến của B).
3. **Given** phòng 203 có lịch đóng phòng bảo trì (`RoomClosure` trạng thái `Pending` hoặc `Active`) từ `04/12` đến `06/12`, **When** Receptionist xem Timeline, **Then** khoảng thời gian đóng phòng được hiển thị bằng khối trực quan riêng biệt (kèm lý do đóng phòng khi rê chuột/nhấn vào) để phân biệt với Booking khách ở.
4. **Given** khách sạn có các Booking trong khoảng ngày đang xem nhưng chưa gán phòng (`Unassigned`) hoặc mới gán một phần (`PartiallyAssigned`), **When** Receptionist xem màn hình Timeline, **Then** khu vực danh sách đơn chờ gán phòng mặc định hiển thị các đơn `Confirmed` kèm tùy chọn bật lọc bổ sung `PendingConfirmation` / `PendingPayment` (hiển thị rõ mã Booking, trạng thái, tên khách, hạng phòng, số phòng đã gán / tổng số phòng cần gán, ngày nhận–trả) để Lễ tân mở gán phòng trực tiếp; các đơn `Cancelled`, `Rejected`, `NoShow` luôn được loại trừ.
5. **Given** Receptionist lọc theo Hạng phòng, Tầng, Từ khóa (mã Booking / tên khách / số phòng) hoặc đổi khung xem (`7 ngày`, `14 ngày`, `30 ngày`, nút Hôm nay / Trước / Sau), **When** áp dụng bộ lọc, **Then** Timeline cập nhật tức thời đúng dữ liệu thực từ hệ thống; nếu không có phòng/đơn phù hợp thì hiển thị trạng thái rỗng chuẩn.

---

### User Story 2 — Gán đa phòng, đổi từng phòng và Check-in cho Booking nhiều phòng (Priority: P1)

**Là Receptionist**, tôi muốn gán đủ nhiều phòng vật lý cho một Booking có `RoomsCount > 1`, đổi riêng từng phòng khi cần và thực hiện Check-in đồng loạt tất cả các phòng của đơn đó để không còn bị giới hạn 1 phòng/đơn như trước đây.

**Why this priority**: Booking nhiều phòng đã được hỗ trợ ở luồng đặt phòng khách hàng (`RM-015`) và gia hạn (`RM-017`), nhưng khâu gán phòng & Check-in hiện mới chỉ xử lý 1 phòng — hoàn thiện điểm gãy này là bắt buộc để lịch phân bổ phòng chính xác cho mọi đơn đặt.

**Independent Test**: Có thể kiểm thử độc lập bằng cách tạo một Booking có `RoomsCount = 2`, mở chức năng gán phòng chọn 2 phòng trống (201 và 202), đổi riêng phòng 202 sang 203 (giữ nguyên 201), sau đó thực hiện Check-in và xác nhận cả 201 và 203 đều chuyển sang đang có khách và hiển thị trên Timeline.

**Acceptance Scenarios**:

1. **Given** một Booking `Confirmed` có `RoomsCount = 2` (Hạng Superior) chưa được gán phòng (`Unassigned`), **When** Receptionist mở modal Gán phòng, **Then** hệ thống hiển thị tiến độ `0/2 phòng`, chỉ liệt kê các phòng vật lý hạng Superior khả dụng cho toàn bộ khoảng thời gian lưu trú (không trùng phân bổ, không trùng bảo trì), và cho phép chọn cùng lúc tối đa 2 phòng (ví dụ `201` và `202`).
2. **Given** Receptionist chọn 1 phòng (`201`) trên đơn `RoomsCount = 2` và xác nhận lưu trước, **When** hệ thống xử lý thành công, **Then** phòng `201` được gán cho đơn, trạng thái phân bổ phòng của Booking chuyển sang **`PartiallyAssigned`** (hiển thị `1/2 phòng`), và hệ thống vẫn chưa cho phép Check-in cho đến khi gán đủ phòng thứ 2.
3. **Given** Receptionist chọn đủ 2 phòng (`201` và `202`) cho đơn `RoomsCount = 2`, **When** xác nhận gán phòng, **Then** cả 2 bản ghi `RoomAssignment` đều kích hoạt (`IsActive = true`), trạng thái phân bổ chuyển sang **`Assigned`**, và cả hai hàng phòng `201`, `202` trên Timeline đều hiển thị thanh Booking này.
4. **Given** Booking `RoomsCount = 2` đang được gán phòng `201` và `202` (ở trạng thái `Confirmed` hoặc `CheckedIn`), **When** Receptionist chọn đổi riêng phòng `202` sang phòng `205`, **Then** chỉ phân bổ của phòng `202` được hủy kích hoạt và thay bằng phòng `205`, phòng `201` vẫn giữ nguyên phân bổ hiện tại, trạng thái chiếm dụng của phòng `202` được tính lại chính xác và Timeline cập nhật tức thời.
5. **Given** Booking `Confirmed` có `RoomsCount = 2` đã gán đủ 2 phòng sạch sẵn sàng (`201` và `205`), **When** Receptionist thực hiện Check-in, **Then** hệ thống kiểm tra sẵn sàng cho **cả 2 phòng**, chuyển Booking sang `CheckedIn`, ghi nhận `ActualCheckInTime`, và đồng loạt chuyển cả phòng `201` và `205` sang trạng thái đang có khách (`Occupied`).
6. **Given** Hotel Manager tạo một Direct Booking với `NumberOfRooms = 3`, **When** khách sạn đang có 3 phòng trống phù hợp, **Then** hệ thống tự động gán đủ cả 3 phòng (`Assigned`); nếu chỉ có 2 phòng trống ngay lúc đó thì gán 2 phòng và đánh dấu `PartiallyAssigned` để Lễ tân gán bổ sung phòng thứ 3 trước khi Check-in.

---

### User Story 3 — Cho phép Booking nối tiếp & Chống trùng lịch theo khung ngày-giờ kèm khoảng đệm chuyển giao (Priority: P1)

**Là Receptionist**, tôi muốn hệ thống cho phép gán nhiều Booking nối tiếp nhau trên cùng một phòng nhưng tự động chặn mọi trường hợp trùng khung giờ hoặc không đủ thời gian dọn phòng chuyển giao giữa hai Booking để tránh sự cố giao phòng khi khách đến.

**Why this priority**: Chống trùng phòng ở mức ngày + giờ kết hợp khoảng đệm chuyển giao là quy tắc toàn vẹn cốt lõi của hệ thống PMS; nếu vi phạm sẽ dẫn đến hai khách cùng bị xếp vào một phòng hoặc phòng chưa kịp dọn cho khách kế tiếp.

**Independent Test**: Có thể kiểm thử độc lập bằng các kịch bản kiểm tra xung đột khung giờ và khoảng đệm: nối tiếp chuẩn (`12:00 → 14:00` với buffer 60 phút → hợp lệ), nối tiếp thiếu buffer (`13:30 → 14:00` với buffer 60 phút → bị chặn), chồng lấn trực tiếp (`15:00 → 14:00` → bị chặn), và hai yêu cầu gán cùng phòng đồng thời (chỉ 1 yêu cầu thành công).

**Acceptance Scenarios**:

1. **Given** khách sạn có giờ trả chuẩn `12:00`, giờ nhận chuẩn `14:00` và thời gian đệm chuyển giao `60 phút`; phòng `201` đã có Booking A (`01/12 14:00 → 03/12 12:00`), **When** Receptionist gán phòng `201` cho Booking B (`03/12 14:00 → 05/12 12:00`), **Then** hệ thống tính khoảng trống giữa A và B là `120 phút >= 60 phút` và cho phép gán thành công.
2. **Given** phòng `201` có Booking A dự kiến trả lúc `03/12 13:30` và khách sạn cấu hình khoảng đệm `60 phút`, **When** Receptionist cố gán phòng `201` cho Booking B có giờ nhận dự kiến `03/12 14:00`, **Then** hệ thống từ chối gán phòng do khoảng trống chỉ còn `30 phút < 60 phút`, hiển thị rõ mã Booking A, giờ trả dự kiến và thời gian đệm tối thiểu yêu cầu.
3. **Given** phòng `201` đã có Booking A (`01/12 → 04/12`), **When** Receptionist cố gán phòng `201` cho Booking C (`03/12 → 06/12`), **Then** hệ thống chặn tuyệt đối do khoảng thời gian sử dụng bị trùng lặp (`03/12 → 04/12`) và loại phòng `201` khỏi danh sách phòng khả dụng của Booking C.
4. **Given** phòng `201` có lịch đóng phòng `RoomClosure` từ `04/12` đến `05/12`, **When** Receptionist cố gán phòng `201` cho Booking D (`03/12 → 06/12`), **Then** hệ thống chặn gán phòng và thông báo rõ lý do cùng thời gian đóng phòng.
5. **Given** hai Receptionist đồng thời nhấn xác nhận gán cùng phòng `201` cho hai Booking khác nhau trùng ngày, **When** hai yêu cầu gửi tới máy chủ cùng lúc, **Then** cơ chế khóa đồng thời chỉ cho phép đúng một yêu cầu thành công và trả về thông báo xung đột rõ ràng cho yêu cầu còn lại, không phát sinh dữ liệu trùng lặp.

---

### User Story 4 — Kiểm tra, cảnh báo và điều phối xung đột nối tiếp khi dự kiến trả muộn / đổi khung giờ (Priority: P2)

**Là Receptionist**, khi khách đang ở (hoặc sắp ở) phòng có nhu cầu trả phòng muộn hoặc thay đổi khung giờ nhưng phòng đó đã có Booking kế tiếp, tôi muốn hệ thống chỉ rõ Booking kế tiếp bị xung đột và gợi ý phòng trống cùng hạng để tôi chủ động chuyển phòng cho Booking kế tiếp ngay từ Timeline.

**Why this priority**: Đáp ứng trực tiếp yêu cầu xử lý tình huống khách yêu cầu Late Check-out khi phòng đã có Booking kế tiếp, tạo cầu nối liền mạch với `RM-020` và giảm tối đa thao tác tìm kiếm thủ công cho Lễ tân.

**Independent Test**: Có thể kiểm thử độc lập bằng cách tạo phòng `201` có Booking A (`CheckedIn`, trả ngày `03/12 12:00`) và Booking B (`Confirmed`, nhận ngày `03/12 14:00`), kích hoạt kiểm tra khả năng trả muộn đến `15:00` cho Booking A, xác nhận hệ thống chỉ rõ Booking B bị xung đột và hiển thị danh sách phòng trống cùng hạng để đổi phòng cho Booking B; sau khi đổi Booking B sang `202`, kiểm tra lại cho thấy không còn xung đột.

**Acceptance Scenarios**:

1. **Given** phòng `201` đang có Booking A (`01/12 → 03/12 12:00`) và Booking B nối tiếp (`03/12 14:00 → 05/12`), **When** Receptionist kiểm tra tác động khung giờ (ví dụ kiểm tra trả muộn đến `03/12 15:00` hoặc kiểm tra khung chuyển giao trên Timeline), **Then** hệ thống phát hiện xung đột trực tiếp với Booking B và hiển thị đầy đủ: mã Booking B, tên khách, giờ nhận dự kiến (`03/12 14:00`), phòng bị xung đột (`201`), số phút thiếu hụt so với khoảng đệm chuyển giao và trạng thái có thể điều phối hay không.
2. **Given** trong tình huống xung đột trên, khách sạn còn phòng `202` cùng hạng phòng trống trong giai đoạn `03/12 → 05/12`, **When** hệ thống hiển thị cảnh báo xung đột, **Then** hệ thống gợi ý danh sách phòng trống thay thế (`202`) cùng nút thao tác nhanh mở hộp thoại chuyển phòng cho Booking B (không tự động chuyển ngầm).
3. **Given** Receptionist thực hiện chuyển Booking B từ phòng `201` sang phòng `202`, **When** hoàn tất chuyển phòng, **Then** Timeline cập nhật ngay Booking B sang hàng phòng `202`, cảnh báo xung đột trên phòng `201` được xóa sạch, và phòng `201` đủ điều kiện cho khung giờ trả muộn đến `15:00` (hoặc gia hạn tiếp).
4. **Given** trong tình huống xung đột trên, không còn bất kỳ phòng nào cùng hạng trống trong giai đoạn `03/12 → 05/12`, **When** Receptionist kiểm tra xung đột, **Then** hệ thống thông báo rõ không còn phòng cùng hạng để chuyển cho Booking B và không cho phép duyệt thay đổi khung giờ gây chồng lấn trên phòng `201`.

---

### User Story 5 — Đồng bộ tự động Timeline khi Booking thay đổi/hủy & Cấu hình khoảng đệm chuyển giao (Priority: P2)

**Là Receptionist và Hotel Manager**, tôi muốn mọi thay đổi của Booking (gia hạn, hủy đơn, No-Show, Check-in, Check-out, đóng phòng) đều tự động phản ánh chính xác trên Timeline, và Hotel Manager có thể cấu hình thời gian đệm chuyển giao phù hợp cho từng khách sạn.

**Why this priority**: Bảo đảm Timeline luôn là nguồn sự thật đáng tin cậy duy nhất (single source of truth) và cho phép mỗi chi nhánh khách sạn điều chỉnh thời gian dọn phòng chuyển giao sát với năng lực vận hành thực tế.

**Independent Test**: Có thể kiểm thử độc lập bằng cách: (a) Hotel Manager cập nhật `TurnoverBufferMinutes` từ `60` lên `90` phút và kiểm chứng quy tắc chống trùng dùng giá trị mới; (b) thực hiện lần lượt Gia hạn (`RM-017`), Hủy đơn, No-Show, Check-out và xác nhận Timeline tự động kéo dài hoặc giải phóng khung giờ tương ứng.

**Acceptance Scenarios**:

1. **Given** Booking A đang hiển thị trên Timeline phòng `201` (`01/12 → 03/12`), **When** Receptionist gia hạn lưu trú (`RM-017`) thêm 2 đêm (`01/12 → 05/12`), **Then** thanh Booking A trên Timeline tự động kéo dài đến `05/12` với `PlannedCheckOutDateTime` cập nhật tương ứng.
2. **Given** Booking B (`Confirmed`) đang được gán phòng `201` (`05/12 → 07/12`), **When** Booking B bị **Hủy (`Cancelled`)** hoặc đánh dấu **No-Show**, **Then** các phân bổ phòng của Booking B bị hủy kích hoạt ngay, khoảng `05/12 → 07/12` trên hàng phòng `201` lập tức trống trên Timeline và sẵn sàng gán cho Booking khác.
3. **Given** Booking A (`CheckedIn`) trên phòng `201` thực hiện **Check-out (`Completed`)**, **When** Receptionist xem Timeline trong phạm vi có ngày quá khứ (khi bật tùy chọn hiển thị đơn đã hoàn tất), **Then** lịch sử lưu trú của Booking A vẫn có thể tra cứu ở trạng thái đã hoàn tất, trong khi khoảng thời gian từ sau thời điểm trả phòng vẫn trống để đón Booking kế tiếp.
4. **Given** Hotel Manager đang quản lý chi nhánh khách sạn được phân công, **When** Hotel Manager cập nhật cấu hình **Thời gian đệm chuyển giao (`TurnoverBufferMinutes`)** (trong khoảng hợp lệ `0` đến `240` phút), **Then** hệ thống lưu cấu hình cho riêng chi nhánh đó và áp dụng ngay cho mọi phép kiểm tra xung đột nối tiếp và hiển thị cảnh báo trên Timeline; Receptionist chỉ được xem giá trị này, không được chỉnh sửa.

---

### Edge Cases (Trường hợp biên)

| # | Tình huống biên | Hành vi mong đợi của hệ thống |
|---|---|---|
| EC-01 | Booking cũ trước `RM-018` chưa có giá trị `PlannedCheckInDateTime` / `PlannedCheckOutDateTime` | Các phân bổ phòng đã tồn tại trước đó tự động được chuẩn hóa khung giờ từ ngày nhận/trả kết hợp giờ tiêu chuẩn của khách sạn (`StandardCheckInTime` / `StandardCheckOutTime`, mặc định `14:00` / `12:00`), bảo đảm tương thích ngược 100%. |
| EC-02 | Khách sạn cấu hình `StandardCheckOutTime = 12:00`, `StandardCheckInTime = 14:00`, nhưng Hotel Manager đặt `TurnoverBufferMinutes = 150` (> 120 phút) | Hệ thống vẫn cho phép lưu trong biên `0–240 phút`, nhưng hiển thị cảnh báo trực quan nêu rõ khoảng đệm vượt quá khoảng trống giữa giờ trả và giờ nhận tiêu chuẩn (120 phút) — khiến các Booking nối tiếp cùng ngày theo giờ chuẩn bị báo thiếu khoảng đệm — và yêu cầu Manager xác nhận trước khi lưu. |
| EC-03 | Booking đặt `RoomsCount = 3` nhưng Lễ tân gửi danh sách phòng chứa trùng lặp ID (`[201, 201, 202]`) hoặc vượt quá `RoomsCount` (4 phòng) | Backend từ chối ngay với lỗi xác thực rõ ràng, không tạo phân bổ trùng lặp và không cho phép gán quá số lượng `RoomsCount`. |
| EC-04 | Booking `CheckedIn` có `RoomsCount = 2` (phòng `201` và `202`) muốn đổi phòng `202` sang phòng `203` đang `Dirty` (chưa dọn sạch) | Vì Booking đang `CheckedIn` (khách chuyển vào ở ngay), hệ thống bắt buộc phòng đích `203` phải sạch và sẵn sàng (`Ready`), từ chối nếu `Dirty`/`Cleaning`/`Occupied`/`Blocked`. |
| EC-05 | Booking `Confirmed` (chưa Check-in, ngày nhận ở tương lai) muốn gán trước phòng `203` hiện đang `Dirty` hoặc đang có khách khác ở nhưng khách đó trả trước ngày nhận của Booking này | Cho phép gán trước (pre-assign) nếu không chồng lấn khung ngày-giờ + buffer trên lịch phân bổ (không yêu cầu phòng phải sạch ngay hôm nay nếu ngày nhận là ngày tương lai); đến thời điểm Check-in mới bắt buộc kiểm tra phòng sạch & sẵn sàng. |
| EC-06 | Trong Booking nhiều phòng (`RoomsCount = 2`), phòng `201` sạch nhưng phòng `202` vẫn đang `Dirty` khi đến lúc Check-in | Hệ thống chặn Check-in nguyên tử (không Check-in nửa chừng 1 phòng), báo rõ phòng `202` chưa sẵn sàng để Lễ tân đổi phòng `202` sang phòng sạch khác hoặc chờ dọn xong rồi mới Check-in cả đơn. |
| EC-07 | Phòng bị đưa vào bảo trì/ngưng hoạt động (`RoomClosure` Emergency hoặc `OutOfService`) khi đang có Booking tương lai đã gán trên Timeline | Khối `RoomClosure` chồng lấn với thanh Booking trên Timeline được đánh dấu cảnh báo xung đột nổi bật để Lễ tân thấy ngay và chuyển phòng cho Booking bị ảnh hưởng. |
| EC-08 | Booking kéo dài vượt ra ngoài khung cửa sổ ngày đang xem trên Timeline (ví dụ cửa sổ `01/12 → 14/12`, Booking từ `28/11 → 05/12` hoặc `10/12 → 20/12`) | Thanh Booking vẫn được hiển thị cắt gọn gọn gàng theo rìa trái/phải của cửa sổ kèm dấu chỉ hướng tiếp nối, tooltip hiển thị đầy đủ ngày nhận–trả gốc. |
| EC-09 | Hai nhân viên đồng thời đổi hoặc gán cùng một phòng vật lý (hoặc thao tác trên cùng một Booking nhiều phòng) | Hệ thống áp dụng khóa đồng thời theo thứ tự định trước (`Room` / `Booking`) trong Transaction; 1 yêu cầu thành công, yêu cầu còn lại nhận lỗi xung đột rõ ràng để tải lại dữ liệu mới nhất. |
| EC-10 | Lễ tân cố truy cập lịch Timeline hoặc gán phòng cho khách sạn không nằm trong danh sách phân công (`UserHotelAssignment`) | Hệ thống từ chối truy cập trái phép ngay tại máy chủ và hiển thị thông báo không có quyền thực hiện. |

---

## 3. Yêu cầu hệ thống (Requirements) *(mandatory)*

### 3.1. Functional Requirements

- **FR-001 (Dữ liệu khung ngày-giờ phân bổ phòng):** Hệ thống MUST lưu trữ khoảng thời gian sử dụng dự kiến ở mức ngày + giờ (`PlannedCheckInDateTime`, `PlannedCheckOutDateTime`) cho mọi phân bổ phòng (`RoomAssignment`) theo múi giờ của khách sạn, tự động khởi tạo theo `CheckInDate + StandardCheckInTime` và `CheckOutDate + StandardCheckOutTime` khi không có khung giờ tùy chỉnh.
- **FR-002 (Cấu hình thời gian đệm chuyển giao):** Hệ thống MUST hỗ trợ thuộc tính thời gian đệm chuyển giao phòng (`TurnoverBufferMinutes`, mặc định `60` phút, hợp lệ trong khoảng `0`–`240` phút) trên từng cơ sở khách sạn; cho phép Hotel Manager (và Tenant Admin) cấu hình trực tiếp từ thanh công cụ màn hình Timeline (đồng bộ với thông tin cấu hình chi nhánh), hiển thị cảnh báo và yêu cầu xác nhận khi giá trị lớn hơn khoảng trống tiêu chuẩn (`StandardCheckInTime - StandardCheckOutTime`), và hiển thị chế độ chỉ đọc cho Receptionist.
- **FR-003 (Quy tắc kiểm tra xung đột nối tiếp & khoảng đệm):** Hệ thống MUST kiểm tra xung đột giữa hai phân bổ phòng đang hiệu lực trên cùng một phòng vật lý theo công thức khung ngày-giờ kèm khoảng đệm: hai khoảng `[StartA, EndA)` và `[StartB, EndB)` được xem là **xung đột** nếu `StartA < EndB + Buffer` và `StartB < EndA + Buffer` (ngoại trừ các phân bổ thuộc cùng một Booking không thể trùng cùng phòng vật lý).
- **FR-004 (Kiểm tra xung đột lịch đóng phòng):** Hệ thống MUST kiểm tra chồng lấn giữa khoảng thời gian phân bổ phòng với mọi lịch đóng/bảo trì phòng (`RoomClosure` trạng thái `Pending` hoặc `Active`) và chặn gán phòng nếu trùng lặp.
- **FR-005 (Trạng thái phân bổ đa phòng):** Hệ thống MUST mở rộng trạng thái phân bổ phòng của Booking hỗ trợ 3 mức rõ ràng: `Unassigned` (`0` phòng), `PartiallyAssigned` (`0 < số phòng đang gán < RoomsCount`), và `Assigned` (`số phòng đang gán == RoomsCount`).
- **FR-006 (Gán/gỡ đa phòng cho Booking chưa Check-in):** Hệ thống MUST cho phép Receptionist chọn, bổ sung, gỡ bớt hoặc cập nhật danh sách từ `0` đến `RoomsCount` phòng vật lý riêng biệt cùng hạng phòng cho các Booking chưa Check-in (`PendingConfirmation`, `PendingPayment`, `Confirmed`) trong một giao dịch nguyên tử và cập nhật tương ứng trạng thái `Unassigned` / `PartiallyAssigned` / `Assigned`.
- **FR-007 (Đổi phòng 1-đổi-1 & bảo toàn đủ phòng cho Booking `CheckedIn`):** Hệ thống MUST hỗ trợ thao tác thay thế một phòng cụ thể (`FromRoomId → ToRoomId`) trong Booking nhiều phòng mà không hủy kích hoạt các phòng khác của cùng Booking; riêng đối với Booking đang `CheckedIn`, hệ thống MUST chặn mọi thao tác làm giảm số phòng đang gán xuống nhỏ hơn `RoomsCount` và chỉ cho phép đổi 1-đổi-1 sang phòng sạch/sẵn sàng cùng hạng.
- **FR-008 (Check-in nguyên tử cho Booking nhiều phòng):** Hệ thống MUST cho phép Receptionist Check-in Booking có `RoomsCount >= 1` với danh sách đủ `RoomsCount` phòng sạch/sẵn sàng; kiểm tra đủ số lượng phòng, điều kiện phòng sạch và không trùng lịch cho **tất cả** các phòng trước khi chuyển Booking sang `CheckedIn` và đồng loạt chuyển các phòng sang `Occupied`.
- **FR-009 (Gán đa phòng cho Direct Booking):** Khi Hotel Manager tạo Direct Booking có `NumberOfRooms > 1`, hệ thống MUST tự động tìm và gán tối đa `NumberOfRooms` phòng khả dụng không trùng lịch, đặt trạng thái `Assigned` nếu đủ hoặc `PartiallyAssigned` nếu thiếu (thay vì dừng sau 1 phòng).
- **FR-010 (Truy vấn dữ liệu Room Assignment Timeline):** Hệ thống MUST cung cấp dữ liệu Timeline theo khoảng ngày tùy chọn (`FromDate` → `ToDate`, tối đa 31 ngày mỗi truy vấn) gồm: cấu hình giờ chuẩn & buffer của khách sạn, danh sách phòng vật lý kèm trạng thái hiện tại, danh sách thanh phân bổ phòng trong khoảng thời gian (mặc định gồm `Confirmed`, `CheckedIn` — kể cả Booking nối tiếp trên cùng phòng — và hỗ trợ bật/tắt đơn `Completed` cho ngày quá khứ, mặc định bật khi khung ngày chứa ngày quá khứ; hiển thị thêm thanh đã gán trước của `PendingConfirmation`/`PendingPayment` nếu có; luôn loại trừ `Cancelled`/`Rejected`/`NoShow`), danh sách khối `RoomClosure`, cảnh báo xung đột/khoảng đệm hẹp, và danh sách Booking chưa gán đủ phòng (`Unassigned` / `PartiallyAssigned`, mặc định lọc `Confirmed` kèm tùy chọn bao gồm `PendingConfirmation`/`PendingPayment`).
- **FR-011 (Giao diện Room Assignment Timeline cho Lễ tân & Quản lý):** Hệ thống MUST cung cấp màn hình Dòng thời gian phòng dùng chung cho cả phân hệ Lễ tân (`/frontdesk/room-timeline`, theo Concept Lễ tân `#99FF99` & `#808080`, có nút chuyển đổi nhanh qua lại với `/frontdesk/room-rack`) và phân hệ Quản lý (`/manager/room-timeline`, theo Concept Quản lý Sidebar Đen `#000000` & Cyan `#00FFFF`, tự đồng bộ theo chi nhánh đang chọn và cho phép gán/đổi phòng cùng cấu hình `TurnoverBufferMinutes`), hỗ trợ điều hướng khung ngày (`7`/`14`/`30` ngày, Hôm nay, Trước/Sau), lọc theo Hạng phòng, Tầng, Từ khóa và tùy chọn ẩn/hiện đơn `Completed` trong quá khứ.
- **FR-012 (Tương tác điều phối trực tiếp trên Timeline):** Từ màn hình Timeline, Receptionist MUST có thể: (a) nhấn vào thanh Booking để xem chi tiết / gán lại phòng / Check-in / Gia hạn / Check-out; (b) nhấn vào đơn trong danh sách chờ gán phòng để mở hộp thoại chọn đủ phòng trống khả dụng; (c) xem trực tiếp danh sách phòng trống gợi ý khi xử lý cảnh báo xung đột.
- **FR-013 (Chỉ báo chuyển giao & Mô phỏng xung đột khung giờ với Booking kế tiếp):** Hệ thống MUST: (a) tự động hiển thị chỉ báo khoảng đệm chuyển giao (turnover indicator) ngay tại điểm nối tiếp giữa hai thanh Booking cùng phòng trên Timeline (hiển thị số phút trống: xanh khi đạt `TurnoverBufferMinutes`, đỏ/cảnh báo khi thiếu buffer hoặc chồng lấn); và (b) cung cấp công cụ mô phỏng **"Kiểm tra xung đột đổi khung giờ"** trong Drawer chi tiết thanh Booking (cho phép nhập giờ trả/nhận thử nghiệm — không ghi đè dữ liệu Booking/phí vì phần lưu & tính phí thuộc `RM-020`) trả về danh sách Booking kế tiếp/trước đó bị ảnh hưởng, thời gian thiếu hụt khoảng đệm, lịch đóng phòng trùng (nếu có) và danh sách phòng trống cùng hạng kèm nút mở chuyển phòng cho Booking bị xung đột — tuyệt đối không tự động đổi phòng của Booking khác.
- **FR-014 (Đồng bộ tự động khi Booking thay đổi hoặc hủy):** Hệ thống MUST tự động cập nhật `RoomAssignment` (và khung ngày-giờ dự kiến) mỗi khi Booking được gia hạn (`RM-017`), đổi phòng, Check-in, Check-out, Hủy đơn hoặc No-Show, bảo đảm Timeline và danh sách phòng khả dụng phản ánh trạng thái mới ngay lập tức.
- **FR-015 (Danh sách phòng khả dụng cho gán trước vs Check-in):** Hệ thống MUST phân biệt rõ điều kiện lọc phòng khả dụng: khi gán trước cho Booking ở tương lai (`CheckInDate > hôm nay`) kiểm tra trạng thái hoạt động (`Active`), không bị khóa (`Blocked`) và không trùng lịch phân bổ/đóng phòng theo khung ngày-giờ + buffer; khi Check-in ngay (hoặc đổi phòng cho đơn `CheckedIn`) kiểm tra bổ sung phòng không đang bị chiếm (`Occupied`) và đã dọn sạch (`Clean`/`Inspected`).
- **FR-016 (Kiểm soát đồng thời & Toàn vẹn giao dịch):** Mọi thao tác gán đa phòng, đổi phòng và Check-in đa phòng MUST thực hiện trong giao dịch nguyên tử kèm khóa đồng thời theo thứ tự cố định trên Booking và các Phòng liên quan để ngăn chặn tuyệt đối race condition (2 đơn cùng chiếm 1 phòng).
- **FR-017 (Nhật ký kiểm toán điều phối phòng):** Hệ thống MUST ghi nhận nhật ký kiểm toán (`StayOperationAuditLog`) cho các thao tác đổi phòng và điều phối xử lý xung đột (người thực hiện, thời điểm, phòng cũ → phòng mới, lý do nếu có) để Hotel Manager tra cứu đối soát.
- **FR-018 (Phân quyền & Cô lập dữ liệu):** Toàn bộ chức năng Timeline và gán/đổi đa phòng MUST kiểm tra quyền truy cập tương ứng (`Rooms.Default`, `Bookings.Default`, `Bookings.Edit`, `Bookings.CheckIn`, cấu hình khách sạn cho `HotelManager`/`TenantAdmin`) và kiểm tra nghiêm ngặt phạm vi khách sạn được phân công (`UserHotelAssignment`).
- **FR-019 (Tương thích đồng bộ các màn hình hiện có):** Bảng danh sách đặt phòng Lễ tân (`/frontdesk/reservations`), Sơ đồ phòng (`/frontdesk/room-rack`), Check-in/Check-out (`/frontdesk/check-in-out`) và Danh sách đặt phòng Quản lý (`/manager/bookings`) MUST hiển thị chính xác danh sách đầy đủ các phòng đã gán và trạng thái `PartiallyAssigned` (ví dụ `1/2 phòng`) cho Booking nhiều phòng.
- **FR-020 (Đa ngôn ngữ & Không dữ liệu ảo):** 100% nhãn giao diện, trạng thái, bộ lọc, tooltip, cảnh báo xung đột và thông báo lỗi MUST sử dụng cơ chế bản địa hóa song ngữ Việt – Anh đầy đủ, không có chuỗi cố định và không sử dụng dữ liệu giả lập.

### 3.2. Key Entities

- **RoomAssignment (Phân bổ phòng vật lý — mở rộng):** Đại diện cho một lượt phân bổ một phòng vật lý cụ thể cho một Booking trong khoảng thời gian lưu trú. Bổ sung thuộc tính khung giờ dự kiến (`PlannedCheckInDateTime`, `PlannedCheckOutDateTime`) song song với `FromDate`, `ToDate`, `IsActive` để kiểm soát trùng lặp theo ngày + giờ và hỗ trợ Booking nối tiếp kèm khoảng đệm chuyển giao.
- **Hotel (Cơ sở khách sạn — mở rộng):** Bổ sung thuộc tính `TurnoverBufferMinutes` (thời gian đệm chuyển giao/dọn phòng giữa hai Booking nối tiếp trên cùng phòng, mặc định `60` phút) bên cạnh `StandardCheckInTime`, `StandardCheckOutTime` và `TimeZoneId`.
- **Booking (Đơn đặt phòng — cập nhật trạng thái phân bổ):** Mở rộng trạng thái phân bổ phòng (`RoomAssignmentStatus`) bổ sung giá trị `PartiallyAssigned` để phản ánh chính xác các Booking nhiều phòng (`RoomsCount > 1`) mới được gán một phần phòng; liên kết một-nhiều với các `RoomAssignment` đang hoạt động.
- **RoomClosure (Lịch đóng/bảo trì phòng — tích hợp đọc & kiểm tra xung đột):** Được chiếu trực tiếp lên Timeline và tham gia kiểm tra xung đột với mọi phân bổ phòng.
- **StayOperationAuditLog (Nhật ký thao tác lưu trú — mở rộng loại hành động):** Bổ sung loại hành động ghi nhận việc gán đa phòng / đổi phòng điều phối xung đột và thay đổi cấu hình khoảng đệm chuyển giao.

---

## 4. Tiêu chí thành công đo lường được (Success Criteria) *(mandatory)*

### Measurable Outcomes

- **SC-001 (Tốc độ quan sát lịch phòng):** Lễ tân có thể mở Dòng thời gian phòng cho khoảng 14 ngày của khách sạn lên đến 100 phòng và nhận diện toàn bộ Booking nối tiếp, lịch bảo trì và đơn chờ gán phòng trong dưới **2 giây**.
- **SC-002 (Gán và Check-in đa phòng không lỗi):** 100% Booking nhiều phòng (`RoomsCount` từ 2 đến 10 phòng) có thể gán đủ số phòng vật lý, đổi riêng từng phòng mà không làm mất phòng còn lại và hoàn tất Check-in toàn bộ phòng trong dưới **1 phút**.
- **SC-003 (Chống trùng lịch & khoảng đệm tuyệt đối — Zero Double-Booking):** 0% trường hợp xảy ra hai phân bổ phòng đang hiệu lực chồng lấn thời gian hoặc vi phạm `TurnoverBufferMinutes` trên cùng một phòng, kể cả dưới kịch bản 2 nhân viên thao tác đồng thời.
- **SC-004 (Hỗ trợ nối tiếp cùng ngày 100%):** 100% kịch bản Booking nối tiếp chuẩn (Booking trước trả đúng giờ chuẩn và Booking sau nhận đúng giờ chuẩn có khoảng trống `>= TurnoverBufferMinutes`) được phép phân bổ thành công trên cùng một phòng và hiển thị rõ ràng trên Timeline.
- **SC-005 (Xử lý xung đột Booking kế tiếp nhanh chóng):** Khi kiểm tra khung giờ trả muộn/đổi giờ có xung đột với Booking kế tiếp, hệ thống chỉ rõ mã đơn xung đột và danh sách phòng trống cùng hạng ngay trong một lượt kiểm tra, giúp Lễ tân hoàn tất chuyển phòng cho Booking kế tiếp trong dưới **45 giây**.
- **SC-006 (Đồng bộ tức thời trên mọi luồng):** 100% thay đổi trạng thái Booking (gia hạn, đổi phòng, Check-in, Check-out, hủy đơn, No-Show) được phản ánh chính xác trên Timeline ngay sau khi thao tác hoàn tất mà không cần xử lý thủ công.
- **SC-007 (Chất lượng đa ngôn ngữ & toàn vẹn dữ liệu):** 100% màn hình và thông báo mới hiển thị đầy đủ hai ngôn ngữ Việt – Anh không thiếu khóa dịch, không có dữ liệu mẫu giả lập và toàn bộ quy tắc kiểm tra trùng lịch/đệm chuyển giao được phủ kiểm thử tự động đạt 100%.

---

## 5. Giả định & Phạm vi loại trừ (Assumptions & Out of Scope)

### 5.1. Giả định (Assumptions)

- Thời gian đệm chuyển giao mặc định của mỗi khách sạn là **60 phút** (`TurnoverBufferMinutes = 60`), phù hợp với khoảng trống 120 phút giữa giờ trả chuẩn (`12:00`) và giờ nhận chuẩn (`14:00`).
- Các mốc ngày/giờ trên Timeline luôn hiển thị và tính toán theo múi giờ của khách sạn (`Hotel.TimeZoneId`, mặc định `Asia/Ho_Chi_Minh`).
- Booking nhiều phòng trong phạm vi `RM-018` giả định tất cả các phòng trong cùng một Booking đều thuộc cùng một `RoomType` (đúng với mô hình `Booking.RoomTypeId` + `Booking.RoomsCount` hiện có).
- Trên Timeline phiên bản đầu tiên, thao tác gán/đổi phòng thực hiện qua nhấn chọn & hộp thoại có kiểm tra đầy đủ (click-to-assign / reassign modal), bảo đảm chính xác trên cả máy tính lẫn màn hình cảm ứng quầy lễ tân.

### 5.2. Phạm vi loại trừ (Out of Scope — Thuộc các hạng mục riêng trong Roadmap)

- **Chính sách, phụ thu và luồng duyệt Early Check-in**: thuộc **`RM-019`** (sử dụng trực tiếp nền tảng kiểm tra khung ngày-giờ + buffer từ `RM-018`).
- **Luồng thực thi, tính phí/phạt và phê duyệt Early Check-out & Late Check-out**: thuộc **`RM-020`** (`RM-018` chỉ cung cấp công cụ kiểm tra/cảnh báo xung đột khung giờ & điều phối chuyển phòng cho Booking kế tiếp làm nền tảng).
- **Đặt thêm phòng mới phát sinh trong thời gian khách đang lưu trú (`Add Room`)**: thuộc **`RM-021`**.
- **Kéo-thả (Drag-and-Drop) trực tiếp thanh Booking trên Timeline** và **tự động tối ưu xếp phòng bằng AI/thuật toán (Auto-Room-Tetris)**: để ngoài phạm vi MVP của `RM-018`, có thể bổ sung nâng cao ở vòng lặp sau nếu cần.

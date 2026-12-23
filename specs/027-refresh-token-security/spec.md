# Đặc Tả Chức Năng: Bảo Mật Token & Cơ Chế Refresh Token Quay Vòng (RM-027)

**Nhánh / Thư mục tính năng**: `027-refresh-token-security`  
**Ngày tạo**: 2026-12-09  
**Trạng thái**: Clarified  
**Nguồn yêu cầu**: `RM-027` trong `docs/roadmap.md` — Nâng cấp kiến trúc xác thực từ lưu Access Token dài hạn trong `localStorage` sang Access Token ngắn hạn lưu trong bộ nhớ RAM kết hợp Refresh Token quay vòng lưu trong `HttpOnly`, `Secure`, `SameSite` Cookie tại Backend, kèm cơ chế phát hiện tái sử dụng (_reuse detection_), thu hồi tức thì và HTTP Interceptor tự động làm mới phiên không gián đoạn tại Angular.

---

## Mục tiêu & Giá trị Nghiệp vụ

Hiện tại hệ thống phát hành JWT Access Token có thời hạn dài (2 giờ hoặc 15 ngày với _Remember Me_) và lưu trực tiếp trong `localStorage` trên trình duyệt. Nếu xảy ra lỗ hổng XSS hoặc mã độc phía client, kẻ tấn công có thể đánh cắp Access Token và sử dụng hợp lệ cho tới khi hết hạn mà Backend không có khả năng thu hồi tức thì.

**RM-027** giải quyết triệt để rủi ro này theo chuẩn bảo mật OWASP / OAuth 2.0 Best Practices cho SPA:

1. **Không lưu Access Token trong `localStorage` / `sessionStorage`**: Access Token ngắn hạn (mặc định **15 phút**) chỉ lưu trong bộ nhớ RAM của ứng dụng Angular.
2. **Refresh Token quay vòng (_Rotation_) trong `HttpOnly` Cookie**: JavaScript không thể đọc được Refresh Token; Backend chỉ lưu bản băm **SHA-256** (tuyệt đối không lưu plaintext) kèm định danh chuỗi phiên (`TokenFamilyId`).
3. **Phát hiện tái sử dụng (_Reuse Detection_)**: Nếu một Refresh Token đã quay vòng hoặc đã bị thu hồi lại được gửi lên để làm mới, hệ thống coi đó là dấu hiệu đánh cắp token và lập tức thu hồi **toàn bộ chuỗi phiên (`TokenFamilyId`)** đó.
4. **Thu hồi tức thì khi có sự kiện bảo mật**: Đăng xuất, đổi mật khẩu, đặt lại mật khẩu, hoặc bị Quản trị viên khóa / vô hiệu hóa tài khoản sẽ lập tức thu hồi Refresh Token tương ứng.
5. **Trải nghiệm liền mạch (_Silent Refresh_)**: Người dùng không bị gián đoạn thao tác khi Access Token hết hạn sau 15 phút và vẫn giữ nguyên trạng thái đăng nhập khi nhấn `F5` (tải lại trang) nhờ cơ chế bootstrap làm mới phiên bằng cookie `HttpOnly`.

---

## Kịch Bản Người Dùng & Kiểm Thử _(Bắt buộc)_

### User Story 1 — Cấp phát Access Token ngắn hạn & Refresh Token Cookie trên toàn bộ luồng Đăng nhập (Priority: P1)

Khi người dùng (Khách hàng, Lễ tân, Quản lý khách sạn, Admin Tenant hoặc Admin Hệ thống) đăng nhập thành công qua bất kỳ kênh nào (Email/Password, Google One Tap GIS, hoặc hoàn tất bước xác thực đầu vào), hệ thống cấp phát Access Token ngắn hạn (15 phút) trong JSON response và đồng thời gắn Refresh Token vào `HttpOnly`, `Secure` Cookie.

**Lý do ưu tiên**: Là nền tảng cốt lõi thay thế cơ chế token dài hạn cũ.

**Kiểm thử độc lập**: Gọi `POST /api/app/auth/login` hoặc `POST /api/app/auth/google-login`; kiểm tra JWT `exp` đúng bằng ~15 phút, phản hồi có header `Set-Cookie` chứa cờ `HttpOnly`, `Secure`, `SameSite`, và bản ghi tương ứng được lưu dưới dạng băm SHA-256 trong `AppUserRefreshTokens`.

**Kịch bản chấp nhận**:

1. **Given** người dùng đăng nhập hợp lệ với `RememberMe = false`, **When** Backend xác thực thành công, **Then** trả về Access Token có hạn 15 phút và gắn Refresh Token Cookie có thời hạn phiên tiêu chuẩn (mặc định 24 giờ, hoặc theo cấu hình phiên không nhớ đăng nhập).
2. **Given** người dùng đăng nhập hợp lệ với `RememberMe = true`, **When** Backend xác thực thành công, **Then** trả về Access Token có hạn 15 phút và gắn Refresh Token Cookie có thời hạn tối đa **15 ngày** (tuân thủ Hiến pháp Điều IX).
3. **Given** người dùng đã đăng nhập thành công trên Angular, **When** kiểm tra `localStorage` và `sessionStorage` của trình duyệt, **Then** không còn tồn tại khóa `access_token` hay `refresh_token`; Access Token chỉ nằm trong bộ nhớ RAM của `CustomAuthService`.
4. **Given** người dùng thuộc một Tenant (`TenantId != null`), **When** đăng nhập và sau đó làm mới token, **Then** Access Token mới vẫn giữ nguyên đầy đủ claims (`sub`, `tenantid`, `role`, `TenantAdmin`, `should_change_password`, `remember_me`).

---

### User Story 2 — Tự Động Làm Mới Phiên Không Gián Đoạn & Bảo Toàn Phiên Khi F5 (Priority: P1)

Khi Access Token trong RAM hết hạn sau 15 phút hoặc bị xóa do người dùng nhấn `F5` tải lại trang, ứng dụng Angular tự động gọi `POST /api/app/auth/refresh` (kèm cookie `HttpOnly`) để lấy Access Token mới và tiếp tục thực thi các yêu cầu API mà người dùng không hề thấy lỗi hay bị văng ra màn hình đăng nhập.

**Lý do ưu tiên**: Đảm bảo việc rút ngắn Access Token xuống 15 phút và bỏ `localStorage` không làm giảm trải nghiệm vận hành tại quầy Lễ tân hay trang Khách hàng.

**Kiểm thử độc lập**: Tải lại trang khi đã đăng nhập → kiểm tra tự động gọi `/refresh` thành công và giữ nguyên phiên; mô phỏng 3 API song song cùng nhận `401 Unauthorized` → kiểm tra chỉ có **1** yêu cầu `/refresh` duy nhất được gửi đi, sau đó cả 3 API ban đầu được phát lại thành công với Access Token mới.

**Kịch bản chấp nhận**:

1. **Given** người dùng đang ở trang `/frontdesk/reservations` và Access Token trong RAM vừa hết hạn, **When** trang đồng thời gửi 3 request API và cả 3 nhận `401 Unauthorized`, **Then** HTTP Interceptor chặn lỗi, chỉ gọi **duy nhất 1** request `POST /api/app/auth/refresh` (với `withCredentials: true`), xếp hàng 2 request còn lại chờ kết quả, sau đó gắn Access Token mới và phát lại cả 3 request thành công.
2. **Given** người dùng đã đăng nhập và nhấn `F5` (tải lại toàn bộ ứng dụng Angular), **When** `CustomAuthService.init()` khởi chạy, **Then** hệ thống gọi `POST /api/app/auth/refresh` một lần trong quá trình bootstrap để nạp lại Access Token mới vào RAM và khôi phục `ConfigStateService` / thông tin người dùng trước khi Route Guard đánh giá quyền truy cập.
3. **Given** người dùng là khách vãng lai (chưa từng đăng nhập hoặc Refresh Token Cookie đã hết hạn/bị thu hồi), **When** truy cập trang công khai (`/`, `/hotels`) và bootstrap gọi `/refresh` trả về `401`, **Then** hệ thống không báo lỗi toast, không vòng lặp vô hạn, và giữ người dùng ở trạng thái khách vãng lai bình thường; nếu đang ở trang yêu cầu đăng nhập (như `/frontdesk/*`, `/manager/*`, `/my-bookings`), hệ thống dọn phiên RAM và chuyển hướng sạch sang `/auth/login`.

---

### User Story 3 — Quay Vòng Refresh Token & Phát Hiện Tái Sử Dụng Chống Đánh Cắp (Priority: P1)

Mỗi lần Refresh Token được sử dụng để lấy Access Token mới, Backend tạo một Refresh Token hoàn toàn mới trong cùng chuỗi phiên (`TokenFamilyId`), đánh dấu token cũ đã được thay thế (`RevokedAt`, `ReplacedByTokenHash`) và ghi đè Cookie mới. Nếu token cũ đã bị tiêu thụ tiếp tục bị gửi lại, hệ thống nhận diện hành vi tái sử dụng bất thường và lập tức thu hồi toàn bộ chuỗi phiên đó.

**Lý do ưu tiên**: Là hàng rào bảo mật cốt lõi theo khuyến nghị OWASP / RFC 9700 cho SPA.

**Kiểm thử độc lập**: Dùng token `RT-1` gọi `/refresh` nhận `RT-2`; sau đó gửi lại `RT-1` lần nữa → Backend trả về `401 Unauthorized`, xóa Cookie, và tiếp theo gửi `RT-2` cũng bị từ chối `401 Unauthorized` vì toàn bộ chuỗi phiên đã bị thu hồi.

**Kịch bản chấp nhận**:

1. **Given** Refresh Token `RT-1` hợp lệ, chưa hết hạn, chưa bị thu hồi, **When** gọi `POST /api/app/auth/refresh`, **Then** Backend tạo `RT-2` (cùng `TokenFamilyId`), đánh dấu `RT-1` là đã thay thế (`RevokedReason = "Rotated"`, `ReplacedByTokenHash = Hash(RT-2)`), trả về Access Token mới và set Cookie chứa `RT-2`.
2. **Given** `RT-1` đã được quay vòng sang `RT-2`, **When** kẻ tấn công (hoặc client cũ) gửi lại `RT-1` tới `POST /api/app/auth/refresh`, **Then** Backend phát hiện `RT-1` đã bị thu hồi/thay thế, lập tức thu hồi **tất cả** các Refresh Token còn hiệu lực trong cùng `TokenFamilyId` (bao gồm cả `RT-2`) với lý do `"TokenReuseDetected"`, xóa Cookie khỏi phản hồi và trả về `401 Unauthorized`.
3. **Given** nhiều request đến gần như đồng thời (race condition trong khoảng trễ mạng rất ngắn), **When** xử lý quay vòng tại Backend, **Then** thao tác quay vòng và kiểm tra trạng thái token diễn ra trong ngữ cảnh nguyên tử (hoặc khóa đồng thời theo `TokenFamilyId`) để không gây trạng thái nhất quán sai lệch trong CSDL.

---

### User Story 4 — Thu Hồi Phiên Tức Thì Khi Đăng Xuất, Đổi Mật Khẩu Hoặc Khóa Tài Khoản (Priority: P2)

Người dùng hoặc Quản trị viên có thể vô hiệu hóa phiên đăng nhập ngay lập tức để ngăn không cho làm mới Access Token tiếp theo.

**Lý do ưu tiên**: Khép kín vòng đời phiên, đảm bảo hành động bảo mật có hiệu lực thực sự phía máy chủ chứ không chỉ xóa ở phía trình duyệt.

**Kiểm thử độc lập**: Đăng xuất → thử gọi lại `/refresh` bằng Cookie cũ bị từ chối `401`; đổi mật khẩu / Admin vô hiệu hóa tài khoản → toàn bộ Refresh Token của user bị đánh dấu thu hồi và không thể làm mới phiên.

**Kịch bản chấp nhận**:

1. **Given** người dùng đang đăng nhập và bấm **Đăng xuất**, **When** Angular gọi `POST /api/app/auth/logout` (với `withCredentials: true`), **Then** Backend thu hồi Refresh Token hiện tại trong CSDL (`RevokedReason = "UserLogout"`), gửi header xóa Cookie Refresh Token, và Angular dọn sạch Access Token trong RAM cùng trạng thái phiên rồi điều hướng về `/`.
2. **Given** người dùng thực hiện **Đổi mật khẩu** (`ChangePasswordAsync`) hoặc **Đặt lại mật khẩu** (`ResetPasswordAsync`), **When** mật khẩu mới được lưu thành công, **Then** Backend tự động thu hồi **toàn bộ** Refresh Token đang hoạt động của người dùng đó trên mọi thiết bị (`RevokedReason = "PasswordChanged"`).
3. **Given** Quản trị viên khóa hoặc vô hiệu hóa tài khoản (`IsActive = false` hoặc lockout do brute-force / quản trị), **When** phiên đó cố gắng gọi `POST /api/app/auth/refresh`, **Then** Backend kiểm tra lại trạng thái `IdentityUser.IsActive` và `LockoutEnd`, thu hồi toàn bộ chuỗi token của tài khoản bị khóa, xóa Cookie và trả về `401 Unauthorized`.

---

### User Story 5 — Kiểm Thử Tự Động Backend & Angular Cho Luồng Refresh Token (Priority: P2)

Bổ sung đầy đủ Unit Test & Integration Test cho toàn bộ cơ chế phát hành, quay vòng, phát hiện tái sử dụng, thu hồi Refresh Token ở Backend và Interceptor xếp hàng `401` / Bootstrap phiên ở Angular.

**Lý do ưu tiên**: Đảm bảo tính chính xác tuyệt đối của cơ chế bảo mật cốt lõi và ngăn hồi quy khi nâng cấp về sau.

**Kiểm thử độc lập**: Chạy `dotnet test` (Domain + EF Core Integration Tests) và `npm test` (Angular Vitest) đạt 100% PASS.

**Kịch bản chấp nhận**:

1. **Given** bộ kiểm thử Backend (`BookingHotel.Domain.Tests` & `BookingHotel.EntityFrameworkCore.Tests`), **When** chạy kiểm thử `RefreshTokenDomainService` & `AuthAppService`, **Then** kiểm chứng đầy đủ: cấp token hash SHA-256 (không lưu plaintext), quay vòng sinh token mới & vô hiệu hóa token cũ, reuse detection thu hồi cả family, từ chối token hết hạn, thu hồi khi logout / đổi mật khẩu / khóa tài khoản.
2. **Given** bộ kiểm thử Angular Vitest (`*.spec.ts`), **When** chạy kiểm thử `CustomAuthService` và `authHeaderInterceptor` / `refreshTokenInterceptor`, **Then** kiểm chứng: Access Token không ghi vào `localStorage`, nhiều request `401` đồng thời chỉ gọi 1 lần `/refresh` rồi replay thành công, và khi `/refresh` thất bại thì dọn phiên và điều hướng về `/auth/login` (không vòng lặp vô hạn).

---

### Các Trường Hợp Biên (_Edge Cases_)

1. **Vòng lặp vô hạn `401` trên chính endpoint `/auth/refresh` hoặc `/auth/login`**: HTTP Interceptor tuyệt đối không kích hoạt cơ chế tự động refresh đối với các URL thuộc `/api/app/auth/refresh`, `/api/app/auth/login`, `/api/app/auth/google-login`, `/api/app/auth/logout`.
2. **Môi trường phát triển Cross-Origin (`http://localhost:4200` ↔ `https://localhost:44386`)**: Cookie Refresh Token phải cấu hình `HttpOnly = true`, `Secure = true` và `SameSite` phù hợp (hỗ trợ cấu hình `SameSite=None` cho cross-site HTTPS dev/staging hoặc `SameSite=Lax`/`Strict` cho same-site production qua `appsettings.json`) kết hợp với CORS `.AllowCredentials()` đã cấu hình sẵn.
3. **Mở nhiều tab trình duyệt cùng lúc**: Khi Tab A làm mới token thành công, Cookie trình duyệt được cập nhật cho cả Tab B; nếu Tab B gửi request với Access Token cũ trong RAM và gặp `401`, Tab B gọi `/refresh` bằng Cookie mới nhất (do trình duyệt tự đính kèm) và nhận cặp token kế tiếp mà không kích hoạt nhầm _reuse detection_.
4. **Dọn dẹp token hết hạn trong CSDL**: Token đã hết hạn hoặc đã thu hồi quá thời gian lưu giữ kiểm toán (ví dụ > 30 ngày) có thể được dọn dẹp định kỳ hoặc truy vấn chỉ lọc trên index `(UserId, RevokedAt, ExpiresAt)` để không ảnh hưởng hiệu năng.
5. **Tài khoản bị xóa hoặc bị thay đổi vai trò (_Role_)**: Vì `RefreshAsync` nạp lại thông tin `IdentityUser` và vai trò hiện tại từ CSDL thông qua `JwtTokenGenerator`, mọi thay đổi quyền/role của nhân viên sẽ có hiệu lực ngay ở chu kỳ làm mới kế tiếp (tối đa 15 phút) thay vì phải chờ 15 ngày như trước.
6. **Xung đột với `OAuthStorage` mặc định của `@abp/ng.oauth`**: Cần cung cấp triển khai `OAuthStorage` lưu trong bộ nhớ RAM (In-Memory) hoặc đồng bộ sạch với `CustomAuthService` để các module cốt lõi của ABP không tự ghi lại `access_token` xuống `localStorage`.

---

## Yêu Cầu Chức Năng (_Functional Requirements_)

- **FR-001 (Access Token ngắn hạn)**: `JwtTokenGenerator` phải phát hành JWT Access Token có thời hạn ngắn (mặc định **15 phút**, đọc từ cấu hình `AuthServer:AccessTokenExpirationMinutes`), tách biệt hoàn toàn với thời hạn phiên dài hạn của Refresh Token.
- **FR-002 (Lưu trữ Refresh Token dạng băm SHA-256)**: Hệ thống phải lưu thực thể `UserRefreshToken` trong bảng `AppUserRefreshTokens` với khóa băm SHA-256 (`TokenHash`, duy nhất), `UserId`, `TenantId`, `TokenFamilyId`, `ExpiresAt`, `CreatedAt`, `RevokedAt`, `RevokedReason`, `ReplacedByTokenHash`, `IsRememberMe`, `CreatedByIp`, `UserAgent`. Tuyệt đối không lưu chuỗi Refresh Token dạng rõ (_plaintext_) trong CSDL hay log.
- **FR-003 (Phát hành Cookie bảo mật trên mọi luồng Đăng nhập)**: Toàn bộ các luồng đăng nhập trong `AuthAppService` (`LoginAsync`, `GoogleLoginAsync` và mọi luồng phát hành phiên khác) phải đồng thời tạo `UserRefreshToken` mới và gắn vào `HttpOnly`, `Secure` Cookie (tên mặc định `bh_refresh_token`, `Path = "/api/app/auth"`).
- **FR-004 (Endpoint Làm mới & Quay vòng `POST /api/app/auth/refresh`)**: Backend cung cấp endpoint cho phép client ẩn danh (`[AllowAnonymous]`) gửi kèm Refresh Token Cookie để:
  1. Xác thực băm token tồn tại trong CSDL.
  2. Kiểm tra điều kiện **Reuse Detection**: nếu token đã có `RevokedAt != null`, lập tức thu hồi toàn bộ token cùng `TokenFamilyId` (`RevokedReason = "TokenReuseDetected"`), xóa Cookie và trả về `401 Unauthorized`.
  3. Kiểm tra hạn sử dụng (`ExpiresAt <= UtcNow`) và trạng thái hợp lệ của `IdentityUser` (`IsActive`, không bị khóa, không bị xóa).
  4. Sinh Refresh Token mới cùng `TokenFamilyId` (bảo toàn mốc hết hạn tuyệt đối của phiên _sliding/absolute cap_ theo `IsRememberMe`), đánh dấu token cũ đã quay vòng, phát hành Access Token mới với đầy đủ Claims mới nhất của user, và cập nhật Cookie mới.
- **FR-005 (Endpoint Đăng xuất `POST /api/app/auth/logout`)**: Backend cung cấp endpoint đọc Refresh Token từ Cookie (nếu có), đánh dấu thu hồi token hiện tại (hoặc tùy chọn `revokeAllSessions = true` để đăng xuất mọi thiết bị), và gửi `Set-Cookie` xóa sạch Cookie Refresh Token ở trình duyệt.
- **FR-006 (Thu hồi tự động trên sự kiện bảo mật)**: Khi người dùng đổi mật khẩu (`ChangePasswordAsync`), đặt lại mật khẩu (`ResetPasswordAsync`), hoặc bị Quản trị viên vô hiệu hóa/khóa tài khoản (`IsActive = false` / lockout), Backend phải thu hồi toàn bộ Refresh Token đang còn hiệu lực của người dùng đó.
- **FR-007 (Loại bỏ `localStorage` cho Access Token trên Angular)**: `CustomAuthService` và `OAuthStorage` trên Angular chỉ lưu `access_token` và `expires_at` trong bộ nhớ RAM; xóa sạch mọi khóa `access_token` / `expires_at` cũ còn sót lại trong `localStorage` khi khởi chạy hoặc đăng xuất.
- **FR-008 (Bootstrap Phiên Khi Tải Lại Trang)**: Trong `CustomAuthService.init()`, ứng dụng thực hiện một lời gọi im lặng tới `POST /api/app/auth/refresh` (với `withCredentials: true`) để khôi phục Access Token vào RAM trước khi giải phóng `APP_INITIALIZER`, đồng thời không hiển thị thông báo lỗi nếu người dùng chưa đăng nhập (`401`).
- **FR-009 (HTTP Interceptor Xếp Hàng `401` & Phát Lại Request)**: Xây dựng/cập nhật Angular HTTP Interceptor để:
  - Tự động gắn `Authorization: Bearer <memory_token>` cho các request API.
  - Tự động gắn `withCredentials: true` cho các endpoint `/api/app/auth/*` (để trình duyệt gửi/nhận Cookie Refresh Token).
  - Khi bất kỳ API nghiệp vụ nào trả về `401 Unauthorized`, chỉ gọi **duy nhất 1** request `/refresh` tại một thời điểm (`BehaviorSubject` / shared Observable lock); các request `401` song song chờ token mới rồi tự động phát lại (_replay_) tối đa 1 lần.
  - Nếu `/refresh` thất bại, dọn sạch phiên trong RAM và điều hướng người dùng về `/auth/login` (trừ khi đang ở route công khai hoặc `/auth/*`).
- **FR-010 (Đa ngôn ngữ Song ngữ VI/EN)**: Mọi thông báo lỗi/trạng thái mới phát sinh (ví dụ phiên hết hạn, phát hiện truy cập bất thường) phải được định nghĩa đầy đủ trong `vi.json`, `en.json` và đồng bộ qua `npm run sync:i18n` vào `fallback-localizations.ts` (Zero Hardcoded Text).

---

## Thực Thể Cốt Lõi (_Key Entities_)

- **`UserRefreshToken`** (bảng `AppUserRefreshTokens`, kế thừa `Entity<Guid>`):
  - `UserId` (`Guid`, bắt buộc) — Định danh người dùng sở hữu phiên.
  - `TenantId` (`Guid?`) — Định danh Tenant của người dùng (null nếu thuộc Host) để khôi phục ngữ cảnh multi-tenant chính xác khi refresh.
  - `TokenFamilyId` (`Guid`, bắt buộc) — Định danh chuỗi phiên đăng nhập (dùng cho cơ chế _Reuse Detection_ thu hồi cả chuỗi).
  - `TokenHash` (`string`, tối đa 128 ký tự, Unique Index) — Mã băm SHA-256 (Base64/Hex) của Refresh Token.
  - `IsRememberMe` (`bool`) — Ghi nhận người dùng có chọn _Ghi nhớ đăng nhập_ hay không.
  - `CreatedAt` (`DateTime`, UTC) — Thời điểm phát hành token.
  - `ExpiresAt` (`DateTime`, UTC) — Thời điểm hết hạn của Refresh Token.
  - `RevokedAt` (`DateTime?`, UTC) — Thời điểm bị thu hồi/quay vòng (`null` = đang còn hiệu lực).
  - `RevokedReason` (`string?`, tối đa 128 ký tự) — Lý do thu hồi (`Rotated`, `UserLogout`, `LogoutAll`, `TokenReuseDetected`, `PasswordChanged`, `AccountLocked`).
  - `ReplacedByTokenHash` (`string?`, tối đa 128 ký tự) — Băm của token kế tiếp sau khi quay vòng.
  - `CreatedByIp` (`string?`, tối đa 64 ký tự) & `UserAgent` (`string?`, tối đa 512 ký tự) — Dấu vết kiểm toán phiên.

---

## Tiêu Chí Thành Công (_Success Criteria_)

- **SC-001 (Zero Token in Web Storage)**: 100% các phiên đăng nhập mới không ghi `access_token` hay `refresh_token` vào `localStorage` hoặc `sessionStorage`; Access Token có thời hạn sống đúng theo cấu hình ngắn hạn (mặc định 15 phút).
- **SC-002 (HttpOnly Cookie & Hash-Only Storage)**: 100% Refresh Token được truyền qua Cookie có đủ cờ `HttpOnly` + `Secure` (không đọc được từ `document.cookie`), và 100% bản ghi trong `AppUserRefreshTokens` chỉ lưu dạng băm SHA-256.
- **SC-003 (Rotation & Reuse Detection)**: 100% yêu cầu tái sử dụng Refresh Token đã quay vòng bị từ chối với `401 Unauthorized` và toàn bộ chuỗi `TokenFamilyId` bị thu hồi ngay lập tức trong CSDL.
- **SC-004 (Seamless Silent Refresh)**: Khi Access Token hết hạn hoặc nhấn `F5`, người dùng vẫn duy trì phiên làm việc liền mạch; tối đa chỉ **1** request `/refresh` được phát đi dù có nhiều API đồng thời nhận `401`.
- **SC-005 (Immediate Security Revocation)**: 100% Refresh Token bị vô hiệu hóa tức thì ngay sau khi gọi Logout, Đổi/Đặt lại mật khẩu hoặc khi tài khoản bị khóa/vô hiệu hóa.
- **SC-006 (Chất lượng & Kiểm thử Xanh 100%)**: Toàn bộ `BookingHotel.Domain.Tests`, `BookingHotel.EntityFrameworkCore.Tests` (gồm bộ test mới cho Refresh Token) và Angular Vitest (`*.spec.ts`) đạt **100% PASS**; Backend build và Angular `ngc --noEmit` đạt **0 Errors**.

---

## Clarifications (Đã chốt — 2026-12-09)

1. **Thời hạn Token mặc định**:
   - **Access Token**: **15 phút** (cấu hình qua `AuthServer:AccessTokenExpirationMinutes`, mặc định `15`).
   - **Refresh Token**: **24 giờ** khi `RememberMe = false` (`AuthServer:RefreshTokenExpirationHours = 24`) và **15 ngày** khi `RememberMe = true` (`AuthServer:RememberMeRefreshTokenExpirationDays = 15`), giữ mốc hết hạn tuyệt đối (*absolute expiration cap*) của `TokenFamilyId` tuân thủ Hiến pháp Điều IX.
2. **Chính sách Đa thiết bị & Phạm vi Đăng xuất**:
   - Cho phép đăng nhập song song trên nhiều thiết bị/trình duyệt; mỗi lần đăng nhập tạo một `TokenFamilyId` độc lập.
   - Bấm **Đăng xuất** (`POST /api/app/auth/logout`) mặc định chỉ thu hồi phiên hiện tại (`TokenFamilyId` tương ứng Cookie); vẫn hỗ trợ tham số tùy chọn `revokeAllSessions = true` ở API để mở rộng về sau.
   - **Đổi mật khẩu**, **Đặt lại mật khẩu** và **Khóa / Vô hiệu hóa tài khoản** bắt buộc thu hồi **toàn bộ** Refresh Token đang hoạt động trên mọi thiết bị của tài khoản đó.
3. **Cấu hình `SameSite` Cookie (Development vs Production)**:
   - Đọc từ `appsettings.json` (`AuthServer:RefreshTokenCookieSameSite`, `AuthServer:RefreshTokenCookieSecure`): mặc định **`SameSite=None` + `Secure=true`** ở môi trường Development (hỗ trợ trình duyệt gửi Cookie chéo origin từ `http://localhost:4200` tới `https://localhost:44386` qua CORS `AllowCredentials`), và **`SameSite=Lax` + `Secure=true`** ở môi trường Production.

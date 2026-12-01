# Kế Hoạch Triển Khai: Thông Tin Đặt Phòng, Kiểm Tra, Tạo Đơn & Xác Nhận Đặt Phòng Cho Khách Hàng (RM-014)

**Nhánh (Branch)**: `015-customer-booking-checkout` | **Ngày**: 2026-11-26 | **Đặc tả**: [spec.md](./spec.md)  
**Đầu vào**: Đặc tả tính năng tại `/specs/015-customer-booking-checkout/spec.md`

---

## Tóm Tắt

Triển khai Bước 5 đến Bước 8 của quy trình Đặt phòng Khách hàng (cùng chuyển tiếp chỉ đọc sang Bước 9 **My Bookings**) trên nền tảng **Booking Hotel**:
1. Trang **Thông tin đặt phòng** yêu cầu đăng nhập (`/booking`), tự động bảo toàn lựa chọn lưu trú qua bước đăng nhập, điền sẵn thông tin người đặt từ hồ sơ tài khoản, hỗ trợ đặt hộ và khai báo khách lưu trú theo từng phòng (`AppBookingRoomGuests` — Phòng 1 tự động lấy tên người đặt hoặc bắt buộc nhập khi đặt hộ; Phòng 2..N tùy chọn, tự mặc định nếu bỏ trống), cùng Yêu cầu đặc biệt có lưu ý không mặc nhiên đảm bảo.
2. Bước **Kiểm tra thông tin đặt phòng (Booking Review)** hiển thị đầy đủ tóm tắt đơn, chi tiết giá theo đêm từ Backend và bắt buộc xác nhận điều khoản & chính sách trước khi tạo đơn.
3. **Tạo đơn đặt phòng chuẩn xác tại Backend** (`CustomerBookingAppService.CreateAsync`) thực thi 6 bước kiểm tra phía máy chủ, khóa đồng thời theo `(HotelId, RoomTypeId)` chống đặt trùng phòng cuối, chống gửi trùng bằng `IdempotencyKey`, hỗ trợ đầy đủ `BookingPaymentPolicy` (`PayAtHotel` → `PendingConfirmation` + `Unpaid`; thanh toán trước → `PendingPayment` + `Unpaid`, riêng `PayDeposit` mặc định 30% tổng tiền làm tròn đến 1.000 VNĐ) và gửi email xác nhận không chặn giao dịch.
4. Trang **Xác nhận đặt phòng** (`/booking/confirmation/:id`) và **My Bookings** (`/my-bookings` danh sách + xem chi tiết chỉ đọc), đồng bộ tức thì sang phân hệ Lễ tân (RM-012) và Quản lý khách sạn (RM-008).

---

## Ngữ Cảnh Kỹ Thuật (Technical Context)

**Ngôn ngữ / Phiên bản**: C# / .NET 10.0 (Backend), TypeScript / Angular 19+ standalone components + Signals (Frontend)  
**Thư viện cốt lõi**: ABP Framework 10.7 (`Volo.Abp.*`), Entity Framework Core 10, `IEmailSender` (SMTP), `@abp/ng.core`, Bootstrap 5, FontAwesome / Bootstrap Icons  
**Lưu trữ**: SQL Server (CSDL `BookingHotel`) qua EF Core Code-First Migrations (mở rộng `AppBookings` + thêm bảng mới `AppBookingRoomGuests`)  
**Kiểm thử**: xUnit + Shouldly (`BookingHotel.Domain.Tests`, `BookingHotel.Application.Tests` với EF Core InMemory), Angular `ngc --noEmit`  
**Nền tảng đích**: Ứng dụng Web (Responsive trên Desktop & Mobile)  
**Loại dự án**: Ứng dụng web full-stack đa khách thuê (ABP .NET Backend + Angular SPA Frontend)  
**Mục tiêu hiệu năng**: API chuẩn bị checkout & tạo đơn dưới 500ms p95; toàn bộ thao tác đặt phòng của khách dưới 3 phút  
**Ràng buộc**: Không tin cậy dữ liệu giá từ trình duyệt; chống đặt trùng phòng cuối cùng nguyên tử; 100% song ngữ Việt–Anh (cấm fixed text); hệ màu Customer Portal (`#990000` đỏ sẫm & `#000000` đen); tên thương hiệu viết cách rời `Booking Hotel`; dấu sao bắt buộc `*` màu đỏ không in đậm  
**Quy mô / Phạm vi**: 1–10 phòng/đơn, 1–20 khách, tối đa 60 đêm lưu trú, tìm kiếm & đặt phòng xuyên Tenant cho khách hàng

---

## Kiểm Tra Tuân Thủ Hiến Pháp (Constitution Check)

*CỔNG KIỂM TRA: Đánh giá trước Phase 0 và kiểm tra lại sau Phase 1 design.*

| Nguyên tắc | Kết quả | Ghi chú |
| --- | --- | --- |
| I. Kiến trúc phân lớp DDD & ABP | PASS | Domain (`Booking`, `BookingRoomGuest`, `BookingEnums`, `CustomerBookingDomainService`) → Contracts (`ICustomerBookingAppService`, DTOs) → Application (`CustomerBookingAppService`) → EF Core (`BookingHotelDbContext` + migration) → HttpApi (`CustomerBookingController`) → Angular (`public/booking`). |
| II. Contract-First & Bảo mật mặc định | PASS | Toàn bộ endpoint gắn `[Authorize]`, DTO có đủ `[Required]`/`[StringLength]`/`[EmailAddress]`/`[Range]`, kiểm tra quyền sở hữu `b.GuestId == CurrentUser.GetId()`. |
| III. Quản lý CSDL qua EF Core Migrations | PASS | Một migration duy nhất `Add_Customer_Booking_Checkout_Fields_And_RoomGuests` áp dụng qua `DbMigrator`. |
| IV. Angular Strict TS & Thin UI | PASS | Service/model định kiểu mạnh, Reactive Forms + Signals; UI tuyệt đối không tự quyết định giá lưu DB hay trạng thái đơn. |
| V. Đa ngôn ngữ & Cấm Fixed Text | PASS | Toàn bộ nhãn, lưu ý, lỗi, trạng thái và email xác nhận khai báo đầy đủ trong cả `vi.json` và `en.json`. |
| VI. Backend-Authoritative | PASS | Giá, phòng trống, CTA/CTD, trạng thái thanh toán và trạng thái đơn tính toán & quyết định 100% tại Backend. |
| VII. Concept màu Khách hàng | PASS | Đỏ sẫm (`#990000`) & Đen (`#000000`) bên trong `CustomerLayoutComponent`. |
| VIII. Chuẩn tên thương hiệu (`Booking Hotel`) | PASS | Viết cách rời `Booking Hotel` trên toàn bộ UI xác nhận và email xác nhận. |
| IX. Bảo mật đăng nhập & Phiên | PASS | Tái sử dụng `AuthService` / `customerAuthGuard`; không điền sẵn thông tin đăng nhập. |
| X. Cấm dữ liệu ảo (Zero Mock Data) | PASS | 100% dữ liệu từ CSDL; dùng `bh-empty-state` chuẩn khi My Bookings rỗng. |
| XI. Quy chuẩn trường bắt buộc `*` | PASS | `<label class="form-label">{{ 'Key' | abpLocalization }} <span class="text-danger">*</span></label>` không in đậm. |

**Kết quả cổng kiểm tra**: ĐẠT TOÀN BỘ (0 vi phạm).

---

## Cấu Trúc Dự Án (Project Structure)

### Tài liệu đặc tả & thiết kế (tính năng này)

```text
BookingHotel/specs/015-customer-booking-checkout/
├── spec.md                              # Đặc tả tính năng + Phần Làm rõ yêu cầu
├── plan.md                              # Kế hoạch triển khai này
├── research.md                          # Kết quả nghiên cứu & quyết định kiến trúc (Phase 0)
├── data-model.md                        # Thiết kế thực thể, enum & migration (Phase 1)
├── quickstart.md                        # Hướng dẫn kiểm thử & xác minh end-to-end (Phase 1)
├── contracts/
│   └── customer-booking-api.md          # Hợp đồng REST API & định tuyến Angular (Phase 1)
└── checklists/
    └── requirements.md                  # Bảng kiểm chất lượng đặc tả (16/16 PASS)
```

### Mã nguồn (gốc dự án: `BookingHotel/`)

```text
src/
├── BookingHotel.Domain.Shared/
│   ├── Bookings/
│   │   └── BookingEnums.cs                          # Bổ sung PendingPayment, BookingPaymentPolicy
│   └── Localization/BookingHotel/
│       ├── vi.json                                  # Thêm các key CustomerBooking:*
│       └── en.json                                  # Thêm các key CustomerBooking:*
├── BookingHotel.Domain/
│   ├── Bookings/
│   │   ├── Booking.cs                               # Mở rộng RatePlan, RoomsCount, BookerCountry, PaymentPolicy, IdempotencyKey, PricingSnapshotJson, RoomGuests
│   │   ├── BookingRoomGuest.cs                      # Entity MỚI lưu khách lưu trú theo từng phòng
│   │   └── CustomerBookingDomainService.cs          # Domain Service MỚI (validation, sinh BookingCode, quy tắc trạng thái & thanh toán)
│   └── PublicHotels/
│       └── PublicHotelDiscoveryDomainService.cs     # Cập nhật tính phòng trống theo tổng RoomsCount & bao gồm PendingPayment
├── BookingHotel.Application.Contracts/
│   └── PublicBookings/
│       ├── ICustomerBookingAppService.cs            # Interface MỚI
│       └── Dtos/
│           └── CustomerBookingDtos.cs               # Các DTO MỚI (Prepare/Create/Detail/Summary)
├── BookingHotel.Application/
│   ├── PublicBookings/
│   │   ├── CustomerBookingAppService.cs             # AppService MỚI (6 bước tạo đơn, khóa đồng thời, gửi email, My Bookings)
│   │   └── BookingConfirmationEmailBuilder.cs       # Bộ dựng email xác nhận HTML song ngữ MỚI
│   └── PublicHotels/
│       └── PublicHotelAppService.cs                 # Bổ sung PendingPayment vào truy vấn booking đang giữ chỗ
├── BookingHotel.EntityFrameworkCore/
│   ├── EntityFrameworkCore/
│   │   └── BookingHotelDbContext.cs                 # Cấu hình cột mới cho Booking & bảng AppBookingRoomGuests
│   └── Migrations/
│       └── *_Add_Customer_Booking_Checkout_Fields_And_RoomGuests.cs
└── BookingHotel.HttpApi/
    └── Controllers/
        └── PublicBookings/
            └── CustomerBookingController.cs         # Controller MỚI (/api/app/customer-bookings)

test/
├── BookingHotel.Domain.Tests/
│   └── Bookings/
│       └── CustomerBookingDomainServiceTests.cs     # Unit test MỚI (validation, trạng thái, tồn kho nhiều phòng)
└── BookingHotel.Application.Tests/
    └── PublicBookings/
        └── CustomerBookingAppServiceTests.cs        # Integration test MỚI (PayAtHotel, PendingPayment, concurrency, idempotency, My Bookings)

angular/src/app/
├── auth/guards/
│   └── customer-auth.guard.ts                       # Route guard MỚI bảo toàn lựa chọn đặt phòng qua bước đăng nhập
├── layout/customer/
│   └── customer-layout.component.html               # Thêm liên kết "Đơn đặt phòng của tôi" vào menu tài khoản & menu mobile
├── public/
│   ├── hotels/hotel-detail/
│   │   └── hotel-detail.component.ts / .html        # Nối nút "Tiếp tục đặt phòng" từ Tóm tắt lựa chọn sang /booking
│   ├── models/
│   │   └── customer-booking.models.ts               # TypeScript models MỚI khớp với Backend DTO
│   ├── services/
│   │   ├── customer-booking.service.ts              # Service gọi API RestService MỚI
│   │   └── booking-checkout-session.service.ts      # Service lưu tạm lựa chọn đặt phòng qua sessionStorage
│   └── booking/
│       ├── booking-checkout/                        # MỚI: Bước 5 & 6 (Thông tin đặt phòng + Kiểm tra thông tin)
│       ├── booking-confirmation/                    # MỚI: Bước 8 (Trang Xác nhận đặt phòng)
│       └── my-bookings/                             # MỚI: Bước 9 (Danh sách My Bookings + Xem chi tiết chỉ đọc)
└── app.routes.ts                                    # Đăng ký các route /booking, /booking/confirmation/:id, /my-bookings
```

**Quyết định cấu trúc**: Tuân thủ đúng cấu trúc phân lớp DDD của ABP ở Backend và cấu trúc thư mục tính năng Angular (`angular/src/app/public/booking/`), đặt toàn bộ luồng đặt phòng khách hàng trong `CustomerLayoutComponent` và tái sử dụng trực tiếp `PublicHotelDiscoveryDomainService` & `RoomPricingDomainService`.

---

## Theo Dõi Độ Phức Tạp (Complexity Tracking)

Không có vi phạm Hiến pháp nào cần giải trình.

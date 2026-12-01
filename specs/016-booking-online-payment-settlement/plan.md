# Kế Hoạch Triển Khai Kỹ Thuật: Thanh Toán Đặt Phòng Trực Tuyến & Xác Nhận Thu Tiền Quầy Lễ Tân (RM-015)

**Nhánh**: `016-booking-online-payment-settlement` | **Ngày**: 2026-11-26 | **Đặc tả**: [spec.md](./spec.md)  
**Đầu vào**: Đặc tả tính năng từ `specs/016-booking-online-payment-settlement/spec.md` (đã chốt đầy đủ 3 quyết định làm rõ).

---

## Tóm Tắt Kiến Trúc

Mở rộng hệ thống **Booking Hotel** (ABP Framework .NET 10 + Angular 19 Standalone + SQL Server) với phân hệ **Thanh toán đặt phòng (`BookingHotel.Payments`)** và nâng cấp tác nghiệp **Quầy Lễ tân (`Frontdesk`)**:

1. **Backend — Phân hệ Thanh toán (`Payments`)**:
   - Tạo Aggregate Root `PaymentTransaction` (`AppPaymentTransactions`) lưu trọn vòng đời giao dịch (Online Gateway & Thu tiền thủ công tại quầy), hỗ trợ đa khách thuê (`IMultiTenant`) và chống xử lý trùng lặp (*Idempotent*).
   - Xây dựng `BookingPaymentDomainService` chịu trách nhiệm 100% logic nghiệp vụ phía máy chủ: tính số tiền cần thu từ `Booking.ExpectedPaymentAmount` / `TotalAmount`, kiểm tra quyền khởi tạo, áp dụng kết quả thanh toán (`PaymentStatus = Paid` / `PartiallyPaid`, tự động chuyển `PendingPayment -> Confirmed`), và hủy các giao dịch chờ khi đơn bị hủy.
   - Tích hợp **VNPay 2.1.0 Sandbox** ký HMAC-SHA512 hai chiều (`Return URL` + `IPN Webhook`), đồng thời tự động bật **Cổng thanh toán mô phỏng nội bộ (Simulated Online Checkout)** có ký HMAC-SHA512 phía Backend khi chưa điền `VnPay:TmnCode` / `VnPay:HashSecret` trong `appsettings.secrets.json`.
2. **Backend — Mở rộng Quầy Lễ tân (`Frontdesk`)**:
   - Thêm API `POST /api/app/frontdesk/reservations/{id}/mark-paid` cho phép Lễ tân ghi nhận thu tiền tại quầy (`Cash` / `BankTransfer` / `CardPos`) cho mọi đơn chưa thanh toán đủ (`PendingPayment`, `PendingConfirmation`, `Confirmed`, `CheckedIn`): tự tạo `PaymentTransaction`, cập nhật `PaymentStatus = Paid`, và tự động chuyển `PendingPayment -> Confirmed`.
   - Mở rộng `FrontdeskStayDomainService.ValidateCanCancel` & `FrontdeskReservationAppService.CancelAsync` cho phép Lễ tân hủy đơn `PendingPayment` (bắt buộc nhập lý do) kèm hủy các `PaymentTransaction` đang `Pending`.
   - Trả danh sách lịch sử `PaymentTransactions` trong DTO chi tiết đơn của cả Khách hàng (`CustomerBookingDetailDto`) và Lễ tân (`FrontdeskReservationDetailDto`).
3. **Frontend — Customer Portal & Frontdesk/Manager Portals**:
   - **Customer Portal**: Bổ sung nút **Thanh toán ngay** và khung lịch sử thanh toán trên `/booking/confirmation/:id` và `/my-bookings`; bổ sung màn hình **Cổng thanh toán mô phỏng** (`/booking/payment/simulated`) và trang **Kết quả thanh toán** (`/booking/payment/return`).
   - **Frontdesk Portal (`/frontdesk/reservations`)**: Bổ sung nhãn & bộ lọc **Chờ thanh toán** (`PendingPayment = 8`), nút & modal **Xác nhận đã thu tiền**, mở khóa nút **Hủy đơn** cho `PendingPayment`, và hiển thị lịch sử giao dịch trong Drawer.
   - **Manager Portal (`/manager/bookings`)**: Đồng bộ enum & nhãn hiển thị `PendingPayment = 8`.

---

## Ngữ Cảnh Kỹ Thuật

- **Ngôn ngữ / Nền tảng**: C# / .NET 10 (ABP Framework 10.x), TypeScript 5 / Angular 19 (Standalone Components, Signals, `OnPush`).
- **CSDL**: SQL Server (`BookingHotel` trên `localhost\SQLEXPRESS`), Entity Framework Core 10.
- **Bảo mật & Ký số**: `System.Security.Cryptography.HMACSHA512` (không cần cài thêm gói NuGet ngoài).
- **Cấu hình bí mật**: `appsettings.json` giữ giá trị rỗng mặc định cho `VnPay:TmnCode` / `VnPay:HashSecret`; thông tin thật (nếu dùng VNPay Sandbox thực) đặt trong `appsettings.secrets.json` (đã nằm trong `.gitignore`).
- **Kiểm thử**:
  - Backend: xUnit Domain Unit Tests (`BookingPaymentDomainServiceTests` + cập nhật `FrontdeskStayDomainServiceTests`).
  - Frontend: `.\node_modules\.bin\ngc -p tsconfig.app.json --noEmit` kiểm tra TypeScript & Angular templates.

---

## Kiểm Tra Tuân Thủ Hiến Pháp (Constitution Check)

| Nguyên tắc Hiến pháp | Đánh giá tuân thủ |
|---|---|
| **Phân tầng ABP DDD nghiêm ngặt** | **Đạt** — Entity & DomainService tại `Domain`, DTO/Interfaces tại `Application.Contracts`, AppService tại `Application`, EF Core Mapping tại `EntityFrameworkCore`, Controller tại `HttpApi`. |
| **Backend-Authoritative** | **Đạt** — Số tiền thanh toán, chữ ký HMAC-SHA512, kiểm tra khớp số tiền, chống trùng lặp và chuyển trạng thái `PaymentStatus`/`BookingStatus` đều nằm hoàn toàn ở Backend. |
| **Zero Fixed Text (Song ngữ VI/EN)** | **Đạt** — Mọi nhãn trạng thái (`Chờ thanh toán`), nút bấm, modal, thông báo lỗi/thành công đều khai báo đồng bộ trong `vi.json` và `en.json`. |
| **Zero Mock Data** | **Đạt** — Toàn bộ giao dịch lưu thực xuống bảng `AppPaymentTransactions` trong SQL Server; chế độ Simulated Gateway chỉ mô phỏng phản hồi cổng ngân hàng có ký HMAC thật và ghi giao dịch thật vào DB. |
| **Đa khách thuê & Phân quyền cơ sở** | **Đạt** — Customer chỉ thao tác trên đơn chính chủ (`GuestId`/`GuestEmail`), Lễ tân bị chặn chéo khách sạn qua `CheckFrontdeskHotelAccessAsync(hotelId)`. |
| **Hệ màu & Thương hiệu** | **Đạt** — Trang Customer (`/booking/payment/*`) dùng chủ đề `#990000` & `#000000`, tên thương hiệu `Booking Hotel` viết cách rời; Lễ tân dùng chuẩn Frontdesk hiện tại; dấu `*` bắt buộc màu đỏ không in đậm. |

---

## Cấu Trúc Dự Án & Các Tệp Tác Động

### Backend (`BookingHotel/src/`)
```text
BookingHotel.Domain.Shared/
├── Payments/
│   └── PaymentEnums.cs                          # [MỚI] PaymentChannel, PaymentMethod, PaymentTransactionStatus
└── Localization/BookingHotel/
    ├── vi.json                                  # [SỬA] Thêm key Frontdesk:BookingStatus_8, Payment:*, Frontdesk:MarkPaid*
    └── en.json                                  # [SỬA] Đồng bộ 100% key tiếng Anh

BookingHotel.Domain/
├── Payments/
│   ├── PaymentTransaction.cs                    # [MỚI] AggregateRoot lưu giao dịch thanh toán
│   └── BookingPaymentDomainService.cs           # [MỚI] Nghiệp vụ thanh toán, đối chiếu, chuyển trạng thái & idempotency
└── Bookings/
    └── FrontdeskStayDomainService.cs            # [SỬA] Mở rộng ValidateCanCancel hỗ trợ PendingPayment

BookingHotel.EntityFrameworkCore/
├── EntityFrameworkCore/
│   └── BookingHotelDbContext.cs                 # [SỬA] Thêm DbSet<PaymentTransaction> & cấu hình bảng AppPaymentTransactions
└── Migrations/
    └── *_Add_Booking_Payment_Transactions.cs    # [MỚI] EF Core Migration

BookingHotel.Application.Contracts/
├── Payments/
│   ├── BookingPaymentDtos.cs                    # [MỚI] DTO khởi tạo, verify return, simulated complete, lịch sử giao dịch
│   └── IBookingPaymentAppService.cs             # [MỚI] Interface dịch vụ thanh toán
├── PublicBookings/
│   └── CustomerBookingDtos.cs                   # [SỬA] Bổ sung PaymentTransactions vào CustomerBookingDetailDto
└── Frontdesk/
    ├── FrontdeskDtos.cs                         # [SỬA] Bổ sung MarkFrontdeskBookingPaidDto & PaymentTransactions vào DetailDto
    └── IFrontdeskReservationAppService.cs       # [SỬA] Thêm MarkPaidAsync

BookingHotel.Application/
├── Payments/
│   ├── VnPayOptions.cs                          # [MỚI] Cấu hình VNPay & Simulated Gateway
│   ├── VnPaySignatureHelper.cs                  # [MỚI] Ký & xác thực HMAC-SHA512
│   └── BookingPaymentAppService.cs              # [MỚI] Triển khai Initiate, VerifyReturn, IPN, SimulatedComplete, GetByBooking
├── PublicBookings/
│   └── CustomerBookingAppService.cs             # [SỬA] Nạp danh sách PaymentTransactions vào chi tiết đơn khách
├── Frontdesk/
│   └── FrontdeskReservationAppService.cs        # [SỬA] Thêm MarkPaidAsync, hủy pending tx khi CancelAsync, nạp PaymentTransactions
└── BookingHotelApplicationModule.cs             # [SỬA] Configure<VnPayOptions>

BookingHotel.HttpApi/
└── Controllers/
    ├── Payments/
    │   └── BookingPaymentController.cs          # [MỚI] /api/app/booking-payments/*
    └── Frontdesk/
        └── FrontdeskReservationController.cs    # [SỬA] Thêm POST {id}/mark-paid

BookingHotel.HttpApi.Host/
└── appsettings.json                             # [SỬA] Thêm section VnPay mặc định an toàn
```

### Frontend (`BookingHotel/angular/src/app/`)
```text
public/
├── models/
│   └── customer-booking.models.ts               # [SỬA] Thêm BookingPaymentTransactionDto & enum thanh toán
├── services/
│   └── booking-payment.service.ts               # [MỚI] Gọi API /api/app/booking-payments/*
└── booking/
    ├── booking-confirmation/                    # [SỬA] Thêm nút Thanh toán ngay & khung lịch sử giao dịch
    ├── my-bookings/                             # [SỬA] Thêm nút Thanh toán ngay & lịch sử giao dịch trong modal
    ├── simulated-payment-gateway/               # [MỚI] Cổng thanh toán mô phỏng nội bộ (/booking/payment/simulated)
    └── booking-payment-return/                  # [MỚI] Trang kết quả thanh toán (/booking/payment/return)

admin/
├── services/
│   ├── frontdesk/frontdesk.service.ts           # [SỬA] Thêm BookingStatus.PendingPayment = 8, markPaid(), PaymentTransactionDto
│   └── manager/manager-booking.service.ts       # [SỬA] Thêm BookingStatus.PendingPayment = 8
├── frontdesk/reservations/
│   └── frontdesk-reservations.component.*       # [SỬA] Bộ lọc & badge PendingPayment, modal Xác nhận đã thu tiền, nút Hủy, lịch sử GD
└── manager/bookings/
    ├── booking-list/booking-list.component.ts   # [SỬA] Hiển thị trạng thái PendingPayment
    └── booking-detail-modal/booking-detail-modal.component.ts # [SỬA] Badge PendingPayment

app.routes.ts                                    # [SỬA] Đăng ký route /booking/payment/simulated & /booking/payment/return
```

### Kiểm Thử (`BookingHotel/test/`)
```text
BookingHotel.Domain.Tests/
└── Bookings/
    ├── BookingPaymentDomainServiceTests.cs      # [MỚI] Unit tests cho nghiệp vụ thanh toán, idempotency, sai số tiền, thu tiền quầy
    └── FrontdeskStayDomainServiceTests.cs       # [SỬA] Bổ sung test hủy đơn PendingPayment
```

---

## Phụ Lục Tài Liệu Thiết Kế
- [research.md](./research.md) — Quyết định kỹ thuật về VNPay 2.1.0, chế độ Simulated Fallback, Idempotency và chống Race Condition.
- [data-model.md](./data-model.md) — Mô hình thực thể `PaymentTransaction`, enum và ma trận chuyển trạng thái `Booking`.
- [contracts/booking-payment-api.md](./contracts/booking-payment-api.md) — Hợp đồng REST API chi tiết cho Khách hàng, IPN Webhook và Quầy Lễ tân.
- [quickstart.md](./quickstart.md) — Hướng dẫn cấu hình & kiểm thử đầu-cuối (cả Simulated và VNPay Sandbox).

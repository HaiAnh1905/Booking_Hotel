# API & UI Contracts: Quản Lý Folio, Phụ Thu Dịch Vụ & Hóa Đơn Lễ Tân (RM-024)

**Feature**: `024-frontdesk-folio-billing`  
**Date**: 2026-12-08  

---

## 1. Manager Extra Services API (`/api/app/manager/extra-services`)

**Auth**: `[Authorize(BookingHotelPermissions.Hotels.Default)]` + `CheckHotelManagerAccessAsync(hotelId)`

- `GET /api/app/manager/extra-services?hotelId={id}&category={cat?}&isActive={bool?}&keyword={q?}` → `List<HotelExtraServiceDto>`
- `POST /api/app/manager/extra-services` (`CreateUpdateHotelExtraServiceDto`) → `HotelExtraServiceDto`
- `PUT /api/app/manager/extra-services/{id}` (`CreateUpdateHotelExtraServiceDto`) → `HotelExtraServiceDto`
- `POST /api/app/manager/extra-services/{id}/toggle-active?hotelId={hotelId}` → `HotelExtraServiceDto`

---

## 2. Frontdesk Folio API (`/api/app/frontdesk/folios`)

**Auth**: `[Authorize(BookingHotelPermissions.Folios.View)]` + `CheckFrontdeskHotelAccessAsync(hotelId)`

- `GET /api/app/frontdesk/folios` (`GetFrontdeskFoliosInput`: `hotelId`, `status?`, `onlyWithBalance?`, `keyword?`, `skipCount`, `maxResultCount`) → `PagedResultDto<FrontdeskFolioListItemDto>`
- `GET /api/app/frontdesk/folios/{id}?hotelId={hotelId}` → `FrontdeskFolioDetailDto` (gồm tóm tắt Booking, thông tin khách sạn để in hóa đơn, danh sách `LineItems`, danh sách `Payments`, `PaidTotal`, `BalanceDue`, `OverpaidAmount`, danh sách phiếu duyệt đang chờ của Folio)
- `GET /api/app/frontdesk/folios/by-booking/{bookingId}?hotelId={hotelId}` → `FrontdeskFolioDetailDto` (tự động `EnsureAndSyncFolio` nếu chưa có)
- `GET /api/app/frontdesk/folios/active-services?hotelId={hotelId}` → `List<HotelExtraServiceDto>` (chỉ dịch vụ `IsActive = true` của chi nhánh)
- `POST /api/app/frontdesk/folios/{id}/charges` (`[Authorize(BookingHotelPermissions.Folios.AddCharge)]`, `AddFolioServiceChargeDto`: `hotelId`, `extraServiceId`, `quantity [1..99]`, `serviceDate?`, `internalNotes?`) → `FrontdeskFolioDetailDto`
- `POST /api/app/frontdesk/folios/{id}/line-items/{lineItemId}/void` (`VoidFolioLineItemDto`: `hotelId`, `reason [Required]`) → `FolioActionResultDto` (nếu có quyền `Bookings.ApproveException` → thực thi `Void` ngay; nếu không → tạo `OperationalApprovalTicket (FolioLineItemVoid = 7)` gắn `FolioId` trả về `RequiresApproval = true`)
- `POST /api/app/frontdesk/folios/{id}/adjustments` (`RequestFolioAdjustmentDto`: `hotelId`, `amount [>0]`, `reason [Required]`) → `FolioActionResultDto` (tương tự: Manager áp dụng ngay, Lễ tân gửi phiếu `FolioAdjustment = 8` gắn `FolioId`)
- `POST /api/app/frontdesk/folios/{id}/settle` (`[Authorize(BookingHotelPermissions.Folios.Settle)]`, `SettleFolioPaymentDto`: `hotelId`, `method`, `amount?`, `referenceCode?`, `notes?`) → `FrontdeskFolioDetailDto`

---

## 3. Customer `/my-bookings` Extension

- Mở rộng `CustomerBookingDetailDto` thêm `List<CustomerBookingServiceChargeDto> ServiceCharges` (`DescriptionVi`, `DescriptionEn`, `Category`, `Quantity`, `UnitPrice`, `Amount`, `ServiceDate` — chỉ các dòng `ServiceCharge` có `!IsVoided`, **tuyệt đối không có** `InternalNotes` hay `CreatorId`).

---

## 4. Angular Routes

- `FRONTDESK_ROUTES`: Thay `{ path: 'folios', redirectTo: 'dashboard' }` bằng `FrontdeskFoliosComponent` + thêm mục menu **Folio & Hóa đơn** trên `ReceptionistLayoutComponent`.
- `MANAGER_ROUTES`: Thêm `{ path: 'services', loadComponent: ManagerExtraServicesComponent }` + thêm mục menu **Dịch vụ gia tăng** trên `HotelManagerLayoutComponent`.

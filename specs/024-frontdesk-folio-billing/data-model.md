# Data Model: Quản Lý Folio, Phụ Thu Dịch Vụ & Hóa Đơn Lễ Tân (RM-024)

**Feature**: `024-frontdesk-folio-billing`  
**Date**: 2026-12-08  
**Spec**: [spec.md](./spec.md)

---

## 1. Enums (`BookingHotel.Domain.Shared/Folios/FolioEnums.cs` & `Approvals/ApprovalEnums.cs`)

### 1.1. `ExtraServiceCategory`
| Name | Value | Localization Key |
| --- | --- | --- |
| `Minibar` | `1` | `::Folio:ServiceCategory:Minibar` |
| `Laundry` | `2` | `::Folio:ServiceCategory:Laundry` |
| `FoodAndBeverage` | `3` | `::Folio:ServiceCategory:FoodAndBeverage` |
| `AirportTransfer` | `4` | `::Folio:ServiceCategory:AirportTransfer` |
| `DamageFee` | `5` | `::Folio:ServiceCategory:DamageFee` |
| `Other` | `6` | `::Folio:ServiceCategory:Other` |

### 1.2. `FolioStatus`
| Name | Value | Localization Key |
| --- | --- | --- |
| `Open` | `1` | `::Folio:Status:Open` |
| `Settled` | `2` | `::Folio:Status:Settled` |
| `Void` | `3` | `::Folio:Status:Void` |

### 1.3. `FolioLineItemType`
| Name | Value | Mô tả |
| --- | --- | --- |
| `RoomCharge` | `1` | Tiền phòng gốc theo đặt phòng |
| `StayExtension` | `2` | Gia hạn lưu trú (`RM-017`) |
| `AddedRoom` | `3` | Đặt thêm phòng gộp đơn (`RM-021`) |
| `EarlyCheckInFee` | `4` | Phụ thu nhận phòng sớm (`RM-019`) |
| `LateCheckOutFee` | `5` | Phụ thu trả phòng muộn (`RM-020`) |
| `EarlyCheckOutPenalty` | `6` | Phí trả phòng sớm (`RM-020`) |
| `ServiceCharge` | `7` | Phụ thu dịch vụ gia tăng (`HotelExtraService`) |
| `ManualAdjustment` | `8` | Giảm trừ / Điều chỉnh đã duyệt (số âm) |

### 1.4. Mở rộng `ApprovalTicketType` (`Approvals/ApprovalEnums.cs`)
- `FolioLineItemVoid = 7` (Hủy dòng phụ thu Folio)
- `FolioAdjustment = 8` (Giảm trừ / Điều chỉnh Folio)

---

## 2. Entities (`BookingHotel.Domain/Folios/`)

### 2.1. `HotelExtraService` (`FullAuditedAggregateRoot<Guid>, IMultiTenant`)
| Field | C# Type | SQL Constraints | Mô tả |
| --- | --- | --- | --- |
| `Id` | `Guid` | PK | Định danh dịch vụ |
| `TenantId` | `Guid?` | NULL | Chuỗi khách sạn |
| `HotelId` | `Guid` | NOT NULL | Cơ sở khách sạn |
| `NameVi` | `string` | `NVARCHAR(160)` NOT NULL | Tên Tiếng Việt |
| `NameEn` | `string` | `NVARCHAR(160)` NOT NULL | Tên Tiếng Anh |
| `Category` | `ExtraServiceCategory` | INT NOT NULL | Nhóm dịch vụ (`1..6`) |
| `UnitVi` | `string` | `NVARCHAR(40)` NOT NULL | Đơn vị tính VI (Chai, Kg, Lượt...) |
| `UnitEn` | `string` | `NVARCHAR(40)` NOT NULL | Đơn vị tính EN (Bottle, Kg, Trip...) |
| `UnitPrice` | `decimal` | `DECIMAL(18,2)` NOT NULL (`>= 0`) | Đơn giá niêm yết cố định (VNĐ) |
| `Description` | `string?` | `NVARCHAR(500)` NULL | Mô tả ngắn |
| `IsActive` | `bool` | BIT NOT NULL (default `true`) | Trạng thái mở bán |

- Table: `AppHotelExtraServices`
- Index: `IX_AppHotelExtraServices_Tenant_Hotel_Active` on `(TenantId, HotelId, IsActive, Category)`

### 2.2. `Folio` (`FullAuditedAggregateRoot<Guid>, IMultiTenant`)
| Field | C# Type | SQL Constraints | Mô tả |
| --- | --- | --- | --- |
| `Id` | `Guid` | PK | Định danh Folio |
| `TenantId` | `Guid?` | NULL | Chuỗi khách sạn |
| `HotelId` | `Guid` | NOT NULL | Cơ sở khách sạn |
| `BookingId` | `Guid` | NOT NULL | Đơn đặt phòng (1–1) |
| `FolioNumber` | `string` | `NVARCHAR(64)` NOT NULL | Mã hóa đơn (`FL-YYYYMMDD-XXXXXX`) |
| `Status` | `FolioStatus` | INT NOT NULL (default `Open`) | Trạng thái (`Open`, `Settled`, `Void`) |
| `RoomChargesTotal` | `decimal` | `DECIMAL(18,2)` NOT NULL | Tổng tiền phòng + gia hạn + thêm phòng |
| `ServiceChargesTotal` | `decimal` | `DECIMAL(18,2)` NOT NULL | Tổng phụ thu dịch vụ chưa `Void` |
| `FeeChargesTotal` | `decimal` | `DECIMAL(18,2)` NOT NULL | Tổng phụ thu sớm/muộn/phạt trả sớm |
| `AdjustmentTotal` | `decimal` | `DECIMAL(18,2)` NOT NULL | Tổng giảm trừ (`>= 0`, số tiền được trừ) |
| `GrandTotal` | `decimal` | `DECIMAL(18,2)` NOT NULL | `Max(0, Room + Service + Fee - Adjustment)` |
| `SettledAt` | `DateTime?` | DATETIME2 NULL | Thời điểm chốt quyết toán |

- Table: `AppFolios`
- Indexes:
  - `UX_AppFolios_BookingId`: UNIQUE `(BookingId)` với filter `[IsDeleted] = 0`
  - `IX_AppFolios_Tenant_Hotel_Status`: `(TenantId, HotelId, Status, CreationTime DESC)`
  - `IX_AppFolios_FolioNumber`: `(FolioNumber)`

### 2.3. `FolioLineItem` (`CreationAuditedEntity<Guid>, IMultiTenant` — Bất biến, KHÔNG Soft Delete)
| Field | C# Type | SQL Constraints | Mô tả |
| --- | --- | --- | --- |
| `Id` | `Guid` | PK | Định danh dòng |
| `TenantId` | `Guid?` | NULL | Chuỗi khách sạn |
| `HotelId` | `Guid` | NOT NULL | Cơ sở khách sạn |
| `FolioId` | `Guid` | NOT NULL (FK → `AppFolios`) | Folio sở hữu |
| `ItemType` | `FolioLineItemType` | INT NOT NULL | Loại dòng (`1..8`) |
| `ExtraServiceId` | `Guid?` | NULL | Dịch vụ nguồn (nếu `ServiceCharge`) |
| `SourceReferenceId` | `Guid?` | NULL | ID nguồn chống trùng khi Auto-Sync (`ExtensionId`, `AdditionId`, `BookingId`) |
| `DescriptionVi` | `string` | `NVARCHAR(256)` NOT NULL | Mô tả snapshot VI |
| `DescriptionEn` | `string` | `NVARCHAR(256)` NOT NULL | Mô tả snapshot EN |
| `Quantity` | `int` | INT NOT NULL (`>= 1`) | Số lượng |
| `UnitPrice` | `decimal` | `DECIMAL(18,2)` NOT NULL | Đơn giá snapshot (VNĐ) |
| `Amount` | `decimal` | `DECIMAL(18,2)` NOT NULL | Thành tiền (dương cho phí/dịch vụ, âm cho giảm trừ) |
| `ServiceDate` | `DateTime` | DATETIME2 NOT NULL | Ngày phát sinh |
| `InternalNotes` | `string?` | `NVARCHAR(500)` NULL | Ghi chú nội bộ Lễ tân (**ẩn khỏi khách & bản in**) |
| `IsVoided` | `bool` | BIT NOT NULL (default `false`) | Cờ hủy dòng |
| `VoidReason` | `string?` | `NVARCHAR(500)` NULL | Lý do hủy dòng |
| `VoidedAt` | `DateTime?` | DATETIME2 NULL | Thời điểm hủy |
| `VoidedByUserId` | `Guid?` | NULL | Người duyệt hủy |
| `ApprovalTicketId` | `Guid?` | NULL | Liên kết `OperationalApprovalTicket.Id` |

- Table: `AppFolioLineItems`
- Indexes:
  - `IX_AppFolioLineItems_Folio_Created`: `(FolioId, IsVoided, CreationTime)`
  - `IX_AppFolioLineItems_Hotel_ServiceDate`: `(TenantId, HotelId, ItemType, IsVoided, ServiceDate)` (tối ưu cho `ManagerReportAppService` tính doanh thu dịch vụ thật!)

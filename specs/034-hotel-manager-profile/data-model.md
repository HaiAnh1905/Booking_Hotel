# Mô Hình Dữ Liệu: Trang Hồ Sơ Cá Nhân Hotel Manager (RM-034)

**Feature:** `034-hotel-manager-profile`  
**Database Migrations:** **0 (Tái sử dụng 100% schema & ExtraProperties hiện có)**

| Nguồn dữ liệu | Trường sử dụng | Quyền chỉnh sửa |
| --- | --- | --- |
| `IdentityUser` | `Id`, `UserName`, `Email`, `CreationTime`, `IsActive` | **Chỉ đọc** (`Q1`: Email chỉ Tenant Admin đổi) |
| `IdentityUser` | `Name` (`FirstName`), `Surname` (`LastName`), `PhoneNumber` | **Cho phép sửa** (`Q1`: SĐT sửa trực tiếp, không OTP) |
| `IdentityUser.ExtraProperties` | `AvatarUrl`, `DateOfBirth` (`yyyy-MM-dd`), `Gender`, `Address` | **Cho phép sửa** (tái sử dụng từ `RM-032`) |
| `IdentityUser.ExtraProperties` | `LastPasswordChangedAtUtc` | Hệ thống ghi tham khảo (`Q2`: không khóa 30 ngày) |
| `IdentityUserRole` / `IdentityRole` | Danh sách vai trò (`HotelManager`, `Receptionist`...) | **Chỉ đọc** |
| `UserHotelAssignment` + `Hotel` | Danh sách cơ sở phụ trách (`HotelId`, `Name`, `Code`, `City`, `Address`, `IsActive`) | **Chỉ đọc** (chỉ cho chuyển ngữ cảnh `PropertyContextService`) |
| `OperationalApprovalTicket` | `ReviewedByManagerId == CurrentUser.Id`, `Status` ∈ `{Approved, Rejected}` | **Chỉ đọc** (KPI) |
| `RoomClosure` | `CreatorId == CurrentUser.Id \|\| RecoveryConfirmedBy == CurrentUser.Id` | **Chỉ đọc** (KPI) |
| `UserRefreshToken` (`RM-027`) | `TokenFamilyId`, `UserAgent`, `CreatedByIp`, `CreatedAt`, `ExpiresAt`, `RevokedAt` | Xem / Thu hồi phiên / Logout All |

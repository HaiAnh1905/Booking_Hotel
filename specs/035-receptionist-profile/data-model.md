# Mô Hình Dữ Liệu: Trang Hồ Sơ Cá Nhân Receptionist (RM-035)

**Feature:** `035-receptionist-profile`  
**Database Migrations:** **0 (Tái sử dụng 100% schema & ExtraProperties hiện có)**

| Nguồn dữ liệu | Trường sử dụng | Quyền chỉnh sửa |
| --- | --- | --- |
| `IdentityUser` | `Id`, `UserName`, `Email`, `CreationTime`, `IsActive` | **Chỉ đọc** (`Q1`: Email chỉ Tenant Admin đổi) |
| `IdentityUser` | `Name` (`FirstName`), `Surname` (`LastName`), `PhoneNumber` | **Cho phép sửa** (`Q1`: SĐT sửa trực tiếp, không OTP) |
| `IdentityUser.ExtraProperties` | `AvatarUrl`, `DateOfBirth` (`yyyy-MM-dd`), `Gender`, `Address` | **Cho phép sửa** (tái sử dụng từ `RM-032`) |
| `IdentityUser.ExtraProperties` | `LastProfileUpdatedAtUtc`, `LastPasswordChangedAtUtc` | Hệ thống ghi tham khảo (`Q2`: không khóa 30 ngày) |
| `IdentityUserRole` / `IdentityRole` | Danh sách vai trò (`Receptionist`, `HotelManager`...) | **Chỉ đọc** |
| `UserHotelAssignment` + `Hotel` | **1 cơ sở quầy trực cố định** (`IsActive == true`, ưu tiên `IsPrimary DESC, AssignedDate DESC`: `HotelId`, `Name`, `Code`, `City`, `Address`, `IsOperating = Status == HotelStatus.Operating`) | **Chỉ đọc** (không có chuyển cơ sở) |
| `StayOperationAuditLog` | `ActorUserId == CurrentUser.GetId()` | **Chỉ đọc** (KPI `HandledStayOperationsCount`) |
| `OperationalApprovalTicket` | `RequestedByStaffId == CurrentUser.GetId()` | **Chỉ đọc** (KPI `SubmittedApprovalsCount`) |
| `PaymentTransaction` | `ProcessedByUserId == CurrentUser.GetId()` | **Chỉ đọc** (KPI `RecordedPaymentsCount`) |
| `UserRefreshToken` (`RM-027`) | `TokenFamilyId`, `UserAgent`, `CreatedByIp`, `CreatedAt`, `ExpiresAt`, `RevokedAt` | Xem / Thu hồi phiên / Logout All |

using System;

namespace BookingHotel.Realtime;

public static class RealtimeGroupNames
{
    public const string Host = "host";

    public static string Tenant(Guid tenantId) => $"tenant:{tenantId:D}";

    public static string RoleInTenant(string role, Guid tenantId) =>
        $"role:{NormalizeRole(role)}:tenant:{tenantId:D}";

    public static string Hotel(Guid hotelId) => $"hotel:{hotelId:D}";

    public static string PublicHotel(Guid hotelId) => $"public-hotel:{hotelId:D}";

    public static string RoleInHotel(string role, Guid hotelId) =>
        $"role:{NormalizeRole(role)}:hotel:{hotelId:D}";

    public static string User(Guid userId) => $"user:{userId:D}";

    private static string NormalizeRole(string role) =>
        string.IsNullOrWhiteSpace(role) ? "unknown" : role.Trim().ToLowerInvariant();
}

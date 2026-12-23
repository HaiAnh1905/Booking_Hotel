using System;
using System.IO;

namespace BookingHotel.Profile;

public static class CustomerGenderValues
{
    public const string Male = "Male";
    public const string Female = "Female";
    public const string Other = "Other";
    public const string PreferNotToSay = "PreferNotToSay";

    public static readonly string[] All =
    {
        Male,
        Female,
        Other,
        PreferNotToSay
    };
}

public static class CustomerAvatarConsts
{
    public const string AvatarApiPrefix = "/api/app/customer/profile/avatar/";

    public static string GetAvatarsDirectoryPath()
    {
        return Path.Combine(AppContext.BaseDirectory, "App_Data", "avatars");
    }
}

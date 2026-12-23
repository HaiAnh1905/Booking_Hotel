namespace BookingHotel.Identity;

public static class BookingHotelIdentityConsts
{
    public const string FailedAttemptsInCurrentCycleProperty = "FailedAttemptsInCurrentCycle";
    public const string TotalFailedAttemptsProperty = "TotalFailedAttempts";
    public const string CurrentLockoutMinutesProperty = "CurrentLockoutMinutes";
    public const string DeactivatedReasonProperty = "DeactivatedReason";
    public const string GoogleIdProperty = "GoogleId";
    public const string GoogleEmailProperty = "GoogleEmail";
    public const string ShouldChangePasswordOnNextLoginProperty = "ShouldChangePasswordOnNextLogin";

    public const string AvatarUrlProperty = "AvatarUrl";
    public const string DateOfBirthProperty = "DateOfBirth";
    public const string GenderProperty = "Gender";
    public const string NationalityProperty = "Nationality";
    public const string AddressProperty = "Address";
    public const string LastProfileUpdatedAtUtcProperty = "LastProfileUpdatedAtUtc";
    public const string LastPasswordChangedAtUtcProperty = "LastPasswordChangedAtUtc";

    public const string DeactivatedReasonBruteForce = "BruteForceLimitExceeded";
}


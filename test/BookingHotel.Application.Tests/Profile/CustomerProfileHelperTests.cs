using BookingHotel.Profile;
using Shouldly;
using Xunit;

namespace BookingHotel.Profile;

public class CustomerProfileHelperTests
{
    [Theory]
    [InlineData("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/120.0.0.0 Safari/537.36", "Google Chrome • Windows")]
    [InlineData("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/120.0.0.0 Safari/537.36 Edg/120.0.0.0", "Microsoft Edge • Windows")]
    [InlineData("Mozilla/5.0 (iPhone; CPU iPhone OS 17_0 like Mac OS X) AppleWebKit/605.1.15 Version/17.0 Mobile/15E148 Safari/604.1", "Safari • iPhone")]
    [InlineData("Mozilla/5.0 (Linux; Android 14) AppleWebKit/537.36 Chrome/120.0.0.0 Mobile Safari/537.36", "Google Chrome • Android")]
    [InlineData(null, "Thiết bị không xác định")]
    public void UserAgentParser_Should_Format_Friendly_Device_Name(string? ua, string expected)
    {
        UserAgentParser.ToFriendlyDeviceName(ua).ShouldBe(expected);
    }

    [Fact]
    public void MaskHelpers_Should_Mask_Email_And_Phone_Safely()
    {
        FallbackPhoneOtpSender.MaskEmail("customer@bookinghotel.vn").ShouldBe("cu***@bookinghotel.vn");
        FallbackPhoneOtpSender.MaskPhone("0901234567").ShouldBe("******4567");
    }

    [Fact]
    public void CustomerGenderValues_Should_Contain_All_Four_Standard_Values()
    {
        CustomerGenderValues.All.Length.ShouldBe(4);
        CustomerGenderValues.All.ShouldContain(CustomerGenderValues.Male);
        CustomerGenderValues.All.ShouldContain(CustomerGenderValues.Female);
        CustomerGenderValues.All.ShouldContain(CustomerGenderValues.Other);
        CustomerGenderValues.All.ShouldContain(CustomerGenderValues.PreferNotToSay);
    }
}

using BookingHotel.Rooms;
using Shouldly;
using Volo.Abp;
using Xunit;

namespace BookingHotel.Rooms;

public class RatePlanMappingDomainServiceTests
{
    private readonly RoomPricingDomainService _service = new();

    [Fact]
    public void ResolveBranchBasePrice_Should_Compute_Auto_And_Custom_Prices_Consistently()
    {
        // Auto -15% on 1,000,000 => 850,000
        _service.ResolveBranchBasePrice(1_000_000m, -15m, null).ShouldBe(850_000m);

        // Auto +10% on 1,250,000 => 1,375,000
        _service.ResolveBranchBasePrice(1_250_000m, 10m, null).ShouldBe(1_375_000m);

        // Custom override takes precedence
        _service.ResolveBranchBasePrice(1_000_000m, -15m, 920_000m).ShouldBe(920_000m);
    }

    [Fact]
    public void ValidateStayLengthConstraints_Should_Reject_Invalid_Ranges()
    {
        Should.NotThrow(() => _service.ValidateStayLengthConstraints(null, null));
        Should.NotThrow(() => _service.ValidateStayLengthConstraints(2, 7));
        Should.NotThrow(() => _service.ValidateStayLengthConstraints(3, 3));

        Should.Throw<BusinessException>(() => _service.ValidateStayLengthConstraints(0, 5))
            .Code.ShouldBe("BookingHotel:InvalidStayLengthConstraint");
        Should.Throw<BusinessException>(() => _service.ValidateStayLengthConstraints(4, 2))
            .Code.ShouldBe("BookingHotel:InvalidStayLengthConstraint");
        Should.Throw<BusinessException>(() => _service.ValidateStayLengthConstraints(1, 400))
            .Code.ShouldBe("BookingHotel:InvalidStayLengthConstraint");
    }

    [Fact]
    public void IsStayLengthSatisfied_Should_Evaluate_Min_And_Max_Nights()
    {
        _service.IsStayLengthSatisfied(1, null, null).ShouldBeTrue();
        _service.IsStayLengthSatisfied(1, 2, null).ShouldBeFalse();
        _service.IsStayLengthSatisfied(2, 2, 5).ShouldBeTrue();
        _service.IsStayLengthSatisfied(5, 2, 5).ShouldBeTrue();
        _service.IsStayLengthSatisfied(6, 2, 5).ShouldBeFalse();
        _service.IsStayLengthSatisfied(0, null, null).ShouldBeFalse();
    }
}

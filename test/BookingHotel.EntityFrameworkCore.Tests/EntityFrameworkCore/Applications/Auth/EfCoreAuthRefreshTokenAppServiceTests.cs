using BookingHotel.Auth;
using Xunit;

namespace BookingHotel.EntityFrameworkCore.Applications.Auth;

[Collection(BookingHotelTestConsts.CollectionDefinitionName)]
public class EfCoreAuthRefreshTokenAppServiceTests
    : AuthRefreshTokenAppServiceTests<BookingHotelEntityFrameworkCoreTestModule>
{
}

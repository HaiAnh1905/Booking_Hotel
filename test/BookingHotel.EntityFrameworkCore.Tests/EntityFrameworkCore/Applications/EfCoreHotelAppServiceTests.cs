using BookingHotel.Hotels;
using Xunit;

namespace BookingHotel.EntityFrameworkCore.Applications;

[Collection(BookingHotelTestConsts.CollectionDefinitionName)]
public class EfCoreHotelAppServiceTests : HotelAppServiceTests<BookingHotelEntityFrameworkCoreTestModule>
{
}

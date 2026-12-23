using BookingHotel.Manager;
using Xunit;

namespace BookingHotel.EntityFrameworkCore.Applications;

[Collection(BookingHotelTestConsts.CollectionDefinitionName)]
public class EfCoreManagerBookingAppServiceTests : ManagerBookingAppServiceTests<BookingHotelEntityFrameworkCoreTestModule>
{
}

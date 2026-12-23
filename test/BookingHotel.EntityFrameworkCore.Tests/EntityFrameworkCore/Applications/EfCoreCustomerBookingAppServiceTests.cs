using BookingHotel.PublicBookings;
using Xunit;

namespace BookingHotel.EntityFrameworkCore.Applications;

[Collection(BookingHotelTestConsts.CollectionDefinitionName)]
public class EfCoreCustomerBookingAppServiceTests : CustomerBookingAppServiceTests<BookingHotelEntityFrameworkCoreTestModule>
{
}

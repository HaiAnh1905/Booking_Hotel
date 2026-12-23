using BookingHotel.Payments;
using Xunit;

namespace BookingHotel.EntityFrameworkCore.Applications;

[Collection(BookingHotelTestConsts.CollectionDefinitionName)]
public class EfCoreBookingPaymentAppServiceTests : BookingPaymentAppServiceTests<BookingHotelEntityFrameworkCoreTestModule>
{
}

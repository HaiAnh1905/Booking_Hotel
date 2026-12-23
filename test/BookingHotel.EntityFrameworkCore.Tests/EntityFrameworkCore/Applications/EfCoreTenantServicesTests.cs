using BookingHotel.Tenant;
using Xunit;

namespace BookingHotel.EntityFrameworkCore.Applications;

[Collection(BookingHotelTestConsts.CollectionDefinitionName)]
public class EfCoreTenantServicesTests : TenantServicesTests<BookingHotelEntityFrameworkCoreTestModule>
{
}

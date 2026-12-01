using Volo.Abp.PermissionManagement;
using Volo.Abp.SettingManagement;
using Volo.Abp.Account;
using Volo.Abp.Identity;
using Volo.Abp.Mapperly;
using Volo.Abp.FeatureManagement;
using Volo.Abp.Modularity;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp.TenantManagement;
using BookingHotel.Common.Cloudinary;
using BookingHotel.Payments;

namespace BookingHotel;

[DependsOn(
    typeof(BookingHotelDomainModule),
    typeof(BookingHotelApplicationContractsModule),
    typeof(AbpPermissionManagementApplicationModule),
    typeof(AbpFeatureManagementApplicationModule),
    typeof(AbpIdentityApplicationModule),
    typeof(AbpAccountApplicationModule),
    typeof(AbpTenantManagementApplicationModule),
    typeof(AbpSettingManagementApplicationModule)
    )]
public class BookingHotelApplicationModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        var configuration = context.Services.GetConfiguration();
        Configure<CloudinaryOptions>(configuration.GetSection(CloudinaryOptions.SectionName));
        Configure<VnPayOptions>(configuration.GetSection(VnPayOptions.SectionName));
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BookingHotel.Bookings;
using BookingHotel.Identity;
using BookingHotel.Promotions;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Data;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Users;

namespace BookingHotel.PublicPromotions;

[RemoteService(IsEnabled = false)]
public class CustomerPlatformPromotionAppService : BookingHotelAppService, ICustomerPlatformPromotionAppService
{
    private readonly IRepository<PlatformPromotion, Guid> _platformPromotionRepository;
    private readonly IRepository<CustomerClaimedPromotion, Guid> _claimedPromotionRepository;
    private readonly IRepository<Booking, Guid> _bookingRepository;
    private readonly PromotionDomainService _promotionDomainService;

    public CustomerPlatformPromotionAppService(
        IRepository<PlatformPromotion, Guid> platformPromotionRepository,
        IRepository<CustomerClaimedPromotion, Guid> claimedPromotionRepository,
        IRepository<Booking, Guid> bookingRepository,
        PromotionDomainService promotionDomainService)
    {
        _platformPromotionRepository = platformPromotionRepository;
        _claimedPromotionRepository = claimedPromotionRepository;
        _bookingRepository = bookingRepository;
        _promotionDomainService = promotionDomainService;
    }

    [AllowAnonymous]
    public async Task<List<PublicPlatformPromotionDto>> GetPublicListAsync(int? take = null)
    {
        var platformToday = GetPlatformToday();
        var isCustomer = IsAuthenticatedPureCustomer();
        var currentUserId = isCustomer ? CurrentUser.GetId() : (Guid?)null;

        using (CurrentTenant.Change(null))
        {
            var allPromos = await _platformPromotionRepository.GetListAsync(p =>
                p.IsActive && p.EndDate >= platformToday);

            var visiblePromos = allPromos
                .Select(p => (Entity: p, Status: _promotionDomainService.ComputeStatus(p, platformToday)))
                .Where(x => x.Status == PromotionStatus.Active || x.Status == PromotionStatus.Scheduled)
                .OrderBy(x => x.Status == PromotionStatus.Active ? 0 : 1)
                .ThenByDescending(x => x.Entity.CreationTime)
                .ToList();

            if (take.HasValue && take.Value > 0)
            {
                visiblePromos = visiblePromos.Take(Math.Min(50, take.Value)).ToList();
            }

            var claimedByPromo = new Dictionary<Guid, DateTime>();
            var usageByPromo = new Dictionary<Guid, int>();

            if (currentUserId.HasValue && visiblePromos.Count > 0)
            {
                var promoIds = visiblePromos.Select(x => x.Entity.Id).ToList();
                var claims = await _claimedPromotionRepository.GetListAsync(c =>
                    c.UserId == currentUserId.Value && promoIds.Contains(c.PlatformPromotionId));
                claimedByPromo = claims.ToDictionary(c => c.PlatformPromotionId, c => c.CreationTime);

                using (DataFilter.Disable<IMultiTenant>())
                {
                    var usedBookings = await _bookingRepository.GetListAsync(b =>
                        b.GuestId == currentUserId.Value &&
                        b.PlatformPromotionId.HasValue &&
                        promoIds.Contains(b.PlatformPromotionId.Value) &&
                        b.BookingStatus != BookingStatus.Cancelled &&
                        b.BookingStatus != BookingStatus.Rejected);

                    usageByPromo = usedBookings
                        .GroupBy(b => b.PlatformPromotionId!.Value)
                        .ToDictionary(g => g.Key, g => g.Count());
                }
            }

            return visiblePromos.Select(x =>
            {
                var p = x.Entity;
                var isClaimed = claimedByPromo.TryGetValue(p.Id, out var claimedAt);
                var customerUsed = usageByPromo.GetValueOrDefault(p.Id, 0);
                var isCustomerLimitReached = p.MaxUsagePerCustomer.HasValue && customerUsed >= p.MaxUsagePerCustomer.Value;
                int? remaining = p.MaxUsageCount.HasValue
                    ? Math.Max(0, p.MaxUsageCount.Value - p.UsedCount)
                    : null;

                return new PublicPlatformPromotionDto
                {
                    Id = p.Id,
                    Code = p.Code,
                    Name = p.Name,
                    Description = p.Description,
                    DiscountType = p.DiscountType,
                    DiscountValue = p.DiscountValue,
                    MaxDiscountAmount = p.MaxDiscountAmount,
                    StartDate = p.StartDate,
                    EndDate = p.EndDate,
                    MinOrderAmount = p.MinOrderAmount,
                    MinNights = p.MinNights,
                    MaxUsageCount = p.MaxUsageCount,
                    UsedCount = p.UsedCount,
                    RemainingUsageCount = remaining,
                    MaxUsagePerCustomer = p.MaxUsagePerCustomer,
                    ComputedStatus = x.Status,
                    IsClaimed = isClaimed,
                    ClaimedAt = isClaimed ? claimedAt : null,
                    CustomerUsedCount = customerUsed,
                    IsCustomerLimitReached = isCustomerLimitReached,
                    CanClaim = !isClaimed && !isCustomerLimitReached
                };
            }).ToList();
        }
    }

    [Authorize]
    public async Task<ClaimPlatformPromotionResultDto> ClaimAsync(Guid platformPromotionId)
    {
        EnsurePureCustomer();
        var userId = CurrentUser.GetId();
        var platformToday = GetPlatformToday();

        using (CurrentTenant.Change(null))
        {
            var promo = await _platformPromotionRepository.FindAsync(platformPromotionId);
            if (promo == null)
            {
                throw new BusinessException("BookingHotel:PlatformPromotionNotFound");
            }

            var status = _promotionDomainService.ComputeStatus(promo, platformToday);
            if (status != PromotionStatus.Active && status != PromotionStatus.Scheduled)
            {
                throw new BusinessException("BookingHotel:PlatformPromotionCannotClaim");
            }

            var existing = await _claimedPromotionRepository.FirstOrDefaultAsync(c =>
                c.UserId == userId && c.PlatformPromotionId == platformPromotionId);
            if (existing != null)
            {
                return new ClaimPlatformPromotionResultDto
                {
                    PlatformPromotionId = promo.Id,
                    Code = promo.Code,
                    AlreadyClaimed = true,
                    ClaimedAt = existing.CreationTime
                };
            }

            // Q3 (A): Claiming into personal wallet does NOT increment PlatformPromotion.UsedCount
            var claim = new CustomerClaimedPromotion(GuidGenerator.Create(), userId, promo.Id);
            try
            {
                await _claimedPromotionRepository.InsertAsync(claim, autoSave: true);
                return new ClaimPlatformPromotionResultDto
                {
                    PlatformPromotionId = promo.Id,
                    Code = promo.Code,
                    AlreadyClaimed = false,
                    ClaimedAt = claim.CreationTime
                };
            }
            catch (Exception)
            {
                // F4: Graceful idempotency on concurrent double-click hitting unique index
                var raced = await _claimedPromotionRepository.FirstOrDefaultAsync(c =>
                    c.UserId == userId && c.PlatformPromotionId == platformPromotionId);
                if (raced != null)
                {
                    return new ClaimPlatformPromotionResultDto
                    {
                        PlatformPromotionId = promo.Id,
                        Code = promo.Code,
                        AlreadyClaimed = true,
                        ClaimedAt = raced.CreationTime
                    };
                }

                throw;
            }
        }
    }

    [Authorize]
    public async Task<CustomerVoucherWalletDto> GetMyWalletAsync(CustomerWalletVoucherStatus? status = null)
    {
        EnsurePureCustomer();
        var userId = CurrentUser.GetId();
        var platformToday = GetPlatformToday();

        using (CurrentTenant.Change(null))
        {
            var claims = (await _claimedPromotionRepository.GetListAsync(c => c.UserId == userId))
                .OrderByDescending(c => c.CreationTime)
                .ToList();

            if (claims.Count == 0)
            {
                return new CustomerVoucherWalletDto();
            }

            var promoIds = claims.Select(c => c.PlatformPromotionId).Distinct().ToList();

            // F2: Disable ISoftDelete so soft-deleted PlatformPromotions are categorized cleanly as ExpiredOrExhausted without NRE
            Dictionary<Guid, PlatformPromotion> promosById;
            using (DataFilter.Disable<ISoftDelete>())
            {
                var promos = await _platformPromotionRepository.GetListAsync(p => promoIds.Contains(p.Id));
                promosById = promos.ToDictionary(p => p.Id);
            }

            Dictionary<Guid, int> usageByPromo;
            using (DataFilter.Disable<IMultiTenant>())
            {
                var usedBookings = await _bookingRepository.GetListAsync(b =>
                    b.GuestId == userId &&
                    b.PlatformPromotionId.HasValue &&
                    promoIds.Contains(b.PlatformPromotionId.Value) &&
                    b.BookingStatus != BookingStatus.Cancelled &&
                    b.BookingStatus != BookingStatus.Rejected);

                usageByPromo = usedBookings
                    .GroupBy(b => b.PlatformPromotionId!.Value)
                    .ToDictionary(g => g.Key, g => g.Count());
            }

            var allItems = new List<CustomerWalletVoucherItemDto>();
            foreach (var claim in claims)
            {
                if (!promosById.TryGetValue(claim.PlatformPromotionId, out var promo))
                {
                    continue;
                }

                var computedStatus = promo.IsDeleted
                    ? PromotionStatus.Expired
                    : _promotionDomainService.ComputeStatus(promo, platformToday);
                var customerUsed = usageByPromo.GetValueOrDefault(promo.Id, 0);

                CustomerWalletVoucherStatus walletStatus;
                if (promo.MaxUsagePerCustomer.HasValue && customerUsed >= promo.MaxUsagePerCustomer.Value)
                {
                    walletStatus = CustomerWalletVoucherStatus.Used;
                }
                else if (promo.IsDeleted ||
                         computedStatus == PromotionStatus.Paused ||
                         computedStatus == PromotionStatus.Expired ||
                         computedStatus == PromotionStatus.Exhausted)
                {
                    walletStatus = customerUsed > 0 && computedStatus == PromotionStatus.Exhausted
                        ? CustomerWalletVoucherStatus.Used
                        : CustomerWalletVoucherStatus.ExpiredOrExhausted;
                }
                else
                {
                    walletStatus = CustomerWalletVoucherStatus.Available;
                }

                int? remaining = promo.MaxUsageCount.HasValue
                    ? Math.Max(0, promo.MaxUsageCount.Value - promo.UsedCount)
                    : null;

                allItems.Add(new CustomerWalletVoucherItemDto
                {
                    ClaimId = claim.Id,
                    PlatformPromotionId = promo.Id,
                    Code = promo.Code,
                    Name = promo.Name,
                    Description = promo.Description,
                    DiscountType = promo.DiscountType,
                    DiscountValue = promo.DiscountValue,
                    MaxDiscountAmount = promo.MaxDiscountAmount,
                    StartDate = promo.StartDate,
                    EndDate = promo.EndDate,
                    MinOrderAmount = promo.MinOrderAmount,
                    MinNights = promo.MinNights,
                    MaxUsageCount = promo.MaxUsageCount,
                    UsedCount = promo.UsedCount,
                    RemainingUsageCount = remaining,
                    MaxUsagePerCustomer = promo.MaxUsagePerCustomer,
                    CustomerUsedCount = customerUsed,
                    ComputedStatus = computedStatus,
                    WalletStatus = walletStatus,
                    ClaimedAt = claim.CreationTime
                });
            }

            var filteredItems = status.HasValue
                ? allItems.Where(x => x.WalletStatus == status.Value).ToList()
                : allItems;

            return new CustomerVoucherWalletDto
            {
                TotalCount = allItems.Count,
                AvailableCount = allItems.Count(x => x.WalletStatus == CustomerWalletVoucherStatus.Available),
                UsedCount = allItems.Count(x => x.WalletStatus == CustomerWalletVoucherStatus.Used),
                ExpiredOrExhaustedCount = allItems.Count(x => x.WalletStatus == CustomerWalletVoucherStatus.ExpiredOrExhausted),
                Items = filteredItems
            };
        }
    }

    private DateTime GetPlatformToday()
    {
        return HotelTimeZoneHelper.GetHotelDate(Clock.Now, HotelTimeZoneHelper.DefaultTimeZoneId);
    }

    private bool IsAuthenticatedPureCustomer()
    {
        if (!CurrentUser.IsAuthenticated || CurrentUser.TenantId.HasValue)
        {
            return false;
        }

        var roles = CurrentUser.Roles ?? Array.Empty<string>();
        return roles.Length > 0 && roles.All(r =>
            string.Equals(r, BookingHotelRoleConsts.Customer, StringComparison.OrdinalIgnoreCase));
    }

    private void EnsurePureCustomer()
    {
        if (!IsAuthenticatedPureCustomer())
        {
            throw new BusinessException("BookingHotel:CustomerOnlyDealsAction");
        }
    }
}

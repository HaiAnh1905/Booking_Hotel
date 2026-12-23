using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BookingHotel.Hotels;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Users;

namespace BookingHotel.PublicHotels;

[RemoteService(IsEnabled = false)]
[Authorize]
public class CustomerFavoriteHotelAppService : BookingHotelAppService, ICustomerFavoriteHotelAppService
{
    private readonly IRepository<CustomerFavoriteHotel, Guid> _favoriteRepository;
    private readonly IRepository<Hotel, Guid> _hotelRepository;

    public CustomerFavoriteHotelAppService(
        IRepository<CustomerFavoriteHotel, Guid> favoriteRepository,
        IRepository<Hotel, Guid> hotelRepository)
    {
        _favoriteRepository = favoriteRepository;
        _hotelRepository = hotelRepository;
    }

    public async Task<List<Guid>> GetFavoriteHotelIdsAsync()
    {
        var userId = CurrentUser.GetId();

        var favorites = (await _favoriteRepository.GetListAsync(f => f.UserId == userId))
            .OrderByDescending(f => f.CreationTime)
            .ToList();

        if (favorites.Count == 0)
        {
            return new List<Guid>();
        }

        var favoriteHotelIds = favorites.Select(f => f.HotelId).Distinct().ToList();
        using (DataFilter.Disable<IMultiTenant>())
        {
            var operatingIds = new HashSet<Guid>(
                (await _hotelRepository.GetListAsync(h =>
                    favoriteHotelIds.Contains(h.Id) && h.Status == HotelStatus.Operating))
                .Select(h => h.Id));

            return favoriteHotelIds.Where(id => operatingIds.Contains(id)).ToList();
        }
    }

    public async Task AddAsync(Guid hotelId)
    {
        var userId = CurrentUser.GetId();

        using (DataFilter.Disable<IMultiTenant>())
        {
            var hotel = await _hotelRepository.FirstOrDefaultAsync(h =>
                h.Id == hotelId && h.Status == HotelStatus.Operating);
            if (hotel == null)
            {
                throw new EntityNotFoundException(typeof(Hotel), hotelId);
            }
        }

        var exists = await _favoriteRepository.AnyAsync(f => f.UserId == userId && f.HotelId == hotelId);
        if (exists)
        {
            return;
        }

        await _favoriteRepository.InsertAsync(
            new CustomerFavoriteHotel(GuidGenerator.Create(), userId, hotelId),
            autoSave: true);
    }

    public async Task RemoveAsync(Guid hotelId)
    {
        var userId = CurrentUser.GetId();
        var existing = await _favoriteRepository.FirstOrDefaultAsync(f =>
            f.UserId == userId && f.HotelId == hotelId);

        if (existing != null)
        {
            await _favoriteRepository.DeleteAsync(existing, autoSave: true);
        }
    }

    public async Task ClearAllAsync()
    {
        var userId = CurrentUser.GetId();
        var items = await _favoriteRepository.GetListAsync(f => f.UserId == userId);
        if (items.Count > 0)
        {
            await _favoriteRepository.DeleteManyAsync(items, autoSave: true);
        }
    }

    public async Task<List<Guid>> SyncAsync(SyncFavoriteHotelsInputDto input)
    {
        var userId = CurrentUser.GetId();
        var requestedIds = (input?.HotelIds ?? new List<Guid>())
            .Where(id => id != Guid.Empty)
            .Distinct()
            .Take(100)
            .ToList();

        if (requestedIds.Count > 0)
        {
            HashSet<Guid> validHotelIds;
            using (DataFilter.Disable<IMultiTenant>())
            {
                validHotelIds = new HashSet<Guid>(
                    (await _hotelRepository.GetListAsync(h =>
                        requestedIds.Contains(h.Id) && h.Status == HotelStatus.Operating))
                    .Select(h => h.Id));
            }

            if (validHotelIds.Count > 0)
            {
                var existingIds = new HashSet<Guid>(
                    (await _favoriteRepository.GetListAsync(f =>
                        f.UserId == userId && validHotelIds.Contains(f.HotelId)))
                    .Select(f => f.HotelId));

                var toInsert = validHotelIds
                    .Where(id => !existingIds.Contains(id))
                    .Select(id => new CustomerFavoriteHotel(GuidGenerator.Create(), userId, id))
                    .ToList();

                if (toInsert.Count > 0)
                {
                    await _favoriteRepository.InsertManyAsync(toInsert, autoSave: true);
                }
            }
        }

        return await GetFavoriteHotelIdsAsync();
    }
}

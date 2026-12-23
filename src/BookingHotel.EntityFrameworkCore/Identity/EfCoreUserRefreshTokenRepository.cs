using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BookingHotel.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Volo.Abp.Domain.Repositories.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore;

namespace BookingHotel.Identity;

public class EfCoreUserRefreshTokenRepository
    : EfCoreRepository<BookingHotelDbContext, UserRefreshToken, Guid>,
      IUserRefreshTokenRepository
{
    public EfCoreUserRefreshTokenRepository(IDbContextProvider<BookingHotelDbContext> dbContextProvider)
        : base(dbContextProvider)
    {
    }

    public async Task<UserRefreshToken?> FindByTokenHashAsync(string tokenHash, CancellationToken cancellationToken = default)
    {
        var dbSet = await GetDbSetAsync();
        return await dbSet.FirstOrDefaultAsync(x => x.TokenHash == tokenHash, cancellationToken);
    }

    public async Task<List<UserRefreshToken>> GetActiveByFamilyIdAsync(Guid tokenFamilyId, CancellationToken cancellationToken = default)
    {
        var dbSet = await GetDbSetAsync();
        return await dbSet
            .Where(x => x.TokenFamilyId == tokenFamilyId && x.RevokedAt == null)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<UserRefreshToken>> GetActiveByUserIdAsync(Guid userId, DateTime utcNow, CancellationToken cancellationToken = default)
    {
        var dbSet = await GetDbSetAsync();
        return await dbSet
            .Where(x => x.UserId == userId && x.RevokedAt == null && x.ExpiresAt > utcNow)
            .ToListAsync(cancellationToken);
    }
}

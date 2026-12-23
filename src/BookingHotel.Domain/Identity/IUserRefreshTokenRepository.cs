using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.Domain.Repositories;

namespace BookingHotel.Identity;

public interface IUserRefreshTokenRepository : IBasicRepository<UserRefreshToken, Guid>
{
    Task<UserRefreshToken?> FindByTokenHashAsync(string tokenHash, CancellationToken cancellationToken = default);
    Task<List<UserRefreshToken>> GetActiveByFamilyIdAsync(Guid tokenFamilyId, CancellationToken cancellationToken = default);
    Task<List<UserRefreshToken>> GetActiveByUserIdAsync(Guid userId, DateTime utcNow, CancellationToken cancellationToken = default);
}

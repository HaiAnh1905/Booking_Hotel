using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using BookingHotel.Identity;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using Shouldly;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Guids;
using Xunit;

namespace BookingHotel.Identity;

public class RefreshTokenDomainServiceTests
{
    private readonly InMemoryUserRefreshTokenRepository _repository = new();
    private readonly RefreshTokenDomainService _service;

    public RefreshTokenDomainServiceTests()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AuthServer:RefreshTokenExpirationHours"] = "24",
                ["AuthServer:RememberMeRefreshTokenExpirationDays"] = "15"
            })
            .Build();

        var lazyProvider = Substitute.For<IAbpLazyServiceProvider>();
        lazyProvider.LazyGetRequiredService<IGuidGenerator>().Returns(SimpleGuidGenerator.Instance);
        lazyProvider.LazyGetService<IGuidGenerator>().Returns(SimpleGuidGenerator.Instance);
        lazyProvider.LazyGetService(Arg.Any<IGuidGenerator>()).Returns(SimpleGuidGenerator.Instance);

        _service = new RefreshTokenDomainService(_repository, config)
        {
            LazyServiceProvider = lazyProvider
        };
    }

    [Fact]
    public async Task IssueAsync_Stores_Sha256_Hash_Not_Plaintext_And_Enforces_Lifetimes()
    {
        var now = new DateTime(2026, 12, 9, 10, 0, 0, DateTimeKind.Utc);
        var userId = Guid.NewGuid();

        var standard = await _service.IssueAsync(userId, null, rememberMe: false, "127.0.0.1", "TestUA", now);
        standard.RawToken.ShouldNotBeNullOrWhiteSpace();
        standard.Entity.TokenHash.ShouldNotBe(standard.RawToken);
        standard.Entity.TokenHash.ShouldBe(_service.ComputeHash(standard.RawToken));
        standard.Entity.ExpiresAt.ShouldBe(now.AddHours(24));
        standard.Entity.IsActive(now).ShouldBeTrue();

        var rememberMe = await _service.IssueAsync(userId, null, rememberMe: true, "127.0.0.1", "TestUA", now);
        rememberMe.Entity.ExpiresAt.ShouldBe(now.AddDays(15));
        rememberMe.Entity.TokenFamilyId.ShouldNotBe(standard.Entity.TokenFamilyId);
    }

    [Fact]
    public async Task RotateAsync_Issues_New_Token_Preserving_Absolute_Expiry_And_Revokes_Old()
    {
        var t0 = new DateTime(2026, 12, 9, 10, 0, 0, DateTimeKind.Utc);
        var t1 = t0.AddMinutes(16);
        var userId = Guid.NewGuid();

        var issued = await _service.IssueAsync(userId, null, rememberMe: true, utcNowOverride: t0);
        var rotated = await _service.RotateAsync(issued.RawToken, utcNowOverride: t1);

        rotated.Status.ShouldBe(RefreshTokenRotationStatus.Success);
        rotated.NewRawToken.ShouldNotBeNullOrWhiteSpace();
        rotated.NewRawToken.ShouldNotBe(issued.RawToken);
        rotated.NewEntity!.TokenFamilyId.ShouldBe(issued.Entity.TokenFamilyId);
        // Absolute expiration cap preserved (Hiến pháp Điều IX)
        rotated.NewEntity.ExpiresAt.ShouldBe(issued.Entity.ExpiresAt);

        var oldInRepo = await _repository.FindByTokenHashAsync(issued.Entity.TokenHash);
        oldInRepo!.IsRevoked.ShouldBeTrue();
        oldInRepo.RevokedReason.ShouldBe("Rotated");
        oldInRepo.ReplacedByTokenHash.ShouldBe(rotated.NewEntity.TokenHash);
    }

    [Fact]
    public async Task RotateAsync_Reuse_Detection_Revokes_Entire_Token_Family()
    {
        var t0 = new DateTime(2026, 12, 9, 10, 0, 0, DateTimeKind.Utc);
        var userId = Guid.NewGuid();

        var issued = await _service.IssueAsync(userId, null, rememberMe: false, utcNowOverride: t0);
        var rotated = await _service.RotateAsync(issued.RawToken, utcNowOverride: t0.AddMinutes(15));
        rotated.Status.ShouldBe(RefreshTokenRotationStatus.Success);

        // Attacker replays old RT-1
        var reuseAttempt = await _service.RotateAsync(issued.RawToken, utcNowOverride: t0.AddMinutes(16));
        reuseAttempt.Status.ShouldBe(RefreshTokenRotationStatus.ReuseDetected);

        // Legitimate client's RT-2 must now also be revoked!
        var rt2Attempt = await _service.RotateAsync(rotated.NewRawToken!, utcNowOverride: t0.AddMinutes(17));
        rt2Attempt.Status.ShouldBe(RefreshTokenRotationStatus.ReuseDetected);
    }

    [Fact]
    public async Task RotateAsync_Expired_Token_Returns_Expired()
    {
        var t0 = new DateTime(2026, 12, 9, 10, 0, 0, DateTimeKind.Utc);
        var issued = await _service.IssueAsync(Guid.NewGuid(), null, rememberMe: false, utcNowOverride: t0);

        var result = await _service.RotateAsync(issued.RawToken, utcNowOverride: t0.AddHours(25));
        result.Status.ShouldBe(RefreshTokenRotationStatus.Expired);
    }

    [Fact]
    public async Task RevokeAllForUserAsync_Revokes_All_Active_Devices_For_User()
    {
        var t0 = new DateTime(2026, 12, 9, 10, 0, 0, DateTimeKind.Utc);
        var userId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();

        var device1 = await _service.IssueAsync(userId, null, rememberMe: false, utcNowOverride: t0);
        var device2 = await _service.IssueAsync(userId, null, rememberMe: true, utcNowOverride: t0);
        var otherDevice = await _service.IssueAsync(otherUserId, null, rememberMe: false, utcNowOverride: t0);

        var revokedCount = await _service.RevokeAllForUserAsync(userId, "PasswordChanged", t0.AddMinutes(5));
        revokedCount.ShouldBe(2);

        (await _repository.FindByTokenHashAsync(device1.Entity.TokenHash))!.IsRevoked.ShouldBeTrue();
        (await _repository.FindByTokenHashAsync(device2.Entity.TokenHash))!.IsRevoked.ShouldBeTrue();
        (await _repository.FindByTokenHashAsync(otherDevice.Entity.TokenHash))!.IsRevoked.ShouldBeFalse();
    }

    private sealed class InMemoryUserRefreshTokenRepository : IUserRefreshTokenRepository
    {
        private readonly List<UserRefreshToken> _items = new();
        public bool? IsChangeTrackingEnabled => true;
        public string? EntityName { get; set; }
        public string ProviderName => "InMemory";

        public Task<UserRefreshToken?> FindByTokenHashAsync(string tokenHash, CancellationToken cancellationToken = default) =>
            Task.FromResult(_items.FirstOrDefault(x => x.TokenHash == tokenHash));

        public Task<List<UserRefreshToken>> GetActiveByFamilyIdAsync(Guid tokenFamilyId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_items.Where(x => x.TokenFamilyId == tokenFamilyId && !x.IsRevoked).ToList());

        public Task<List<UserRefreshToken>> GetActiveByUserIdAsync(Guid userId, DateTime utcNow, CancellationToken cancellationToken = default) =>
            Task.FromResult(_items.Where(x => x.UserId == userId && !x.IsRevoked && x.ExpiresAt > utcNow).ToList());

        public Task<UserRefreshToken> InsertAsync(UserRefreshToken entity, bool autoSave = false, CancellationToken cancellationToken = default)
        {
            _items.Add(entity);
            return Task.FromResult(entity);
        }

        public Task InsertManyAsync(IEnumerable<UserRefreshToken> entities, bool autoSave = false, CancellationToken cancellationToken = default)
        {
            _items.AddRange(entities);
            return Task.CompletedTask;
        }

        public Task<UserRefreshToken> UpdateAsync(UserRefreshToken entity, bool autoSave = false, CancellationToken cancellationToken = default) =>
            Task.FromResult(entity);

        public Task UpdateManyAsync(IEnumerable<UserRefreshToken> entities, bool autoSave = false, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task DeleteAsync(UserRefreshToken entity, bool autoSave = false, CancellationToken cancellationToken = default)
        {
            _items.Remove(entity);
            return Task.CompletedTask;
        }

        public Task DeleteAsync(Guid id, bool autoSave = false, CancellationToken cancellationToken = default)
        {
            _items.RemoveAll(x => x.Id == id);
            return Task.CompletedTask;
        }

        public Task DeleteManyAsync(IEnumerable<UserRefreshToken> entities, bool autoSave = false, CancellationToken cancellationToken = default)
        {
            foreach (var e in entities.ToList()) _items.Remove(e);
            return Task.CompletedTask;
        }

        public Task DeleteManyAsync(IEnumerable<Guid> ids, bool autoSave = false, CancellationToken cancellationToken = default)
        {
            var idSet = ids.ToHashSet();
            _items.RemoveAll(x => idSet.Contains(x.Id));
            return Task.CompletedTask;
        }

        public Task<UserRefreshToken> GetAsync(Guid id, bool includeDetails = true, CancellationToken cancellationToken = default) =>
            Task.FromResult(_items.FirstOrDefault(x => x.Id == id) ?? throw new EntityNotFoundException(typeof(UserRefreshToken), id));

        public Task<UserRefreshToken?> FindAsync(Guid id, bool includeDetails = true, CancellationToken cancellationToken = default) =>
            Task.FromResult(_items.FirstOrDefault(x => x.Id == id));

        public Task<List<UserRefreshToken>> GetListAsync(bool includeDetails = false, CancellationToken cancellationToken = default) =>
            Task.FromResult(_items.ToList());

        public Task<List<UserRefreshToken>> GetPagedListAsync(int skipCount, int maxResultCount, string sorting, bool includeDetails = false, CancellationToken cancellationToken = default) =>
            Task.FromResult(_items.Skip(skipCount).Take(maxResultCount).ToList());

        public Task<long> GetCountAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult((long)_items.Count);
    }
}

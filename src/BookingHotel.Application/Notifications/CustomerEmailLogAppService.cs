using System;
using System.Linq;
using System.Threading.Tasks;
using BookingHotel.Notifications.Dtos;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;

namespace BookingHotel.Notifications;

[RemoteService(IsEnabled = false)]
[Authorize(Roles = "admin,SystemAdmin")]
public class CustomerEmailLogAppService : ApplicationService, ICustomerEmailLogAppService
{
    private readonly IRepository<CustomerEmailLog, Guid> _emailLogRepository;

    public CustomerEmailLogAppService(IRepository<CustomerEmailLog, Guid> emailLogRepository)
    {
        _emailLogRepository = emailLogRepository;
    }

    public async Task<PagedResultDto<CustomerEmailLogDto>> GetListAsync(GetCustomerEmailLogsInput input)
    {
        var query = await _emailLogRepository.GetQueryableAsync();

        if (input.BookingId.HasValue)
        {
            query = query.Where(x => x.BookingId == input.BookingId.Value);
        }

        if (!string.IsNullOrWhiteSpace(input.BookingCode))
        {
            var code = input.BookingCode.Trim();
            query = query.Where(x => x.BookingCode != null && x.BookingCode.Contains(code));
        }

        if (!string.IsNullOrWhiteSpace(input.RecipientEmail))
        {
            var email = input.RecipientEmail.Trim();
            query = query.Where(x => x.RecipientEmail.Contains(email));
        }

        if (input.Status.HasValue)
        {
            query = query.Where(x => x.Status == input.Status.Value);
        }

        if (input.EventType.HasValue)
        {
            query = query.Where(x => x.EventType == input.EventType.Value);
        }

        var totalCount = await AsyncExecuter.LongCountAsync(query);
        var items = await AsyncExecuter.ToListAsync(
            query
                .OrderByDescending(x => x.CreationTime)
                .Skip(Math.Max(0, input.SkipCount))
                .Take(Math.Clamp(input.MaxResultCount, 1, 100)));

        return new PagedResultDto<CustomerEmailLogDto>(
            totalCount,
            items.Select(MapToDto).ToList());
    }

    public async Task<CustomerEmailLogDto> ResendAsync(Guid id)
    {
        var log = await _emailLogRepository.FindAsync(id);
        if (log == null)
        {
            throw new EntityNotFoundException(typeof(CustomerEmailLog), id);
        }

        log.ResetForResend(Clock.Now.ToUniversalTime());
        await _emailLogRepository.UpdateAsync(log, autoSave: true);
        return MapToDto(log);
    }

    private static CustomerEmailLogDto MapToDto(CustomerEmailLog x) => new()
    {
        Id = x.Id,
        CustomerUserId = x.CustomerUserId,
        RecipientEmail = x.RecipientEmail,
        BookingId = x.BookingId,
        BookingCode = x.BookingCode,
        EventType = x.EventType,
        Language = x.Language,
        Subject = x.Subject,
        Status = x.Status,
        RetryCount = x.RetryCount,
        NextAttemptAt = x.NextAttemptAt,
        SentAt = x.SentAt,
        LastError = x.LastError,
        CreationTime = x.CreationTime
    };
}

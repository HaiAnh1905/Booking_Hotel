using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BookingHotel.Bookings;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Volo.Abp.Data;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Emailing;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Timing;
using Volo.Abp.Uow;

namespace BookingHotel.Notifications;

/// <summary>
/// Processes pending CustomerEmailLog outbox records asynchronously every 30 seconds
/// with EC-05 stale reminder skipping and 3x exponential retry backoff (1m -> 5m -> 15m).
/// </summary>
public class CustomerEmailDeliveryWorker : BackgroundService
{
    private const int DefaultIntervalSeconds = 30;
    private const int BatchSize = 20;

    private readonly IServiceProvider _serviceProvider;
    private readonly IConfiguration _configuration;
    private readonly ILogger<CustomerEmailDeliveryWorker> _logger;

    public CustomerEmailDeliveryWorker(
        IServiceProvider serviceProvider,
        IConfiguration configuration,
        ILogger<CustomerEmailDeliveryWorker> logger)
    {
        _serviceProvider = serviceProvider;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var intervalSeconds = Math.Max(10, _configuration.GetValue<int>("CustomerEmail:DeliveryIntervalSeconds", DefaultIntervalSeconds));
        var isEnabled = _configuration.GetValue<bool>("CustomerEmail:Enabled", true);

        _logger.LogInformation(
            "CustomerEmailDeliveryWorker started. Enabled={Enabled}, IntervalSeconds={IntervalSeconds}.",
            isEnabled,
            intervalSeconds);

        while (!stoppingToken.IsCancellationRequested)
        {
            if (_configuration.GetValue<bool>("CustomerEmail:Enabled", true))
            {
                try
                {
                    await ProcessPendingBatchAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error occurred executing CustomerEmailDeliveryWorker.");
                }
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(intervalSeconds), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    public async Task<int> ProcessPendingBatchAsync(CancellationToken cancellationToken = default)
    {
        using var scope = _serviceProvider.CreateScope();
        var uowManager = scope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>();
        var dataFilter = scope.ServiceProvider.GetRequiredService<IDataFilter>();
        var emailLogRepo = scope.ServiceProvider.GetRequiredService<IRepository<CustomerEmailLog, Guid>>();
        var bookingRepo = scope.ServiceProvider.GetRequiredService<IRepository<Booking, Guid>>();
        var emailSender = scope.ServiceProvider.GetRequiredService<IEmailSender>();
        var clock = scope.ServiceProvider.GetRequiredService<IClock>();

        var nowUtc = clock.Now.ToUniversalTime();
        Guid[] pendingIds;

        using (var queryUow = uowManager.Begin(requiresNew: true))
        {
            var queryable = await emailLogRepo.GetQueryableAsync();
            pendingIds = queryable
                .Where(x => x.Status == CustomerEmailDeliveryStatus.Pending &&
                            (x.NextAttemptAt == null || x.NextAttemptAt <= nowUtc))
                .OrderBy(x => x.CreationTime)
                .Select(x => x.Id)
                .Take(BatchSize)
                .ToArray();
            await queryUow.CompleteAsync(cancellationToken);
        }

        if (pendingIds.Length == 0)
        {
            return 0;
        }

        var processedCount = 0;

        foreach (var id in pendingIds)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                using var uow = uowManager.Begin(requiresNew: true, isTransactional: true);
                var log = await emailLogRepo.FindAsync(id, cancellationToken: cancellationToken);
                if (log == null || log.Status != CustomerEmailDeliveryStatus.Pending)
                {
                    await uow.CompleteAsync(cancellationToken);
                    continue;
                }

                // EC-05: Skip stale reminder emails if the booking changed state before delivery
                if (CustomerEmailDomainService.IsReminderEvent(log.EventType) && log.BookingId.HasValue)
                {
                    Booking? booking;
                    using (dataFilter.Disable<IMultiTenant>())
                    {
                        booking = await bookingRepo.FindAsync(log.BookingId.Value, cancellationToken: cancellationToken);
                    }

                    if (booking == null || CustomerEmailDomainService.ShouldSkipStaleReminder(log.EventType, booking.BookingStatus))
                    {
                        log.MarkSkipped($"Skipped stale reminder: booking status is now {booking?.BookingStatus.ToString() ?? "NotFound"}.");
                        await emailLogRepo.UpdateAsync(log, autoSave: true, cancellationToken: cancellationToken);
                        await uow.CompleteAsync(cancellationToken);
                        processedCount++;
                        continue;
                    }
                }

                try
                {
                    await emailSender.SendAsync(log.RecipientEmail, log.Subject, log.HtmlBody, isBodyHtml: true);
                    log.MarkSent(clock.Now.ToUniversalTime());
                }
                catch (Exception sendEx)
                {
                    log.MarkRetryOrFailed(sendEx.Message, clock.Now.ToUniversalTime());
                    _logger.LogWarning(
                        sendEx,
                        "Customer email delivery attempt {RetryCount} failed for LogId={LogId} ({EventType}) to {Email}.",
                        log.RetryCount,
                        log.Id,
                        log.EventType,
                        log.RecipientEmail);

                    if (log.Status == CustomerEmailDeliveryStatus.Failed)
                    {
                        var staffPublisher = scope.ServiceProvider.GetService<IStaffNotificationPublisher>();
                        if (staffPublisher != null)
                        {
                            await staffPublisher.PublishAsync(new StaffNotificationPublishRequest
                            {
                                TargetRole = StaffNotificationTargetRole.SystemAdmin,
                                Category = StaffNotificationCategory.SystemInfrastructure,
                                EventType = StaffNotificationEventType.EmailDeliveryFailed,
                                Severity = StaffNotificationSeverity.Urgent,
                                Parameters = new System.Collections.Generic.Dictionary<string, string?>
                                {
                                    ["recipientEmail"] = log.RecipientEmail,
                                    ["eventType"] = log.EventType.ToString(),
                                    ["retryCount"] = log.RetryCount.ToString(),
                                    ["error"] = sendEx.Message
                                },
                                ActionUrl = "/admin/dashboard",
                                RelatedEntityId = log.Id,
                                DeduplicationKey = $"email-failed:{log.Id}"
                            });
                        }
                    }
                }

                await emailLogRepo.UpdateAsync(log, autoSave: true, cancellationToken: cancellationToken);
                await uow.CompleteAsync(cancellationToken);
                processedCount++;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error processing CustomerEmailLog {LogId}.", id);
            }
        }

        return processedCount;
    }
}

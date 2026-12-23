using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Volo.Abp.Domain.Services;

namespace BookingHotel.Notifications;

public class StaffNotificationDomainService : DomainService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    private static readonly HashSet<string> ForbiddenParameterKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "password",
        "token",
        "refreshToken",
        "accessToken",
        "secret",
        "cardNumber",
        "cvv",
        "identityNumberFull"
    };

    public StaffNotification BuildNotification(Guid id, StaffNotificationPublishRequest request)
    {
        if (request == null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        var titleKey = string.IsNullOrWhiteSpace(request.TitleKey)
            ? $"StaffNotif:Title:{request.EventType}"
            : request.TitleKey.Trim();

        var messageKey = string.IsNullOrWhiteSpace(request.MessageKey)
            ? $"StaffNotif:Msg:{request.EventType}"
            : request.MessageKey.Trim();

        var sanitizedParameters = SanitizeParameters(request.Parameters);
        var parametersJson = SerializeParameters(sanitizedParameters);

        var dedupKey = string.IsNullOrWhiteSpace(request.DeduplicationKey)
            ? null
            : TrimToMax(request.DeduplicationKey.Trim(), StaffNotification.MaxDeduplicationKeyLength);

        var actionUrl = string.IsNullOrWhiteSpace(request.ActionUrl)
            ? null
            : TrimToMax(request.ActionUrl.Trim(), StaffNotification.MaxActionUrlLength);

        return new StaffNotification(
            id: id,
            targetRole: request.TargetRole,
            category: request.Category,
            eventType: request.EventType,
            severity: request.Severity,
            titleKey: titleKey,
            messageKey: messageKey,
            parametersJson: parametersJson,
            tenantId: request.TargetRole == StaffNotificationTargetRole.SystemAdmin ? null : request.TenantId,
            hotelId: request.HotelId,
            targetUserId: request.TargetUserId,
            actorUserId: request.ActorUserId,
            actionUrl: actionUrl,
            relatedEntityId: request.RelatedEntityId,
            deduplicationKey: dedupKey);
    }

    public Dictionary<string, string> ParseParameters(string? parametersJson)
    {
        if (string.IsNullOrWhiteSpace(parametersJson))
        {
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        try
        {
            var dict = JsonSerializer.Deserialize<Dictionary<string, string?>>(parametersJson, JsonOptions);
            if (dict == null)
            {
                return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            }

            return dict.ToDictionary(
                kv => kv.Key,
                kv => kv.Value ?? string.Empty,
                StringComparer.OrdinalIgnoreCase);
        }
        catch
        {
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }
    }

    public string FormatTemplate(string template, Dictionary<string, string> parameters)
    {
        if (string.IsNullOrEmpty(template) || parameters.Count == 0)
        {
            return template;
        }

        var result = template;
        foreach (var kv in parameters)
        {
            result = result.Replace($"{{{kv.Key}}}", kv.Value, StringComparison.OrdinalIgnoreCase);
        }
        return result;
    }

    private static Dictionary<string, string> SanitizeParameters(Dictionary<string, string?>? input)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (input == null)
        {
            return result;
        }

        foreach (var kv in input)
        {
            if (string.IsNullOrWhiteSpace(kv.Key) || ForbiddenParameterKeys.Contains(kv.Key.Trim()))
            {
                continue;
            }

            var val = (kv.Value ?? string.Empty).Trim();
            if (val.Length > 256)
            {
                val = val[..256];
            }

            result[kv.Key.Trim()] = val;
        }

        return result;
    }

    private static string SerializeParameters(Dictionary<string, string> parameters)
    {
        if (parameters.Count == 0)
        {
            return "{}";
        }

        var json = JsonSerializer.Serialize(parameters, JsonOptions);
        return json.Length <= StaffNotification.MaxParametersJsonLength ? json : "{}";
    }

    private static string TrimToMax(string value, int maxLength)
    {
        return value.Length <= maxLength ? value : value[..maxLength];
    }
}

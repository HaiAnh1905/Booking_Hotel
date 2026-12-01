using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace BookingHotel.Payments;

public static class VnPaySignatureHelper
{
    public static string ComputeHmacSha512(string secretKey, string rawData)
    {
        var keyBytes = Encoding.UTF8.GetBytes(secretKey);
        var dataBytes = Encoding.UTF8.GetBytes(rawData);
        using var hmac = new HMACSHA512(keyBytes);
        var hashBytes = hmac.ComputeHash(dataBytes);
        var sb = new StringBuilder(hashBytes.Length * 2);
        foreach (var b in hashBytes)
        {
            sb.Append(b.ToString("x2"));
        }
        return sb.ToString();
    }

    public static string BuildSignedQueryString(IDictionary<string, string> parameters, string secretKey)
    {
        var sorted = new SortedList<string, string>(StringComparer.Ordinal);
        foreach (var kv in parameters)
        {
            if (!string.IsNullOrWhiteSpace(kv.Key) &&
                !string.IsNullOrWhiteSpace(kv.Value) &&
                !string.Equals(kv.Key, "vnp_SecureHash", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(kv.Key, "vnp_SecureHashType", StringComparison.OrdinalIgnoreCase))
            {
                sorted[kv.Key] = kv.Value;
            }
        }

        var queryBuilder = new StringBuilder();
        foreach (var kv in sorted)
        {
            if (queryBuilder.Length > 0)
            {
                queryBuilder.Append('&');
            }
            queryBuilder.Append(WebUtility.UrlEncode(kv.Key));
            queryBuilder.Append('=');
            queryBuilder.Append(WebUtility.UrlEncode(kv.Value));
        }

        var signData = queryBuilder.ToString();
        var secureHash = ComputeHmacSha512(secretKey, signData);

        return $"{signData}&vnp_SecureHash={secureHash}";
    }

    public static bool VerifySignedParameters(IDictionary<string, string> parameters, string secretKey)
    {
        if (parameters == null || parameters.Count == 0)
        {
            return false;
        }

        var hashEntry = parameters.FirstOrDefault(kv =>
            string.Equals(kv.Key, "vnp_SecureHash", StringComparison.OrdinalIgnoreCase));
        if (string.IsNullOrWhiteSpace(hashEntry.Value))
        {
            return false;
        }

        var sorted = new SortedList<string, string>(StringComparer.Ordinal);
        foreach (var kv in parameters)
        {
            if (!string.IsNullOrWhiteSpace(kv.Key) &&
                !string.IsNullOrWhiteSpace(kv.Value) &&
                kv.Key.StartsWith("vnp_", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(kv.Key, "vnp_SecureHash", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(kv.Key, "vnp_SecureHashType", StringComparison.OrdinalIgnoreCase))
            {
                sorted[kv.Key] = kv.Value;
            }
        }

        var signDataBuilder = new StringBuilder();
        foreach (var kv in sorted)
        {
            if (signDataBuilder.Length > 0)
            {
                signDataBuilder.Append('&');
            }
            signDataBuilder.Append(WebUtility.UrlEncode(kv.Key));
            signDataBuilder.Append('=');
            signDataBuilder.Append(WebUtility.UrlEncode(kv.Value));
        }

        var expectedHash = ComputeHmacSha512(secretKey, signDataBuilder.ToString());
        return FixedTimeEqualsIgnoreCase(expectedHash, hashEntry.Value.Trim());
    }

    public static string ComputeSimulatedSessionSignature(
        string secretKey,
        string transactionCode,
        decimal amount,
        string bookingCode)
    {
        var payload = $"{transactionCode}|{(long)Math.Round(amount, 0)}|{bookingCode}";
        return ComputeHmacSha512(secretKey, payload);
    }

    public static bool VerifySimulatedSessionSignature(
        string secretKey,
        string transactionCode,
        decimal amount,
        string bookingCode,
        string providedSignature)
    {
        if (string.IsNullOrWhiteSpace(providedSignature))
        {
            return false;
        }

        var expected = ComputeSimulatedSessionSignature(secretKey, transactionCode, amount, bookingCode);
        return FixedTimeEqualsIgnoreCase(expected, providedSignature.Trim());
    }

    private static bool FixedTimeEqualsIgnoreCase(string a, string b)
    {
        var bytesA = Encoding.UTF8.GetBytes(a.ToLowerInvariant());
        var bytesB = Encoding.UTF8.GetBytes(b.ToLowerInvariant());
        return CryptographicOperations.FixedTimeEquals(bytesA, bytesB);
    }
}

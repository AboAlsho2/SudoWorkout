using System.Globalization;

namespace NotificationService.Messaging;

/// <summary>
/// Header names and helpers shared by the retry and dead-letter paths.
/// </summary>
public static class MessageHeaders
{
    public const string RetryCount = "x-retry-count";
    public const string LastError = "x-last-error";

    private const int MaxLastErrorLength = 500;

    /// <summary>
    /// Reads x-retry-count. AMQP header values arrive as whatever type the
    /// publisher used, so every numeric shape and a numeric string are accepted.
    /// </summary>
    public static int GetRetryCount(IDictionary<string, object?>? headers)
    {
        if (headers is null
            || !headers.TryGetValue(RetryCount, out var value)
            || value is null)
        {
            return 0;
        }

        return value switch
        {
            byte number => number,
            short number => number,
            int number => number,
            long number when number is >= 0 and <= int.MaxValue
                => (int)number,
            _ when int.TryParse(
                Convert.ToString(value, CultureInfo.InvariantCulture),
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out var parsed) && parsed >= 0 => parsed,
            _ => 0
        };
    }

    /// <summary>
    /// Copies the incoming headers so the original delivery is never mutated.
    /// </summary>
    public static Dictionary<string, object?> CopyHeaders(
        IDictionary<string, object?>? headers)
    {
        return headers is null
            ? new Dictionary<string, object?>(StringComparer.Ordinal)
            : new Dictionary<string, object?>(headers, StringComparer.Ordinal);
    }

    public static string? TruncateError(string? error)
    {
        if (string.IsNullOrWhiteSpace(error))
        {
            return null;
        }

        return error.Length > MaxLastErrorLength
            ? error[..MaxLastErrorLength]
            : error;
    }
}

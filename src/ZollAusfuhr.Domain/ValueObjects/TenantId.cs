using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Domain.ValueObjects;

/// <summary>
/// Short code of a tenant. It is used as a folder name, so it is restricted to a path-safe form:
/// a letter or digit followed by up to 31 letters, digits, '_' or '-', and no Windows device name.
/// </summary>
public sealed record TenantId
{
    /// <summary>Resource key of the message for an invalid value.</summary>
    public const string InvalidMessageKey = "Value_TenantIdInvalid";

    private const int MaxLength = 32;

    private static readonly HashSet<string> ReservedDeviceNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM0", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT0", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    private TenantId(string value) => Value = value;

    /// <summary>Gets the tenant code as written in the configuration.</summary>
    public string Value { get; }

    /// <summary>Creates a tenant ID if <paramref name="input"/> is path-safe.</summary>
    /// <param name="input">The raw input. White space is not trimmed: a tenant code never contains it.</param>
    /// <returns>The tenant ID, or an <see cref="ErrorKind.Invalid"/> error.</returns>
    public static Result<TenantId> TryCreate(string? input)
    {
        var value = input ?? string.Empty;
        return IsValid(value)
            ? new TenantId(value)
            : OperationError.Create(ErrorKind.Invalid, InvalidMessageKey, value);
    }

    /// <summary>Tenant IDs are compared case-insensitively because folder names on Windows are.</summary>
    /// <param name="other">The other tenant ID.</param>
    /// <returns><see langword="true"/> if both denote the same tenant.</returns>
    public bool Equals(TenantId? other) =>
        other is not null && string.Equals(Value, other.Value, StringComparison.OrdinalIgnoreCase);

    /// <inheritdoc/>
    public override int GetHashCode() => StringComparer.OrdinalIgnoreCase.GetHashCode(Value);

    /// <inheritdoc/>
    public override string ToString() => Value;

    private static bool IsValid(string value) =>
        value.Length is > 0 and <= MaxLength
        && char.IsAsciiLetterOrDigit(value[0])
        && value.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-')
        && !ReservedDeviceNames.Contains(value);
}

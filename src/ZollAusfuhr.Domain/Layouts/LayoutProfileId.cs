using ZollAusfuhr.Domain.Common;

namespace ZollAusfuhr.Domain.Layouts;

/// <summary>
/// Name of a layout profile. It is used as a file name, so it is restricted to a path-safe form:
/// a letter or digit followed by up to 63 letters, digits, '_' or '-'.
/// </summary>
public sealed record LayoutProfileId
{
    /// <summary>Resource key of the message for an invalid value.</summary>
    public const string InvalidMessageKey = "Value_LayoutProfileIdInvalid";

    private const int MaxLength = 64;

    private LayoutProfileId(string value) => Value = value;

    /// <summary>Gets the profile name as written in the configuration.</summary>
    public string Value { get; }

    /// <summary>Creates a profile ID if <paramref name="input"/> is path-safe.</summary>
    /// <param name="input">The raw input; white space is not trimmed.</param>
    /// <returns>The profile ID, or an <see cref="ErrorKind.Invalid"/> error.</returns>
    public static Result<LayoutProfileId> TryCreate(string? input)
    {
        var value = input ?? string.Empty;
        var valid = value.Length is > 0 and <= MaxLength
            && char.IsAsciiLetterOrDigit(value[0])
            && value.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-');
        return valid
            ? new LayoutProfileId(value)
            : OperationError.Create(ErrorKind.Invalid, InvalidMessageKey, value);
    }

    /// <summary>Profile IDs are compared case-insensitively because file names on Windows are.</summary>
    /// <param name="other">The other profile ID.</param>
    /// <returns><see langword="true"/> if both denote the same profile.</returns>
    public bool Equals(LayoutProfileId? other) =>
        other is not null && string.Equals(Value, other.Value, StringComparison.OrdinalIgnoreCase);

    /// <inheritdoc/>
    public override int GetHashCode() => StringComparer.OrdinalIgnoreCase.GetHashCode(Value);

    /// <inheritdoc/>
    public override string ToString() => Value;
}

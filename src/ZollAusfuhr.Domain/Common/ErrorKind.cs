namespace ZollAusfuhr.Domain.Common;

/// <summary>Category of an expected operation failure.</summary>
public enum ErrorKind
{
    /// <summary>The input does not have the required format or content.</summary>
    Invalid = 0,

    /// <summary>The requested item does not exist.</summary>
    NotFound = 1,

    /// <summary>The item was changed by someone else since it was read.</summary>
    Conflict = 2,

    /// <summary>The item is locked by another process.</summary>
    Locked = 3,

    /// <summary>The item exceeds a configured size or count limit.</summary>
    TooLarge = 4,

    /// <summary>The item uses a format or version that is not supported.</summary>
    Unsupported = 5,

    /// <summary>Reading or writing failed for a technical reason.</summary>
    StorageFailure = 6,
}

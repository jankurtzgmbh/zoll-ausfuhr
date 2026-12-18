namespace ZollAusfuhr.Domain.Common;

/// <summary>An expected failure of an operation (not a business validation issue).</summary>
/// <param name="Kind">The category of the failure.</param>
/// <param name="MessageKey">The resource key of the German user message.</param>
/// <param name="Arguments">Values inserted into the message, in order.</param>
public sealed record OperationError(ErrorKind Kind, string MessageKey, IReadOnlyList<string> Arguments)
{
    /// <summary>Creates an error with message arguments.</summary>
    /// <param name="kind">The category of the failure.</param>
    /// <param name="messageKey">The resource key of the German user message.</param>
    /// <param name="arguments">Values inserted into the message, in order.</param>
    /// <returns>The error.</returns>
    public static OperationError Create(ErrorKind kind, string messageKey, params string[] arguments) =>
        new(kind, messageKey, arguments);
}

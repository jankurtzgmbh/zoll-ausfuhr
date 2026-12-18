namespace ZollAusfuhr.Domain.Common;

/// <summary>An expected failure of an operation (not a business validation issue).</summary>
/// <param name="Kind">The category of the failure.</param>
/// <param name="MessageKey">The resource key of the German user message.</param>
/// <param name="Arguments">Values inserted into the message, in order: text, whole numbers, <see cref="decimal"/> or
/// <see cref="DateOnly"/>. They stay typed; the message catalogue formats them for display (German format).</param>
public sealed record OperationError(ErrorKind Kind, string MessageKey, IReadOnlyList<object> Arguments)
{
    /// <summary>
    /// Gets technical details for logs and diagnostics (exception text, field path). Never part of the user message.
    /// </summary>
    public string? Detail { get; init; }

    /// <summary>Creates an error with message arguments.</summary>
    /// <param name="kind">The category of the failure.</param>
    /// <param name="messageKey">The resource key of the German user message.</param>
    /// <param name="arguments">Values inserted into the message, in order.</param>
    /// <returns>The error.</returns>
    public static OperationError Create(ErrorKind kind, string messageKey, params object[] arguments) =>
        new(kind, messageKey, arguments);
}

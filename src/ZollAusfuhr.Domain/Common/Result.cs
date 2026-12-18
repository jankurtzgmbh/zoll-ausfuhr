namespace ZollAusfuhr.Domain.Common;

/// <summary>Outcome of an operation without a return value.</summary>
public sealed class Result
{
    private static readonly Result SuccessInstance = new(null);

    private Result(OperationError? error) => Error = error;

    /// <summary>Gets the error, or <see langword="null"/> when the operation succeeded.</summary>
    public OperationError? Error { get; }

    /// <summary>Gets a value indicating whether the operation succeeded.</summary>
    public bool IsSuccess => Error is null;

    /// <summary>Gets the successful result.</summary>
    public static Result Success => SuccessInstance;

    /// <summary>Creates a failed result.</summary>
    /// <param name="error">The reason of the failure.</param>
    /// <returns>The failed result.</returns>
    public static Result Failure(OperationError error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new Result(error);
    }

    /// <summary>Creates a successful result with a value.</summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="value">The value.</param>
    /// <returns>The successful result.</returns>
    public static Result<T> Ok<T>(T value) => value;

    /// <summary>Creates a failed result for an operation that returns a value.</summary>
    /// <typeparam name="T">The type of the value.</typeparam>
    /// <param name="error">The reason of the failure.</param>
    /// <returns>The failed result.</returns>
    public static Result<T> Fail<T>(OperationError error) => error;

    /// <summary>Converts an error into a failed result.</summary>
    /// <param name="error">The reason of the failure.</param>
    public static implicit operator Result(OperationError error) => Failure(error);
}

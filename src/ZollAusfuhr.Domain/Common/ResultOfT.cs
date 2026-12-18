namespace ZollAusfuhr.Domain.Common;

/// <summary>Outcome of an operation that returns a value on success.</summary>
/// <typeparam name="T">The type of the value.</typeparam>
public sealed class Result<T>
{
    private readonly T? _value;

    private Result(T? value, OperationError? error)
    {
        _value = value;
        Error = error;
    }

    /// <summary>Gets the error, or <see langword="null"/> when the operation succeeded.</summary>
    public OperationError? Error { get; }

    /// <summary>Gets a value indicating whether the operation succeeded.</summary>
    public bool IsSuccess => Error is null;

    /// <summary>Gets the value of a successful result.</summary>
    /// <exception cref="InvalidOperationException">The result is a failure.</exception>
    public T Value => IsSuccess
        ? _value!
        : throw new InvalidOperationException("A failed result has no value; check IsSuccess first.");

    /// <summary>Converts a value into a successful result.</summary>
    /// <param name="value">The value.</param>
    public static implicit operator Result<T>(T value) => new(value, null);

    /// <summary>Converts an error into a failed result.</summary>
    /// <param name="error">The reason of the failure.</param>
    public static implicit operator Result<T>(OperationError error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new Result<T>(default, error);
    }
}

namespace SearchEngine.Domain.Common;

/// <summary>
/// Represents a successful or failed operation that returns a value when successful.
/// </summary>
public sealed class Result<T> : Result
{
    private readonly T? _value;

    internal Result(T? value, bool isSuccess, Error error)
        : base(isSuccess, error)
    {
        _value = value;
    }

    /// <summary>Gets the operation value when the result is successful.</summary>
    public T Value => IsSuccess
        ? _value!
        : throw new InvalidOperationException("Cannot access Value for a failed result.");
}

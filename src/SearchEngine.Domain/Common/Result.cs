namespace SearchEngine.Domain.Common;

/// <summary>
/// Represents a successful or failed operation that does not return a value.
/// </summary>
public class Result
{
    private static readonly Error None = new("none", string.Empty, ErrorType.Unexpected);

    private protected Result(bool isSuccess, Error error)
    {
        IsSuccess = isSuccess;
        Error = error;
    }

    /// <summary>Gets a value indicating whether the operation succeeded.</summary>
    public bool IsSuccess { get; }

    /// <summary>Gets a value indicating whether the operation failed.</summary>
    public bool IsFailure => !IsSuccess;

    /// <summary>Gets the error for failed results.</summary>
    public Error Error { get; }

    /// <summary>Creates a successful result.</summary>
    public static Result Success() => new(true, None);

    /// <summary>Creates a successful result with a value.</summary>
    public static Result<T> Success<T>(T value) => new(value, true, None);

    /// <summary>Creates a failed result.</summary>
    public static Result Failure(Error error) => new(false, error);

    /// <summary>Creates a failed result with a typed value contract.</summary>
    public static Result<T> Failure<T>(Error error) => new(default, false, error);
}

namespace SearchEngine.Domain.Common;

/// <summary>
/// Describes a failure without using exceptions for expected application control flow.
/// </summary>
public sealed class Error
{
    /// <summary>Creates an application error.</summary>
    public Error(string code, string message, ErrorType type)
    {
        Code = code;
        Message = message;
        Type = type;
    }

    /// <summary>Gets the machine-readable error code.</summary>
    public string Code { get; }

    /// <summary>Gets the human-readable error message.</summary>
    public string Message { get; }

    /// <summary>Gets the error category.</summary>
    public ErrorType Type { get; }
}

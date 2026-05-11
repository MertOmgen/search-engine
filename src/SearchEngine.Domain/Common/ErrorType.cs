namespace SearchEngine.Domain.Common;

/// <summary>
/// Identifies the category of an application error so API responses can be mapped consistently.
/// </summary>
public enum ErrorType
{
    /// <summary>Input validation failed.</summary>
    Validation,

    /// <summary>The requested resource was not found.</summary>
    NotFound,

    /// <summary>An upstream provider could not serve the request.</summary>
    ProviderUnavailable,

    /// <summary>A configured rate limit rejected the request.</summary>
    RateLimited,

    /// <summary>A provider payload could not be parsed.</summary>
    ParseFailure,

    /// <summary>Persistence failed while writing or reading data.</summary>
    PersistenceFailure,

    /// <summary>An AI provider failed or timed out.</summary>
    AiProviderFailure,

    /// <summary>An unexpected failure occurred.</summary>
    Unexpected
}

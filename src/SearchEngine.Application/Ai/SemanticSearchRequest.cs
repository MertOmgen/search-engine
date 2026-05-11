namespace SearchEngine.Application.Ai;

/// <summary>
/// Represents a manual semantic search request.
/// </summary>
public sealed record SemanticSearchRequest(
    string Query,
    int? Take);

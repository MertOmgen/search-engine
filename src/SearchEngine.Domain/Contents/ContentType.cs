namespace SearchEngine.Domain.Contents;

/// <summary>
/// Defines the supported content types from provider feeds.
/// </summary>
public enum ContentType
{
    /// <summary>Video content with view and like metrics.</summary>
    Video,

    /// <summary>Article content with reading-time, reaction, and comment metrics.</summary>
    Article
}

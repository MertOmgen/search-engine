namespace SearchEngine.Domain.Contents;

/// <summary>
/// Defines the supported content types from provider feeds.
/// </summary>
public enum ContentType
{
    /// <summary>Video content with view and like metrics.</summary>
    Video,

    /// <summary>Text content with reading-time and reaction metrics.</summary>
    Text
}

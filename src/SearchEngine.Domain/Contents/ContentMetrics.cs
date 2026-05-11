namespace SearchEngine.Domain.Contents;

/// <summary>
/// Stores provider metrics used by the scoring formula.
/// </summary>
public sealed class ContentMetrics
{
    private ContentMetrics()
    {
    }

    /// <summary>Creates content metrics from provider data.</summary>
    public ContentMetrics(long views, long likes, int readingTime, long reactions)
    {
        Views = views;
        Likes = likes;
        ReadingTime = readingTime;
        Reactions = reactions;
    }

    /// <summary>Gets the video view count.</summary>
    public long Views { get; private set; }

    /// <summary>Gets the video like count.</summary>
    public long Likes { get; private set; }

    /// <summary>Gets the text reading time in minutes.</summary>
    public int ReadingTime { get; private set; }

    /// <summary>Gets the text reaction count.</summary>
    public long Reactions { get; private set; }
}

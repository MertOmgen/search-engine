namespace SearchEngine.Domain.Contents;

/// <summary>
/// Stores provider metrics used by the scoring formula and provider popularity signals.
/// </summary>
public sealed class ContentMetrics
{
    private ContentMetrics()
    {
    }

    /// <summary>Creates content metrics from provider data.</summary>
    public ContentMetrics(long views, long likes, int readingTime, long reactions, long comments = 0)
    {
        Views = views;
        Likes = likes;
        ReadingTime = readingTime;
        Reactions = reactions;
        Comments = comments;
    }

    /// <summary>Gets the video view count.</summary>
    public long Views { get; private set; }

    /// <summary>Gets the video like count.</summary>
    public long Likes { get; private set; }

    /// <summary>Gets the article reading time in minutes.</summary>
    public int ReadingTime { get; private set; }

    /// <summary>Gets the article reaction count.</summary>
    public long Reactions { get; private set; }

    /// <summary>Gets the article comment count.</summary>
    public long Comments { get; private set; }
}

namespace SearchEngine.Infrastructure.Providers;

/// <summary>
/// Describes a default provider that should exist before synchronization starts.
/// </summary>
public sealed record DefaultProviderDefinition(string Name, string Code, string BaseUrl)
{
    /// <summary>Gets the default JSON provider definition from the case-study dataset.</summary>
    public static DefaultProviderDefinition Json { get; } = new(
        "JSON Provider",
        "json-provider",
        "https://raw.githubusercontent.com/WEG-Technology/mock/refs/heads/main/v2/provider1");

    /// <summary>Gets the default XML provider definition from the case-study dataset.</summary>
    public static DefaultProviderDefinition Xml { get; } = new(
        "XML Provider",
        "xml-provider",
        "https://raw.githubusercontent.com/WEG-Technology/mock/refs/heads/main/v2/provider2");

    /// <summary>Gets every provider required by the default case-study setup.</summary>
    public static IReadOnlyList<DefaultProviderDefinition> All { get; } = [Json, Xml];
}

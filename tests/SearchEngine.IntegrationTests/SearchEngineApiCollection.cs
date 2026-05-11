namespace SearchEngine.IntegrationTests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class SearchEngineApiCollection : ICollectionFixture<SearchEngineApiFactory>
{
    public const string Name = "SearchEngineApi";
}

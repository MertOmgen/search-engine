using FluentAssertions;
using SearchEngine.Api.Pages.Dashboard;
using SearchEngine.Application.Contents;
using SearchEngine.Domain.Common;

namespace SearchEngine.UnitTests.Api;

public sealed class DashboardIndexModelTests
{
    [Fact]
    public async Task OnGetAsync_ShouldRequestThreeItemsPerDashboardPageWhenSearching()
    {
        var searchService = new CapturingContentSearchService();
        var model = new IndexModel(searchService)
        {
            Query = "architecture",
            Type = "article",
            SortBy = "finalScore",
            SortDirection = "desc",
            PageNumber = 2
        };

        await model.OnGetAsync(CancellationToken.None);

        searchService.Requests.Should().Contain(request => request.PageSize == 3 && request.Page == 2 && request.Query == "architecture");
    }

    [Fact]
    public async Task OnGetAsync_ShouldDerivePopularTagsFromMostPopularContent()
    {
        var searchService = new CapturingContentSearchService();
        searchService.QueueResult(new PagedResult<SearchContentDto>(
            [
                CreateDto("popular-1", "Docker", ["devops, kubernetes", "containers"]),
                CreateDto("popular-2", "Go", ["programming", "advanced"]),
                CreateDto("popular-3", "Architecture", ["architecture", "programming"])
            ],
            1,
            5,
            3));
        var model = new IndexModel(searchService);

        await model.OnGetAsync(CancellationToken.None);

        model.PopularTags.Should().Equal("programming", "advanced", "architecture", "containers", "devops", "kubernetes");
        model.Results.Items.Should().BeEmpty();
    }

    private sealed class CapturingContentSearchService : IContentSearchService
    {
        private readonly Queue<PagedResult<SearchContentDto>> _queuedResults = new();

        public List<SearchContentsRequest> Requests { get; } = [];

        public void QueueResult(PagedResult<SearchContentDto> result)
        {
            _queuedResults.Enqueue(result);
        }

        public Task<Result<PagedResult<SearchContentDto>>> SearchAsync(SearchContentsRequest request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            var result = _queuedResults.Count > 0
                ? _queuedResults.Dequeue()
                : new PagedResult<SearchContentDto>([], request.Page, request.PageSize, 0);

            return Task.FromResult(Result.Success(result));
        }
    }

    private static SearchContentDto CreateDto(string externalId, string title, IReadOnlyList<string> tags)
    {
        return new SearchContentDto(
            Guid.NewGuid(),
            "json-provider",
            externalId,
            title,
            "video",
            10m,
            DateTimeOffset.UtcNow,
            tags);
    }
}

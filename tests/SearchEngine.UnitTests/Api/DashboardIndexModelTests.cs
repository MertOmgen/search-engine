using FluentAssertions;
using SearchEngine.Api.Pages.Dashboard;
using SearchEngine.Application.Contents;
using SearchEngine.Domain.Common;

namespace SearchEngine.UnitTests.Api;

public sealed class DashboardIndexModelTests
{
    [Fact]
    public async Task OnGetAsync_ShouldRequestFiveItemsPerDashboardPage()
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

        searchService.LastRequest.Should().NotBeNull();
        searchService.LastRequest!.PageSize.Should().Be(5);
        searchService.LastRequest.Page.Should().Be(2);
    }

    private sealed class CapturingContentSearchService : IContentSearchService
    {
        public SearchContentsRequest? LastRequest { get; private set; }

        public Task<Result<PagedResult<SearchContentDto>>> SearchAsync(SearchContentsRequest request, CancellationToken cancellationToken)
        {
            LastRequest = request;
            return Task.FromResult(Result.Success(new PagedResult<SearchContentDto>([], request.Page, request.PageSize, 0)));
        }
    }
}

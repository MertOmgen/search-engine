using FluentAssertions;
using SearchEngine.Domain.Providers;

namespace SearchEngine.UnitTests.Domain.Providers;

public sealed class ProviderSyncRunTests
{
    [Fact]
    public void Complete_ShouldMarkRunAsCompletedWithCounts()
    {
        var run = new ProviderSyncRun(Guid.NewGuid());

        run.Complete(totalItems: 10, succeededItems: 8, failedItems: 2);

        run.Status.Should().Be(ProviderSyncStatus.Completed);
        run.TotalItems.Should().Be(10);
        run.SucceededItems.Should().Be(8);
        run.FailedItems.Should().Be(2);
        run.CompletedAt.Should().NotBeNull();
        run.ErrorMessage.Should().BeNull();
    }

    [Fact]
    public void Fail_ShouldMarkRunAsFailedWithErrorMessage()
    {
        var run = new ProviderSyncRun(Guid.NewGuid());

        run.Fail("Provider returned invalid XML.", totalItems: 5, succeededItems: 3, failedItems: 2);

        run.Status.Should().Be(ProviderSyncStatus.Failed);
        run.TotalItems.Should().Be(5);
        run.SucceededItems.Should().Be(3);
        run.FailedItems.Should().Be(2);
        run.CompletedAt.Should().NotBeNull();
        run.ErrorMessage.Should().Be("Provider returned invalid XML.");
    }
}

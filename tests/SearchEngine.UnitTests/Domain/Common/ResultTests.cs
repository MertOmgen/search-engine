using FluentAssertions;
using SearchEngine.Domain.Common;

namespace SearchEngine.UnitTests.Domain.Common;

public sealed class ResultTests
{
    [Fact]
    public void Success_ShouldExposeValue()
    {
        var result = Result.Success(42);

        result.IsSuccess.Should().BeTrue();
        result.IsFailure.Should().BeFalse();
        result.Value.Should().Be(42);
    }

    [Fact]
    public void Failure_ShouldExposeError()
    {
        var error = new Error("provider.unavailable", "Provider is unavailable.", ErrorType.ProviderUnavailable);

        var result = Result.Failure<int>(error);

        result.IsFailure.Should().BeTrue();
        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Be(error);
    }
}

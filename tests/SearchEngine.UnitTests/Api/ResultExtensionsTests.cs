using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using SearchEngine.Api.Common;
using SearchEngine.Domain.Common;

namespace SearchEngine.UnitTests.Api;

public sealed class ResultExtensionsTests
{
    [Theory]
    [InlineData(ErrorType.Validation, 400)]
    [InlineData(ErrorType.NotFound, 404)]
    [InlineData(ErrorType.RateLimited, 429)]
    [InlineData(ErrorType.ProviderUnavailable, 503)]
    [InlineData(ErrorType.Unexpected, 500)]
    public void ToActionResult_ShouldMapErrorTypeToHttpStatus(ErrorType errorType, int expectedStatusCode)
    {
        var controller = new TestController();
        var result = Result.Failure<string>(new Error("test.error", "Test error.", errorType));

        var actionResult = result.ToActionResult(controller);

        var objectResult = actionResult.Result.Should().BeAssignableTo<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(expectedStatusCode);
        objectResult.Value.Should().BeOfType<ProblemDetails>();
    }

    [Fact]
    public void ToActionResult_ShouldReturnOkForSuccess()
    {
        var controller = new TestController();
        var result = Result.Success("ok");

        var actionResult = result.ToActionResult(controller);

        var okResult = actionResult.Result.Should().BeOfType<OkObjectResult>().Subject;
        okResult.Value.Should().Be("ok");
    }

    private sealed class TestController : ControllerBase
    {
    }
}

using Dteam.Shared.Http;
using Dteam.Shared.Results;
using Microsoft.AspNetCore.Http.HttpResults;
using Shouldly;

namespace Dteam.Integration.Tests.Api;

public sealed class ResultExtensionsTests
{
    [Theory]
    [InlineData(ErrorType.Validation, 400, "Bad Request")]
    [InlineData(ErrorType.Unauthorized, 401, "Unauthorized")]
    [InlineData(ErrorType.Forbidden, 403, "Forbidden")]
    [InlineData(ErrorType.NotFound, 404, "Not Found")]
    [InlineData(ErrorType.Conflict, 409, "Conflict")]
    [InlineData(ErrorType.Failure, 500, "Internal Server Error")]
    public void ToProblemDetails_ShouldMapErrorTypeToRfc7807StatusAndErrorCode(
        ErrorType errorType,
        int expectedStatus,
        string expectedTitle)
    {
        var error = new Error("TAX.UNIT.RULE", "Rule violation.", errorType);
        var result = Result.Failure(error);

        ProblemHttpResult httpResult = result.ToProblemDetails().ShouldBeOfType<ProblemHttpResult>();
        httpResult.StatusCode.ShouldBe(expectedStatus);
        httpResult.ProblemDetails.Title.ShouldBe(expectedTitle);
        httpResult.ProblemDetails.Detail.ShouldBe("Rule violation.");
        httpResult.ProblemDetails.Extensions["errorCode"].ShouldBe("TAX.UNIT.RULE");
    }

    [Fact]
    public void ToProblemDetails_ShouldThrowWhenResultIsSuccess()
    {
        var ok = Result.Success();
        Should.Throw<InvalidOperationException>(() => ok.ToProblemDetails());
    }
}

using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace SkApiDotnetAspnet.Api.Web;

/// <summary>RFC 9457 problem details for the exceptions the API maps (422, 503) and for everything else (500, no details).</summary>
internal sealed partial class ProblemHandler(IProblemDetailsService problems, ILogger<ProblemHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (status, detail) = exception switch
        {
            InvalidLimitException e => (StatusCodes.Status422UnprocessableEntity, $"invalid: limit ({e.Message})"),
            DatabaseUnavailableException => (StatusCodes.Status503ServiceUnavailable, "the database is not reachable"),
            _ => (StatusCodes.Status500InternalServerError, (string?)null),
        };
        if (status == StatusCodes.Status503ServiceUnavailable)
        {
            LogUnavailable(logger, httpContext.Request.Path, exception);
        }
        else if (status == StatusCodes.Status500InternalServerError)
        {
            LogUnexpected(logger, httpContext.Request.Path, exception);
        }
        httpContext.Response.StatusCode = status;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = status,
                Type = $"https://httpstatuses.io/{status}",
                Title = ReasonPhrase(status),
                Detail = detail,
                Instance = httpContext.Request.Path,
            },
        }).ConfigureAwait(false);
    }

    internal static string ReasonPhrase(int status) =>
        Microsoft.AspNetCore.WebUtilities.ReasonPhrases.GetReasonPhrase(status);

    [LoggerMessage(Level = LogLevel.Warning, Message = "database unavailable on {Path}")]
    private static partial void LogUnavailable(ILogger logger, string path, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "unhandled error on {Path}")]
    private static partial void LogUnexpected(ILogger logger, string path, Exception exception);
}

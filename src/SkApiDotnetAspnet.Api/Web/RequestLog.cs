using System.Diagnostics;

namespace SkApiDotnetAspnet.Api.Web;

/// <summary>Takes or generates <c>X-Request-ID</c>, returns it, and logs one line per request.</summary>
internal static partial class RequestLog
{
    public const string Header = "X-Request-ID";

    public static IApplicationBuilder UseRequestLog(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            var logger = context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("access");
            var id = context.Request.Headers[Header].ToString();
            if (string.IsNullOrWhiteSpace(id))
            {
                id = Guid.NewGuid().ToString("N");
            }
            context.Response.Headers[Header] = id;
            var started = Stopwatch.GetTimestamp();
            using (logger.BeginScope(new Dictionary<string, object> { ["request_id"] = id }))
            {
                try
                {
                    await next(context).ConfigureAwait(false);
                }
                finally
                {
                    if (logger.IsEnabled(LogLevel.Information))
                    {
                        var path = context.Request.Path.ToString();
                        var elapsed = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
                        Access(logger, context.Request.Method, path, context.Response.StatusCode, elapsed, id);
                    }
                }
            }
        });

    [LoggerMessage(Level = LogLevel.Information, Message = "request {Method} {Path} {Status} {DurationMs} {RequestId}")]
    private static partial void Access(ILogger logger, string method, string path, int status, double durationMs, string requestId);
}

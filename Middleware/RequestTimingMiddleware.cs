using System.Diagnostics;

namespace musafir.Middleware;

/// <summary>
/// Custom middleware #1. Times every request that reaches it, writes one log line
/// ("GET /Trips/Cities -> 200 in 12 ms") and adds an X-Response-Time-ms response header.
/// Requests slower than <see cref="SlowRequestMs"/> are logged as warnings.
/// Placed after UseStaticFiles so css/js/image requests do not flood the log.
/// </summary>
public sealed class RequestTimingMiddleware
{
    public const int SlowRequestMs = 1000;
    public const string HeaderName = "X-Response-Time-ms";

    private readonly RequestDelegate _next;
    private readonly ILogger<RequestTimingMiddleware> _logger;

    public RequestTimingMiddleware(RequestDelegate next, ILogger<RequestTimingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var stopwatch = Stopwatch.StartNew();

        // Headers cannot change once the response starts, so add ours at the last moment before that.
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = stopwatch.ElapsedMilliseconds.ToString();
            return Task.CompletedTask;
        });

        var failed = false;
        try
        {
            await _next(context);          // run the rest of the pipeline
        }
        catch
        {
            failed = true;                 // the exception handler upstream will turn this into a 500
            throw;
        }
        finally
        {
            stopwatch.Stop();
            var status = failed ? StatusCodes.Status500InternalServerError : context.Response.StatusCode;
            var level = failed || stopwatch.ElapsedMilliseconds >= SlowRequestMs ? LogLevel.Warning : LogLevel.Information;
            _logger.Log(level, "{Method} {Path} -> {StatusCode} in {Elapsed} ms",
                context.Request.Method, context.Request.Path.Value, status, stopwatch.ElapsedMilliseconds);
        }
    }
}

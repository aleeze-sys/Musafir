using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Logging;
using musafir.Middleware;

namespace musafir.Tests;

public class MiddlewareTests
{
    // A logger that remembers what it was asked to write, so tests can read it back.
    private sealed class ListLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = new();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, formatter(state, exception)));
    }

    // DefaultHttpContext ignores OnStarting callbacks; this feature keeps them so a test can fire them by hand.
    private sealed class CapturingResponseFeature : HttpResponseFeature
    {
        private readonly List<Func<Task>> _callbacks = new();
        public override void OnStarting(Func<object, Task> callback, object state) => _callbacks.Add(() => callback(state));
        public async Task FireAsync() { foreach (var cb in _callbacks) await cb(); }
    }

    private static DefaultHttpContext NewContext(string method = "GET", string path = "/Trips/Cities")
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Request.Path = path;
        return context;
    }

    // ---------- SecurityHeadersMiddleware ----------

    [Fact]
    public async Task SecurityHeaders_AddsTheFourHeaders_AndCallsNext()
    {
        var calls = 0;
        var middleware = new SecurityHeadersMiddleware(_ => { calls++; return Task.CompletedTask; });
        var context = NewContext();

        await middleware.InvokeAsync(context);

        Assert.Equal(1, calls);
        var h = context.Response.Headers;
        Assert.Equal("nosniff", h["X-Content-Type-Options"].ToString());
        Assert.Equal("SAMEORIGIN", h["X-Frame-Options"].ToString());
        Assert.Equal("strict-origin-when-cross-origin", h["Referrer-Policy"].ToString());
        Assert.Equal("camera=(), microphone=()", h["Permissions-Policy"].ToString());
    }

    [Fact]
    public async Task SecurityHeaders_AreSetBeforeTheRestOfThePipelineRuns()
    {
        string? seenByNext = null;
        var context = NewContext();
        var middleware = new SecurityHeadersMiddleware(ctx =>
        {
            seenByNext = ctx.Response.Headers["X-Content-Type-Options"].ToString();
            return Task.CompletedTask;
        });

        await middleware.InvokeAsync(context);

        Assert.Equal("nosniff", seenByNext);
    }

    // ---------- RequestTimingMiddleware ----------

    [Fact]
    public async Task Timing_LogsMethodPathAndStatus_AndCallsNext()
    {
        var logger = new ListLogger<RequestTimingMiddleware>();
        var calls = 0;
        var middleware = new RequestTimingMiddleware(ctx => { calls++; ctx.Response.StatusCode = 200; return Task.CompletedTask; }, logger);

        await middleware.InvokeAsync(NewContext("GET", "/Trips/Cities"));

        Assert.Equal(1, calls);
        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Information, entry.Level);
        Assert.Contains("GET", entry.Message);
        Assert.Contains("/Trips/Cities", entry.Message);
        Assert.Contains("200", entry.Message);
    }

    [Fact]
    public async Task Timing_LogsTheStatusTheLaterMiddlewareChose()
    {
        var logger = new ListLogger<RequestTimingMiddleware>();
        var middleware = new RequestTimingMiddleware(ctx => { ctx.Response.StatusCode = 404; return Task.CompletedTask; }, logger);

        await middleware.InvokeAsync(NewContext("POST", "/Trips/Delete"));

        Assert.Contains("POST", logger.Entries[0].Message);
        Assert.Contains("404", logger.Entries[0].Message);
    }

    [Fact]
    public async Task Timing_AddsAResponseTimeHeader_WhenTheResponseStarts()
    {
        var feature = new CapturingResponseFeature();
        var context = NewContext();
        context.Features.Set<IHttpResponseFeature>(feature);
        var middleware = new RequestTimingMiddleware(_ => Task.CompletedTask, new ListLogger<RequestTimingMiddleware>());

        await middleware.InvokeAsync(context);
        await feature.FireAsync();                      // what the server does just before sending headers

        Assert.True(context.Response.Headers.ContainsKey(RequestTimingMiddleware.HeaderName));
        Assert.True(long.TryParse(context.Response.Headers[RequestTimingMiddleware.HeaderName], out var ms));
        Assert.True(ms >= 0);
    }

    [Fact]
    public async Task Timing_WhenNextThrows_LogsAWarningWith500_AndRethrows()
    {
        var logger = new ListLogger<RequestTimingMiddleware>();
        var middleware = new RequestTimingMiddleware(_ => throw new InvalidOperationException("boom"), logger);

        await Assert.ThrowsAsync<InvalidOperationException>(() => middleware.InvokeAsync(NewContext("GET", "/Trips/Plan")));

        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Contains("500", entry.Message);
    }

    [Fact]
    public async Task Timing_SlowRequest_IsLoggedAsAWarning()
    {
        var logger = new ListLogger<RequestTimingMiddleware>();
        var middleware = new RequestTimingMiddleware(async _ => await Task.Delay(RequestTimingMiddleware.SlowRequestMs + 100), logger);

        await middleware.InvokeAsync(NewContext());

        Assert.Equal(LogLevel.Warning, Assert.Single(logger.Entries).Level);
    }

    // ---------- both together, in the order Program.cs uses ----------

    [Fact]
    public async Task BothMiddleware_WorkTogetherInAPipeline()
    {
        var logger = new ListLogger<RequestTimingMiddleware>();
        var pipeline = new SecurityHeadersMiddleware(
            ctx => new RequestTimingMiddleware(c => { c.Response.StatusCode = 200; return Task.CompletedTask; }, logger).InvokeAsync(ctx));
        var context = NewContext();

        await pipeline.InvokeAsync(context);

        Assert.Equal("nosniff", context.Response.Headers["X-Content-Type-Options"].ToString());
        Assert.Single(logger.Entries);
    }
}

namespace musafir.Middleware;

/// <summary>
/// Custom middleware #2. Adds basic browser-protection headers to every response.
/// (No Content-Security-Policy on purpose: the site loads Leaflet, OpenStreetMap tiles and Wikimedia photos.)
/// </summary>
public sealed class SecurityHeadersMiddleware
{
    private readonly RequestDelegate _next;

    public SecurityHeadersMiddleware(RequestDelegate next) => _next = next;

    public Task InvokeAsync(HttpContext context)
    {
        var headers = context.Response.Headers;
        headers["X-Content-Type-Options"] = "nosniff";                          // browser must trust the declared content type
        headers["X-Frame-Options"] = "SAMEORIGIN";                              // other sites cannot embed ours in a frame (clickjacking)
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";         // do not leak full URLs to other sites
        headers["Permissions-Policy"] = "camera=(), microphone=()";             // the app never needs these
        return _next(context);
    }
}

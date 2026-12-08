using System.Diagnostics;

using Microsoft.EntityFrameworkCore;
class RequestLoggingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<RequestLoggingMiddleware> _logger;
    public RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        long startTime = Stopwatch.GetTimestamp();
        await _next(context);
        var elapsed = Stopwatch.GetElapsedTime(startTime).TotalMilliseconds;
        _logger.LogInformation("{Method} {Path} -> {Status} in {Elapsed:0.0}ms", 
            context.Request.Method, context.Request.Path, context.Response.StatusCode, elapsed);
        }
}
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using System.Diagnostics;
using System.Threading.Channels;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Urls") 
    ?? throw new InvalidOperationException("ConnectionStrings:Urls is not configured.");

var before = builder.Services.Count;

builder.Services.AddOpenApi();

builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks()
    .AddDbContextCheck<UrlDb>(
        name: "Url db",
        tags: ["ready"]);
foreach (var d in builder.Services.Skip(before))
    Console.WriteLine($"{d.Lifetime,-10} {d.ServiceType}");

builder.Services.AddSingleton(Channel.CreateBounded<ClickEnqueued>(
    new BoundedChannelOptions(1000) { FullMode = BoundedChannelFullMode.Wait }));

builder.Services.AddHostedService<ClickWorker>();

builder.Services.AddDbContext<UrlDb>(options =>
    options.UseSqlite(connectionString));

var app = builder.Build();

app.UseMiddleware<RequestLoggingMiddleware>();
app.UseExceptionHandler();   // catches unhandled exceptions
app.UseStatusCodePages();   // fills empty 4xx/5xx bodies

using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    try
    {
        var context = services.GetRequiredService<UrlDb>();
        context.Database.Migrate(); // Creates DB and applies all migrations
    }
    catch (Exception ex)
    {
        var logger = services.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "An error occurred while migrating the database.");
        throw;
    }
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
    app.MapGet("/boom", () =>
    {
        throw new Exception();
    });
}

app.MapGet("/", () => {
    return "Hello, World";
});



app.MapPost("/links", async (AddressReq add, UrlDb db) =>
{
    if(!Uri.TryCreate(add.Address, UriKind.Absolute, out var uri))
        return Results.ValidationProblem(new Dictionary<string, string[]>
    {
        ["address"] = ["Please enter a valid address"]
    });
    if(uri.Scheme is not ("http" or "https"))
        return Results.ValidationProblem(new Dictionary<string, string[]>
    {
        ["address"] = ["Only http or https addresses allowed"]
    });
    var hash = TruncatedHasher.GetTruncatedHash(uri.AbsoluteUri);
    var existing = await db.Urls.SingleOrDefaultAsync(u => u.Address == uri.AbsoluteUri);
    var codeExisting = await db.Urls.SingleOrDefaultAsync(u => u.Code == hash);
    if(existing is not null)
    {
        return Results.Ok(existing);
    }
    if(codeExisting is not null)
    {
        return Results.Problem(
            statusCode: StatusCodes.Status409Conflict,
            title: "Code collision",
            detail: "A different address already uses the generated code.");
    }
    Url url = new() { Address = uri.AbsoluteUri, Code = hash };

    db.Urls.Add(url);
    await db.SaveChangesAsync();
    return Results.Created($"/{url.Code}", url);
});

app.MapGet("/{code}", async (string code, UrlDb db, Channel<ClickEnqueued> clicks, ILogger<Program> logger) =>
{
    var result = await db.Urls.SingleOrDefaultAsync(u => u.Code == code);
    if(result is not null)
    {
        if (!clicks.Writer.TryWrite(new ClickEnqueued(result.Id, DateTimeOffset.UtcNow)))
    logger.LogWarning("Click dropped for {UrlId}", result.Id);
        return Results.Redirect(result.Address);
        
    } else
    {
        return Results.NotFound();
    }
});

app.MapGet("links", async (UrlDb db) =>
    await db.Urls.ToListAsync());



// Naive version, renamed slightly
app.MapGet("/links/stat", async (UrlDb db) =>
{
    var links = await db.Urls.ToListAsync();
    var l = new UrlStat[links.Count];
    foreach (var link in links)
    {
        int count = await db.ClickEvents
                        .Where(o => o.UrlId == link.Id)
                        .CountAsync();
        UrlStat stats = new(link.Code, link.Address, count);
        var i = links.IndexOf(link);
        l[i] = stats;
    }
    return l;
});

// More efficient
app.MapGet("/links/stats", async (UrlDb db) =>
{
    var result = await db.Urls
                    .Select(u => new UrlStat(
                        u.Code,
                        u.Address,
                        u.ClickEvents.Count()
                    )).ToListAsync();
    return result;
});

app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready")
});

app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = _ => false
});

app.MapPost("/debug/poison", (Channel<ClickEnqueued> clicks) =>
{
    clicks.Writer.TryWrite(new ClickEnqueued(123_456, DateTimeOffset.UtcNow));
    return Results.Accepted();
});

app.Run();

record AddressReq {public required string Address {get; init;} }
record UrlStat(string Code, string Address, int Clicks);
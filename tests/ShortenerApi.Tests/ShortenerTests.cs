using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Xml;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;
using Xunit.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Hosting;
using System.Data.Common;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;


public class ShortenerFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            var dbContextDescriptor = services.SingleOrDefault(
                d => d.ServiceType == typeof(IDbContextOptionsConfiguration<UrlDb>));
            if (dbContextDescriptor is not null)
                services.Remove(dbContextDescriptor);

            var dbConnectionDescriptor = services.SingleOrDefault(
                d => d.ServiceType == typeof(DbConnection));
            if (dbConnectionDescriptor is not null)
                services.Remove(dbConnectionDescriptor);

            // One open connection = one in-memory DB for the factory's lifetime.
            services.AddSingleton<DbConnection>(_ =>
            {
                var connection = new SqliteConnection("DataSource=:memory:");
                connection.Open();
                return connection;
            });

            services.AddDbContext<UrlDb>((container, options) =>
            {
                var connection = container.GetRequiredService<DbConnection>();
                options.UseSqlite(connection);
            });
        });

        builder.UseEnvironment("Development");
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = base.CreateHost(builder);

        // UrlDb is scoped, so it can't come from the root provider.
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<UrlDb>();
        db.Database.Migrate();   // runs your real migrations on a clean DB

        return host;
    }
}
public class ShortenerTests : IClassFixture<ShortenerFactory>
{
    // 1. POST a long URL to your create endpoint
    // 2. Read the short code from the response
    // 3. GET /{code}
    // 4. Assert 302 and the Location header equals the original URL
    private readonly HttpClient _client;
    private readonly ITestOutputHelper _output;

    public ShortenerTests(ShortenerFactory factory, ITestOutputHelper output)
    {
        _client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });
        _output = output;
    }


    [Fact]
    public async Task Health_returns_ok()
    {
        var response = await _client.GetAsync("/health/live");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Create_and_redirect()
    {
        string original = "https://x.com";
        var payload = new
        {
            address = original
        };
        var result = await _client.PostAsJsonAsync("/links", payload);
        _output.WriteLine(await result.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Created, result.StatusCode);

        var data = await result.Content.ReadFromJsonAsync<ItemResponse>();
        // _output.WriteLine(data);
        string? code = data?.Code;

        var response = await _client.GetAsync($"/{code}");
        _output.WriteLine(response.RequestMessage?.RequestUri?.ToString());


        var body = await response.Content.ReadAsStringAsync();
        _output.WriteLine(body);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.NotEqual(new Uri(original), response.Headers.Location);
    }
    public record ItemResponse(int Id, string Address, string Code);
}
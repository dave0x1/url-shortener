[![CI](https://github.com/dave0x1/url-shortener/actions/workflows/test.yml/badge.svg)](https://github.com/dave0x1/url-shortener/actions/workflows/test.yml)

# URL Shortener

A small URL shortener API built with C# and ASP.NET Core. It creates short codes for links, redirects them, and records click events in the background so redirects stay fast.

**Stack:** .NET 10, ASP.NET Core minimal APIs, EF Core + SQLite, xUnit integration tests, Docker, GitHub Actions.

## About this project

I built this to learn C# and .NET by building something real. I wrote the code myself and used Claude as a reviewer and tutor, asking for help only after trying on my own.

## Run it

Requires Docker with the Compose plugin.

```bash
git clone https://github.com/dave0x1/url-shortener
cd url-shortener
docker compose up --build
```

The API listens on http://localhost:8080. To use another host port: `APP_PORT=9000 docker compose up`.

Data is stored in a Docker volume, so it survives `docker compose down`. `docker compose down -v` deletes it.

## Try it

Health checks:

```bash
curl localhost:8080/health/live     # Expect: Healthy
curl localhost:8080/health/ready    # Expect: Ready
```

Create a link:

```bash
curl -X POST localhost:8080/links \
  -H "Content-Type: application/json" \
  -d '{"address":"https://example.com"}'
```
```json
{"id":1,"address":"https://example.com/","code":"7b8a940","clickEvents":[]}
```

Follow a short link (use the `code` from the response above):

```bash
curl -i localhost:8080/7b8a940      # Expect: a redirect with a Location: header
```

List all links:

```bash
curl localhost:8080/links
```

## Run the tests

Requires the .NET 10 SDK.

```bash
dotnet test
```

The integration tests use `WebApplicationFactory` with an isolated in-memory SQLite database, so they never touch your real data.

## How it's built

```
src/                    API (endpoints, EF Core model, migrations, background worker)
tests/ShortenerApi.Tests/   integration tests
Dockerfile, compose.yaml    container build and local stack
.github/workflows/          CI
```

Design decisions:

- **SQLite on a named volume.** One file, no separate database service, easy to demo. The container writes to `/data`, which is a volume, so data outlives the container. The limit is one app instance per database file.
- **Migrations run at startup.** The app creates its own schema on a clean database. That's fine for a single instance. With several instances you'd run migrations as a separate deploy step. If a migration fails, the app exits instead of serving requests.
- **Clicks are recorded off the request path.** A redirect enqueues a click event on a `Channel<T>`, and a `BackgroundService` writes it to the database, so redirects don't wait on a write.
- **Multi-stage Docker build, non-root user.** The runtime image has no SDK, and the app runs as an unprivileged user that can only write to `/data`.
- **Config through environment variables.** The connection string defaults to `/data/Urls.db` in the image and can be overridden with `ConnectionStrings__Urls`.
- **CI** runs the tests on every push and pull request.

## Limitations

No authentication, no custom codes, no link expiry. SQLite limits this to a single instance.

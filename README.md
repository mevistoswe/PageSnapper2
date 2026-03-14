# PageSnapper

PageSnapper is a standalone website screenshot API built with ASP.NET Core and Playwright.

It captures high-quality screenshots of public web pages and supports desktop/mobile rendering, viewport/full-page capture, optional page cleanup for cookie banners and overlays, API key authentication, caller allowlists, SSRF protection, in-memory caching, retry logic and simple rate limiting.

## Projects

- `src/PageSnapper.Api` — the HTTP API you host in IIS or run locally
- `src/PageSnapper.Cli` — a tiny command-line client that calls the API and saves a PNG

## Features

- `GET /api/screenshot`
- Desktop and mobile modes
- Viewport and full-page capture
- Swagger UI
- Health endpoint at `/health`
- API key support
- Caller allowlist using `Origin`/`Referer`
- SSRF protection for localhost/private networks
- In-memory caching
- Basic rate limiting
- Retry logic for transient Playwright failures
- Optional `clean=true` mode to reduce cookie banners and consent overlays

## API examples

### Health

```bash
curl https://localhost:5001/health --insecure
```

### Screenshot

```bash
curl -H "X-Api-Key: change-me" \
  "https://localhost:5001/api/screenshot?url=https://example.com&mode=desktop&capture=viewport" \
  --output shot.png --insecure

### Clean mode

```bash
curl -H "X-Api-Key: change-me" \
  "https://localhost:5001/api/screenshot?url=https://example.com&mode=mobile&capture=viewport&clean=true" \
  --output clean-mobile.png --insecure
```

### Full page

```bash
curl -H "X-Api-Key: change-me" \
  "https://localhost:5001/api/screenshot?url=https://example.com&mode=desktop&capture=fullpage" \
  --output full.png --insecure
```

## Run locally

From `src/PageSnapper.Api`:

```bash
dotnet restore
dotnet build
dotnet run
```

Open:

- `https://localhost:5001/swagger`
- `https://localhost:5001/health`

## Playwright browser install

PageSnapper needs a Playwright browser installed on the machine.

After build, run:

```bash
playwright install
```

If that command is not on your PATH, try:

```bash
dotnet tool install --global Microsoft.Playwright.CLI
playwright install
```

## IIS deployment

1. Publish the API project:

```bash
dotnet publish src/PageSnapper.Api/PageSnapper.Api.csproj -c Release -o .\publish\PageSnapper.Api
```

2. In IIS, create a new site or application pointing to the published folder.
3. Use an **Application Pool** with **No Managed Code**.
4. Install the **ASP.NET Core Hosting Bundle** on the server if it is not already installed.
5. Make sure Playwright browsers are installed on the server.
6. Edit `appsettings.json` in the published folder and set your API key and allowed caller domains.
7. Browse to `/swagger` and `/health` to confirm it works.

### Example `appsettings.json`

```json
{
  "ScreenshotSecurity": {
    "Enabled": true,
    "ApiKeyHeaderName": "X-Api-Key",
    "ApiKeys": [
      {
        "Name": "prod",
        "Key": "replace-this",
        "Scopes": [ "png" ]
      }
    ],
    "AllowedCallers": [
      "localhost",
      "yourdomain.com",
      "*.yourdomain.com"
    ],
    "HttpsOnly": false,
    "BlockPrivateNetworks": true,
    "RequestsPerMinute": 60
  }
}
```

## Security model

A request is allowed when either:

- it has a valid API key, or
- it comes from a whitelisted caller host in `AllowedCallers`

The target URL is validated to block localhost, loopback, private IP ranges and link-local addresses.

## CLI client

The CLI is just a tiny console app that calls your API and saves the returned PNG.

Example:

```bash
dotnet run --project src/PageSnapper.Cli -- https://example.com shot.png https://localhost:5001 change-me
```

That creates `shot.png` in the current folder.

## Notes

- Full-page screenshots can be large and slower than viewport screenshots.
- `clean=true` improves many pages, but cookie-consent cleanup is heuristic and cannot guarantee perfect results on every site.
- Some modern sites are flaky in headless browsers, so retry logic is built in.
- Caller allowlists usually work for requests made from a page, not for direct typed navigation in the browser address bar.

## License

Choose the license you want before publishing. MIT is usually the easiest choice for portfolio and adoption.

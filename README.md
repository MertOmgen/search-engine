# Search Engine Case Study

.NET 8 ile geliştirilen bu proje, JSON ve XML mock provider kaynaklarından içerik çeker, içerikleri normalize eder, case-study formülüne göre skorlar, PostgreSQL üzerinde saklar ve arama API'leri ile küçük bir Razor Pages dashboard sunar.

Provider item kimliği `ProviderId + ExternalId` olarak ele alınır. Aynı `ExternalId` farklı provider'lardan gelirse ayrı `Content` kayıtları olarak listelenir.

## Tech Stack

- .NET 8, ASP.NET Core Web API, Razor Pages
- EF Core 8, PostgreSQL, Npgsql
- FluentValidation
- `IMemoryCache`
- `IHttpClientFactory`
- `Microsoft.Extensions.AI`
- xUnit, FluentAssertions, WebApplicationFactory, Testcontainers PostgreSQL
- Swagger/OpenAPI

## Architecture

Çözüm Clean Architecture / Hexagonal Architecture çizgisinde modüler monolith olarak ayrıldı:

- `src/SearchEngine.Domain`: Entity, value object, enum, Result Pattern, scoring strategy.
- `src/SearchEngine.Application`: Use-case kontratları, DTO'lar, request modelleri, validation.
- `src/SearchEngine.Infrastructure`: EF Core, PostgreSQL mapping, provider adapter'ları, cache ve AI implementasyonları.
- `src/SearchEngine.Api`: Controller'lar, ProblemDetails mapping, DI composition, Swagger, health check, dashboard.
- `tests/SearchEngine.UnitTests`: Deterministic domain/application testleri.
- `tests/SearchEngine.IntegrationTests`: Servis ve API seviyesinde PostgreSQL/Testcontainers testleri.

## Domain Model

Ana model:

- `Provider`: provider konfigürasyonu ve provider code.
- `Content`: her provider item'ının normalize edilmiş kaydı.
- `ContentMetrics`: video/text metrikleri.
- `ContentScore`: base, freshness, interaction ve final score.
- `ProviderSyncRun`: provider sync audit kaydı.

Database constraints:

- `Provider.Code` unique.
- `Content.ProviderId + Content.ExternalId` unique.
- `ContentMetrics` ve `ContentScore`, `Content` owned type olarak map edilir.

## Design Patterns

- Adapter Pattern: `JsonProviderClient` ve `XmlProviderClient`, farklı payload formatlarını `IContentProviderClient` arkasında normalize eder.
- Strategy Pattern: `VideoScoringStrategy` ve `TextScoringStrategy`, content-type bazlı skor hesaplamasını ayırır.
- Result Pattern: Provider, search, sync, details ve AI akışları beklenen hataları exception yerine `Result<T>` ile döndürür.
- Query Builder / Specification-benzeri yaklaşım: Search filtering, sorting ve pagination kontrollü şekilde compose edilir.
- Options Pattern: Provider base URL ve AI semantic search ayarları configuration üzerinden yönetilir.
- Composition Root: `SearchEngine.Api/Program.cs`, Application kontratlarını Infrastructure implementasyonlarına bağlar.

## Scoring

Final score:

```text
FinalScore = (BaseScore * ContentTypeCoefficient) + FreshnessScore + InteractionScore
```

Video:

```text
BaseScore = views / 1000 + likes / 100
ContentTypeCoefficient = 1.5
InteractionScore = views > 0 ? (likes / views) * 10 : 0
```

Text:

```text
BaseScore = reading_time + reactions / 50
ContentTypeCoefficient = 1.0
InteractionScore = reading_time > 0 ? (reactions / reading_time) * 5 : 0
```

Freshness:

```text
<= 7 days: +5
<= 30 days: +3
<= 90 days: +1
older: +0
```

## Result Pattern

`SearchEngine.Domain.Common` altında:

- `Result`
- `Result<T>`
- `Error`
- `ErrorType`

HTTP mapping:

- `Validation` -> 400
- `NotFound` -> 404
- `RateLimited` -> 429
- `ProviderUnavailable` -> 503
- `AiProviderFailure` -> 503
- diğerleri -> 500

Mapping `src/SearchEngine.Api/Common/ResultExtensions.cs` içinde merkezi tutulur.

## Setup

Prerequisites:

- .NET 8 SDK
- Docker Desktop
- `dotnet-ef` tool

```powershell
dotnet tool install --global dotnet-ef --version 8.*
```

Restore and build:

```powershell
dotnet restore SearchEngine.sln
dotnet build SearchEngine.sln
```

Start PostgreSQL:

```powershell
docker compose up -d
```

Apply EF Core migrations:

```powershell
dotnet ef database update `
  --project src/SearchEngine.Infrastructure/SearchEngine.Infrastructure.csproj `
  --startup-project src/SearchEngine.Api/SearchEngine.Api.csproj
```

Run the API:

```powershell
dotnet run --project src/SearchEngine.Api/SearchEngine.Api.csproj
```

Default URLs are defined by `launchSettings.json`. Swagger is available in Development:

```text
http://localhost:5065/swagger
http://localhost:5065/dashboard
http://localhost:5065/health
```

## Provider Configuration

Migrations seed two active providers:

- `json-provider`
- `xml-provider`

The provider HTTP clients read their base URLs from configuration and call `GET contents`:

```json
{
  "Providers": {
    "Json": {
      "BaseUrl": "http://localhost:5011/"
    },
    "Xml": {
      "BaseUrl": "http://localhost:5012/"
    }
  }
}
```

Environment variable override examples:

```powershell
$env:Providers__Json__BaseUrl="http://localhost:5011/"
$env:Providers__Xml__BaseUrl="http://localhost:5012/"
```

Expected JSON shape:

```json
{
  "items": [
    {
      "id": "video-1",
      "title": "Sample video",
      "description": "Description",
      "type": "video",
      "publishedAt": "2026-05-01T00:00:00Z",
      "views": 1000,
      "likes": 50
    }
  ]
}
```

Expected XML shape:

```xml
<contents>
  <content>
    <id>text-1</id>
    <title>Sample article</title>
    <description>Description</description>
    <type>text</type>
    <publishedAt>2026-05-01T00:00:00Z</publishedAt>
    <readingTime>5</readingTime>
    <reactions>25</reactions>
  </content>
</contents>
```

## API Examples

Trigger provider sync:

```powershell
curl -X POST http://localhost:5065/api/providers/sync
```

Search content:

```powershell
curl "http://localhost:5065/api/contents/search?q=travel&type=video&sortBy=finalScore&sortDirection=desc&page=1&pageSize=10"
```

Get content details:

```powershell
curl "http://localhost:5065/api/contents/{contentId}"
```

List sync runs:

```powershell
curl "http://localhost:5065/api/providers/sync-runs"
```

Dashboard:

```text
http://localhost:5065/dashboard
```

## AI Integration

AI is optional and disabled by default:

```json
{
  "Ai": {
    "SemanticSearch": {
      "Enabled": false,
      "DefaultTake": 5,
      "MaxTake": 20,
      "MaxCandidateCount": 100
    }
  }
}
```

Manual disabled check:

```powershell
curl -X POST http://localhost:5065/api/ai/semantic-search `
  -H "Content-Type: application/json" `
  -d "{\"query\":\"popular recent videos\",\"take\":5}"
```

Expected disabled result: HTTP 503 with `ai.semantic_search_unavailable`.

To enable semantic search:

1. Set `Ai:SemanticSearch:Enabled` to `true`.
2. Register a `Microsoft.Extensions.AI` compatible `IEmbeddingGenerator<string, Embedding<float>>` in `Program.cs`.
3. Run `POST /api/ai/semantic-search` again.

The semantic search implementation embeds the query plus candidate `title + description`, calculates cosine similarity in the application layer, and ranks by semantic score with final score as a tie-breaker. AI tests are intentionally not automated; deterministic behavior remains covered by unit and integration tests.

## Tests

Run everything:

```powershell
dotnet test SearchEngine.sln
```

Run only unit tests:

```powershell
dotnet test tests/SearchEngine.UnitTests/SearchEngine.UnitTests.csproj
```

Run integration tests:

```powershell
dotnet test tests/SearchEngine.IntegrationTests/SearchEngine.IntegrationTests.csproj
```

Integration tests use Testcontainers PostgreSQL, so Docker must be running.

## Verification

Recommended final verification:

```powershell
dotnet format SearchEngine.sln --verify-no-changes
dotnet build SearchEngine.sln
dotnet test SearchEngine.sln
```

Current automated coverage includes:

- Result Pattern behavior
- scoring formulas and freshness rules
- EF Core model constraints
- JSON/XML provider mapping
- provider sync upsert behavior
- search filtering, sorting, pagination and validation
- API search and provider sync endpoints with PostgreSQL Testcontainers

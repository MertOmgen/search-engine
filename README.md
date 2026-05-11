# Search Engine Case Study

.NET 8 ile geliştirilen bu proje, JSON ve XML mock provider kaynaklarından içerik çeker, içerikleri normalize eder, case-study formülüne göre skorlar, PostgreSQL üzerinde saklar ve arama API'leri ile küçük bir Razor Pages dashboard sunar.

Provider item kimliği `ProviderId + ExternalId` olarak ele alınır. Aynı `ExternalId` farklı provider'lardan gelirse ayrı `Content` kayıtları olarak listelenir.

## Teknoloji Stack'i

- .NET 8, ASP.NET Core Web API, Razor Pages
- EF Core 8, PostgreSQL, Npgsql
- FluentValidation
- `IMemoryCache`
- `IHttpClientFactory`
- `Microsoft.Extensions.AI`
- xUnit, FluentAssertions, WebApplicationFactory, Testcontainers PostgreSQL
- Swagger/OpenAPI

## Mimari

Çözüm Clean Architecture / Hexagonal Architecture çizgisinde modüler monolith olarak ayrıldı:

- `src/SearchEngine.Domain`: Entity, value object, enum, Result Pattern, scoring strategy.
- `src/SearchEngine.Application`: Use-case kontratları, DTO'lar, request modelleri, validation.
- `src/SearchEngine.Infrastructure`: EF Core, PostgreSQL mapping, provider adapter'ları, cache ve AI implementasyonları.
- `src/SearchEngine.Api`: Controller'lar, ProblemDetails mapping, DI composition, Swagger, health check, dashboard.
- `tests/SearchEngine.UnitTests`: Deterministic domain/application testleri.
- `tests/SearchEngine.IntegrationTests`: Servis ve API seviyesinde PostgreSQL/Testcontainers testleri.

## Domain Modeli

Ana model:

- `Provider`: provider konfigürasyonu ve provider code.
- `Content`: her provider item'ının normalize edilmiş kaydı.
- `ContentMetrics`: video/text metrikleri.
- `ContentScore`: base, freshness, interaction ve final score.
- `ProviderSyncRun`: provider sync audit kaydı.

Veritabanı kısıtları:

- `Provider.Code` unique.
- `Content.ProviderId + Content.ExternalId` unique.
- `ContentMetrics` ve `ContentScore`, `Content` owned type olarak map edilir.

## Design Pattern Kullanımı

- Adapter Pattern: `JsonProviderClient` ve `XmlProviderClient`, farklı payload formatlarını `IContentProviderClient` arkasında normalize eder.
- Strategy Pattern: `VideoScoringStrategy` ve `TextScoringStrategy`, content-type bazlı skor hesaplamasını ayırır.
- Result Pattern: Provider, search, sync, details ve AI akışları beklenen hataları exception yerine `Result<T>` ile döndürür.
- Query Builder / Specification-benzeri yaklaşım: Search filtering, sorting ve pagination kontrollü şekilde compose edilir.
- Options Pattern: Provider base URL ve AI semantic search ayarları configuration üzerinden yönetilir.
- Composition Root: `SearchEngine.Api/Program.cs`, Application kontratlarını Infrastructure implementasyonlarına bağlar.

## Skorlama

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
<= 7 gün: +5
<= 30 gün: +3
<= 90 gün: +1
daha eski: +0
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

## Kurulum

Ön gereksinimler:

- .NET 8 SDK
- Docker Desktop
- `dotnet-ef` tool

```powershell
dotnet tool install --global dotnet-ef --version 8.*
```

Paketleri geri yükleme ve build alma:

```powershell
dotnet restore SearchEngine.sln
dotnet build SearchEngine.sln
```

PostgreSQL'i başlatma:

```powershell
docker compose up -d
```

EF Core migration'larını uygulama:

```powershell
dotnet ef database update `
  --project src/SearchEngine.Infrastructure/SearchEngine.Infrastructure.csproj `
  --startup-project src/SearchEngine.Api/SearchEngine.Api.csproj
```

API'yi çalıştırma:

```powershell
dotnet run --project src/SearchEngine.Api/SearchEngine.Api.csproj
```

Varsayılan URL'ler `launchSettings.json` içinde tanımlıdır. Development ortamında Swagger erişilebilir:

```text
http://localhost:5065/swagger
http://localhost:5065/dashboard
http://localhost:5065/health
```

## Provider Konfigürasyonu

Migration'lar iki aktif provider seed eder:

- `json-provider`
- `xml-provider`

Provider HTTP client'ları base URL değerlerini configuration üzerinden okur ve `GET contents` çağrısı yapar:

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

Environment variable ile override örnekleri:

```powershell
$env:Providers__Json__BaseUrl="http://localhost:5011/"
$env:Providers__Xml__BaseUrl="http://localhost:5012/"
```

Beklenen JSON formatı:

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

Beklenen XML formatı:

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

## API Örnekleri

Provider sync tetikleme:

```powershell
curl -X POST http://localhost:5065/api/providers/sync
```

Content arama:

```powershell
curl "http://localhost:5065/api/contents/search?q=travel&type=video&sortBy=finalScore&sortDirection=desc&page=1&pageSize=10"
```

Content detayını getirme:

```powershell
curl "http://localhost:5065/api/contents/{contentId}"
```

Sync run listesini getirme:

```powershell
curl "http://localhost:5065/api/providers/sync-runs"
```

Dashboard:

```text
http://localhost:5065/dashboard
```

## AI Entegrasyonu

AI opsiyoneldir ve varsayılan olarak kapalıdır:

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

AI kapalı durum için manuel kontrol:

```powershell
curl -X POST http://localhost:5065/api/ai/semantic-search `
  -H "Content-Type: application/json" `
  -d "{\"query\":\"popular recent videos\",\"take\":5}"
```

Beklenen kapalı durum sonucu: HTTP 503 ve `ai.semantic_search_unavailable`.

Semantic search'i aktif etmek için:

1. `Ai:SemanticSearch:Enabled` değerini `true` yapın.
2. `Program.cs` içinde `Microsoft.Extensions.AI` uyumlu bir `IEmbeddingGenerator<string, Embedding<float>>` register edin.
3. `POST /api/ai/semantic-search` endpoint'ini tekrar çalıştırın.

Semantic search implementasyonu kullanıcı query'sini ve candidate `title + description` metnini embed eder, application layer içinde cosine similarity hesaplar ve sonuçları semantic score'a göre sıralar. Eşitlik durumunda final score tie-breaker olarak kullanılır. AI testleri bilinçli olarak otomasyona alınmadı; deterministic davranış unit ve integration testlerle kapsanır.

## Testler

Tüm testleri çalıştırma:

```powershell
dotnet test SearchEngine.sln
```

Sadece unit testleri çalıştırma:

```powershell
dotnet test tests/SearchEngine.UnitTests/SearchEngine.UnitTests.csproj
```

Integration testleri çalıştırma:

```powershell
dotnet test tests/SearchEngine.IntegrationTests/SearchEngine.IntegrationTests.csproj
```

Integration testler Testcontainers PostgreSQL kullanır; bu nedenle Docker çalışıyor olmalıdır.

## Doğrulama

Önerilen final doğrulama:

```powershell
dotnet format SearchEngine.sln --verify-no-changes
dotnet build SearchEngine.sln
dotnet test SearchEngine.sln
```

Mevcut automated coverage şunları kapsar:

- Result Pattern davranışı
- scoring formülleri ve freshness kuralları
- EF Core model kısıtları
- JSON/XML provider mapping
- provider sync upsert davranışı
- search filtering, sorting, pagination ve validation
- PostgreSQL Testcontainers ile API search ve provider sync endpoint'leri

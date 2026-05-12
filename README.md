# Search Engine Case Study

.NET 8 ile geliştirilen bu proje, JSON ve XML mock provider kaynaklarından içerik çeker, içerikleri normalize eder, case-study formülüne göre skorlar, PostgreSQL üzerinde saklar ve arama API'leri ile küçük bir Razor Pages dashboard sunar.

Provider item kimliği `ProviderId + ExternalId` olarak ele alınır. Aynı `ExternalId` farklı provider'lardan gelirse ayrı `Content` kayıtları olarak listelenir.

## Teknoloji Stack'i

- .NET 8, ASP.NET Core Web API, Razor Pages
- EF Core 8, PostgreSQL, Npgsql
- FluentValidation
- `IMemoryCache`
- `IHttpClientFactory`
- `Microsoft.Extensions.Http.Resilience` / Polly tabanlı provider retry, timeout, circuit breaker
- `System.Threading.RateLimiting` ile provider bazlı istek limiti
- `Microsoft.Extensions.AI`, `OllamaSharp`
- xUnit, FluentAssertions, WebApplicationFactory, Testcontainers PostgreSQL
- Swagger/OpenAPI

## Mimari

Solution Clean Architecture / Hexagonal Architecture çizgisinde modüler monolith olarak ayrıldı:

- `src/SearchEngine.Domain`: Entity, value object, enum, Result Pattern, scoring strategy.
- `src/SearchEngine.Application`: Use-case kontratları, DTO'lar, request modelleri, validation.
- `src/SearchEngine.Infrastructure`: EF Core, PostgreSQL mapping, provider adapter'ları, cache ve AI implementasyonları.
- `src/SearchEngine.Api`: Controller'lar, ProblemDetails mapping, DI composition, Swagger XML comments, PostgreSQL health check, dashboard.
- `tests/SearchEngine.UnitTests`: Deterministic domain/application testleri.
- `tests/SearchEngine.IntegrationTests`: Servis ve API seviyesinde PostgreSQL/Testcontainers testleri.

## Domain Modeli

Ana model:

- `Provider`: provider konfigürasyonu ve provider code.
- `Content`: her provider item'ının normalize edilmiş kaydı.
- `ContentMetrics`: video/article metrikleri; video için `views` ve `likes`, article için `reading_time`, `reactions` ve `comments`.
- `Content.Tags`: provider `tags` veya `categories` değerlerinin normalize edilmiş listesi.
- `ContentScore`: base, freshness, interaction ve final score.
- `ProviderSyncRun`: provider sync audit kaydı.

Veritabanı kısıtları:

- `Provider.Code` unique.
- `Content.ProviderId + Content.ExternalId` unique.
- `ContentMetrics` ve `ContentScore`, `Content` owned type olarak map edilir.

## Design Pattern Kullanımı

- Adapter Pattern: `JsonProviderClient` ve `XmlProviderClient`, farklı payload formatlarını `IContentProviderClient` arkasında normalize eder.
- Strategy Pattern: `VideoScoringStrategy` ve `ArticleScoringStrategy`, case-study skor formülünün content-type bazlı uygulanmasını ayırır.
- Result Pattern: Provider, search, sync, details ve AI akışları beklenen hataları exception yerine `Result<T>` ile döndürür.
- Query Builder / Specification-benzeri yaklaşım: Search filtering, sorting ve pagination kontrollü şekilde compose edilir.
- Options Pattern: Provider endpoint URL'leri, provider resilience ayarları ve AI semantic search ayarları configuration üzerinden yönetilir.
- Composition Root: `SearchEngine.Api/Program.cs`, Application kontratlarını Infrastructure implementasyonlarına bağlar.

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

Varsayılan URL'ler `launchSettings.json` içinde tanımlıdır. `http` launch profile kullanılırsa 5065 portu doğrudan çalışır; `https` profile kullanılırsa `http://localhost:5065` istekleri `https://localhost:7220` adresine yönlendirilir. Development ortamında Swagger erişilebilir:

```text
http://localhost:5065/swagger
http://localhost:5065/dashboard
http://localhost:5065/health
```

## Provider Konfigürasyonu

Migration'lar iki aktif provider seed eder:

- `json-provider`
- `xml-provider`

Provider sync başlarken bu default provider kayıtları veritabanında eksikse tekrar oluşturulur. Bu davranış, case-study demo ortamında provider kayıtları yanlışlıkla silinse bile bir sonraki sync işleminin mock dataset'leri tekrar çekebilmesini sağlar. Mevcut provider kayıtlarının URL veya aktiflik bilgisi otomatik overwrite edilmez.

Provider HTTP client'ları tam endpoint URL değerlerini configuration üzerinden okur. Varsayılan endpoint'ler WEG mock dataset URL'leridir:

```json
{
  "Providers": {
    "Json": {
      "EndpointUrl": "https://raw.githubusercontent.com/WEG-Technology/mock/refs/heads/main/v2/provider1",
      "RetryCount": 2,
      "RetryDelayMilliseconds": 200,
      "TimeoutSeconds": 10,
      "RequestsPerMinute": 60
    },
    "Xml": {
      "EndpointUrl": "https://raw.githubusercontent.com/WEG-Technology/mock/refs/heads/main/v2/provider2",
      "RetryCount": 2,
      "RetryDelayMilliseconds": 200,
      "TimeoutSeconds": 10,
      "RequestsPerMinute": 60
    }
  }
}
```

Provider HTTP pipeline'ı `IHttpClientFactory` üzerinden kurulur. `Microsoft.Extensions.Http.Resilience` standart resilience handler'ı ile transient `408`, `429`, `5xx` ve network hatalarında retry/timeout/circuit-breaker davranışı uygulanır. Bunun önünde provider bazlı token-bucket limit bulunur; limit dolduğunda provider çağrısı gönderilmeden `429 RateLimited` sonucuna çevrilir.

Environment variable ile override örnekleri:

```powershell
$env:Providers__Json__EndpointUrl="https://raw.githubusercontent.com/WEG-Technology/mock/refs/heads/main/v2/provider1"
$env:Providers__Xml__EndpointUrl="https://raw.githubusercontent.com/WEG-Technology/mock/refs/heads/main/v2/provider2"
$env:Providers__Json__RequestsPerMinute="60"
$env:Providers__Xml__RequestsPerMinute="60"
```

JSON `tags` ve XML `categories/category` değerleri `Content.Tags` alanına normalize edilir. Arama, başlık ve açıklamaya ek olarak bu tag/category değerleri üzerinde de çalışır. Provider tarihleri UTC olarak normalize edilir.

Provider sync başarıyla persist edildikten sonra search cache invalidation çalışır; böylece yeni provider verileri sonraki aramalarda eski cache sonucuna takılmaz.

## API Örnekleri

Provider sync tetikleme:

```powershell
curl -X POST http://localhost:5065/api/providers/sync
```

Content arama:

```powershell
curl "http://localhost:5065/api/contents/search?q=travel&type=video&sortBy=finalScore&sortDirection=desc&page=1&pageSize=10"
```

Article ve tag/category üzerinden arama:

```powershell
curl "http://localhost:5065/api/contents/search?q=architecture&type=article&sortBy=finalScore&sortDirection=desc&page=1&pageSize=10"
```

PDF'teki `metin` içerik türü API'de hem `article` hem de `text` alias'ı ile filtrelenebilir:

```powershell
curl "http://localhost:5065/api/contents/search?q=architecture&type=text&sortBy=finalScore&sortDirection=desc&page=1&pageSize=10"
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

Health check:

```text
http://localhost:5065/health
```

`/health` uygulama ile birlikte PostgreSQL bağlantısını da kontrol eder. Swagger ekranı XML documentation dosyasını dahil eder; controller summary'leri OpenAPI çıktısında görünür.

## AI Entegrasyonu

AI opsiyoneldir ve varsayılan olarak kapalıdır:

```json
{
  "Ai": {
    "SemanticSearch": {
      "Enabled": false,
      "Provider": "Ollama",
      "EndpointUrl": "http://localhost:11434",
      "Model": "nomic-embed-text-v2-moe",
      "VectorSize": 768,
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

1. Ollama servisinin çalıştığından emin olun.
2. Embedding modelini indirin:

```powershell
ollama pull nomic-embed-text-v2-moe
```

3. Semantic search ayarlarını açın:

```powershell
$env:Ai__SemanticSearch__Enabled="true"
$env:Ai__SemanticSearch__Provider="Ollama"
$env:Ai__SemanticSearch__EndpointUrl="http://localhost:11434"
$env:Ai__SemanticSearch__Model="nomic-embed-text-v2-moe"
```

4. `POST /api/ai/semantic-search` endpoint'ini tekrar çalıştırın.

Semantic search implementasyonu kullanıcı query'sini ve candidate `title + description + tags` metnini `Microsoft.Extensions.AI` üzerinden embed eder. Varsayılan provider `OllamaSharp.OllamaApiClient` ile Ollama'dır. Candidate embedding'ler tek batch çağrıda üretilir, application layer içinde cosine similarity hesaplanır ve sonuçlar semantic score'a göre sıralanır. Eşitlik durumunda final score tie-breaker olarak kullanılır.

Örnek projedeki Qdrant yaklaşımı değerlendirildi; bu case-study içinde ek runtime bağımlılığı oluşturmamak için vektörler şu an request sırasında geçici olarak üretilir. `MaxCandidateCount` değeri embedding maliyetini sınırlayan ana ayardır. AI testleri bilinçli olarak canlı provider çağrısıyla otomasyona alınmadı; deterministic davranış fake embedding generator kullanan testlerle kapsanır.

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
- search filtering, tag/category araması, sorting, pagination ve validation
- PostgreSQL Testcontainers ile API search ve provider sync endpoint'leri

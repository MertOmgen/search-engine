# Go Search Engine companion backend

Bu klasor, case-study'nin Go ile yazilmis companion backend'idir. .NET API'nin
ogrenme odakli bir Go portudur: provider sync, SQL keyword search, content detail
ve health endpoint'lerini gosterir. Dashboard ve AI semantic search bu Go
backend'in kapsamina dahil degildir; onlar .NET uygulamasinda kalir.

## Hizli baslangic

On kosullar:

- PostgreSQL runtime'i icin Docker Desktop ve repo kokundeki `docker compose`.
- API'yi host'ta calistirmak icin `go.mod` ile uyumlu Go SDK (`go 1.25.0`).
  Host'ta Go yoksa asagidaki Dockerized Go komutlari ayni isi gorur.
- Migration SQL'ini uygulamak icin Compose icindeki PostgreSQL `psql` araci.

PostgreSQL'i repo kokunden baslatin:

```powershell
docker compose up -d postgres
```

Go migration'lari otomatik kosmaz. Bu port raw SQL migration dosyalari tutar;
`psql` ile ilk migration'i repo kokunden uygulayin:

```powershell
Get-Content .\go-search-engine\migrations\000001_create_search_engine_tables.up.sql |
  docker compose exec -T postgres psql -U search_engine -d search_engine
```

API'yi host Go ile calistirin:

```powershell
Set-Location .\go-search-engine
go run ./cmd/api
```

Host'ta `go` yoksa repo kokunden Dockerized Go kullanin. Container icinden
Compose'in publish ettigi PostgreSQL portuna `host.docker.internal` ile gidilir:

```powershell
docker run --rm -it `
  -p 8081:8081 `
  -e GO_SEARCH_ENGINE_DATABASE_URL="postgres://search_engine:search_engine@host.docker.internal:5432/search_engine?sslmode=disable" `
  -v "${PWD}\go-search-engine:/src" `
  -w /src `
  golang:1.25 `
  go run ./cmd/api
```

Varsayilan Go API portu `8081`'dir. `.env.example` yalnizca ornek ayar
dosyasidir; Go app bu dosyayi kendisi yuklemez. Runtime ayarlari export edilen
`GO_SEARCH_ENGINE_PORT`, `GO_SEARCH_ENGINE_DATABASE_URL`,
`GO_SEARCH_ENGINE_JSON_PROVIDER_URL` ve `GO_SEARCH_ENGINE_XML_PROVIDER_URL`
environment variable'larindan okunur.

`main` migration calistirmadigi icin `/health` migration oncesi hazir sayilmaz.
Endpoint PostgreSQL ping'inden sonra `go_providers`, `go_contents` ve
`go_provider_sync_runs` tablolarini arar:

```powershell
curl.exe http://localhost:8081/health
```

## API ornekleri

Once default mock provider'lari sync edin:

```powershell
curl.exe -X POST http://localhost:8081/api/providers/sync
```

Keyword search:

```powershell
curl.exe "http://localhost:8081/api/contents/search?q=travel&type=video&sortBy=relevance&sortDirection=desc&page=1&pageSize=10"
```

Search cevabindaki `items[].id` degerini detail endpoint'ine verin:

```powershell
curl.exe "http://localhost:8081/api/contents/{contentId}"
```

Sync audit kayitlari da okunabilir:

```powershell
curl.exe "http://localhost:8081/api/providers/sync-runs?limit=10"
```

`type=text`, .NET case-study terminolojisindeki text/article eslesmesi icin
`article` alias'i olarak kabul edilir. Route ve response sekilleri
`openapi.yaml` icinde ozetlenir.

## Veritabani izolasyonu

Go backend .NET uygulamasiyla ayni PostgreSQL runtime'ini ve varsayilan
`search_engine` database'ini kullanabilir. Tablo sahipligi isimle ayrilir:
Go migration'i yalnizca `go_providers`, `go_contents` ve
`go_provider_sync_runs` gibi `go_` prefix'li tablolari olusturur. Bu ayrim
ogrenme portunun EF Core migration'larina veya .NET tablolarina baglanmadan
ayni local PostgreSQL'i paylasmasini saglar.

Arama su an `go_contents` uzerinde title, description ve tags alanlarina bakan
SQL keyword matching'dir. Mock dataset kucuk oldugu icin bu secim case-study
icin yeterlidir. Dataset olcegi degisirse PostgreSQL full-text search veya
trigram index tasarimi yeniden degerlendirilir; bu ogrenme portunda o redesign
bilerek ertelenmistir.

## Paket okuma sirasi

Go layout notu: `go.mod` module root'unu ve dependency versiyonlarini tanimlar;
her klasor bir `package` olarak derlenir. Go toolchain `internal/` altindaki
package'lari bu module agacinin disindan import etmeyi engeller.

1. `cmd/api/main.go`: config, store, service, provider client ve HTTP router
   wiring'ini tek composition root'ta gorun.
2. `internal/config` ve `internal/domain`: environment ayarlari, content modeli,
   hata siniflari ve scoring kurallari.
3. `internal/providers`: JSON/XML adapter'lari ve outbound HTTP resilience.
4. `internal/sync` ve `internal/content`: provider sync ve search/detail use
   case'leri; persistence interface'leri burada tanimlidir.
5. `internal/store/postgres`: `go_` tablo SQL'i, search query'si ve store
   implementasyonu.
6. `internal/cache` ve `internal/httpapi`: search cache, route parsing ve HTTP
   error/response mapping.

## Design pattern haritasi

| Pattern | Go uygulamasindaki yeri |
| --- | --- |
| Composition Root | `cmd/api/main.go` bagimliliklari elle kurar. |
| Adapter | `internal/providers` JSON/XML payload'larini `domain.ContentInput` yapar; `internal/httpapi` HTTP'yi use case cagrisina cevirir. |
| Strategy | `internal/domain/scoring.go` video ve article scoring stratejilerini content type'a gore secer. |
| Ports and Adapters | `content.Repository`, `sync.Store` ve provider `Client` interface'leri use case'i PostgreSQL ve remote provider detayindan ayirir. |
| Repository | `internal/store/postgres.Store` search, details, provider ve sync run SQL'ini toplar. |
| Decorated HTTP boundary | Provider retry, timeout ve request budget davranisi `http.RoundTripper` uzerinde tutulur. |

## .NET'ten Go'ya ogrenme notlari

| .NET aliskanligi | Bu porttaki Go karsiligi |
| --- | --- |
| Class | `struct` state tasir; method receiver ile davranis eklenir. Ornegin `content.Service` state ve use case methodlarini birlikte tutar. |
| `new` ve constructor | Go'da zero value bazen yeterlidir; invariant veya dependency gereken yerde `NewService`, `NewJSONClient`, `NewScoreService` gibi constructor function kullanilir. |
| `interface` implementasyonu | `implements` bildirimi yoktur. `providers.Client` icin `Code` ve `Fetch` methodlari olan tip interface'i implicit olarak saglar. |
| Inheritance | Bu kod reuse icin composition kullanir: service'ler store, cache, scorer ve client'lari alan olarak tasir. Base class hiyerarsisi yoktur. |
| DI container | `cmd/api/main.go` bagimliliklari acikca baglar. Bu manual wiring, hangi concrete tipin hangi interface'e verildigini ogrenme sirasinda gorunur tutar. |
| `Result<T>` | Beklenen siniflandirma `error` ile akar. Domain sentinel error'lari wrap edilir ve use case hatayi boundary'ye tasidiginda `errors.Is` ile HTTP sonucuna map edilir. Provider sync'te feed seviyesindeki hatalar endpoint'i dusurmek yerine sync run ozetine kaydedilir. |

## Testler

Host Go ile:

```powershell
Set-Location .\go-search-engine
go test ./...
```

Host Go yoksa repo kokunden Dockerized Go ile:

```powershell
docker run --rm `
  -v "${PWD}\go-search-engine:/src" `
  -w /src `
  golang:1.25 `
  go test ./...
```

PostgreSQL store integration testleri `GO_SEARCH_ENGINE_TEST_DATABASE_URL`
bosken skip edilir. Degisken verildiginde test helper'i Go migration'ini
target database'te down/up kosar; bu nedenle test icin ayrilmis database veya
en azindan kaybedilebilir `go_` tablo verisi kullanin:

```powershell
$env:GO_SEARCH_ENGINE_TEST_DATABASE_URL="postgres://search_engine:search_engine@localhost:5432/search_engine?sslmode=disable"
go test ./...
```

Dockerized testte container'dan local PostgreSQL'e ulasmak icin URL'de
`host.docker.internal` kullanin:

```powershell
docker run --rm `
  -e GO_SEARCH_ENGINE_TEST_DATABASE_URL="postgres://search_engine:search_engine@host.docker.internal:5432/search_engine?sslmode=disable" `
  -v "${PWD}\go-search-engine:/src" `
  -w /src `
  golang:1.25 `
  go test ./...
```

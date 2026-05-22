package postgres

import (
	"context"
	"errors"
	"os"
	"path/filepath"
	"runtime"
	"testing"
	"time"

	"github.com/MertOmgen/search-engine/go-search-engine/internal/content"
	"github.com/MertOmgen/search-engine/go-search-engine/internal/domain"
	"github.com/MertOmgen/search-engine/go-search-engine/internal/providers"
	"github.com/jackc/pgx/v5/pgxpool"
)

func TestSearchMatchesAllQueryTokensAcrossContentFields(t *testing.T) {
	ctx := context.Background()
	store := newTestStore(t, ctx)
	provider := seedProvider(t, ctx, store)

	err := store.UpsertContent(ctx, provider, domain.ContentInput{
		ExternalID:  "rest-api-guide",
		Title:       "Building RESTful APIs with Go",
		Description: "Handlers, routing, and JSON responses.",
		Type:        domain.Article,
		PublishedAt: time.Date(2026, time.May, 20, 12, 0, 0, 0, time.UTC),
		Tags:        []string{"api", "backend"},
	}, domain.ContentScore{Final: 42, ScoredAt: time.Now()})
	if err != nil {
		t.Fatalf("UpsertContent() error = %v", err)
	}

	err = store.UpsertContent(ctx, provider, domain.ContentInput{
		ExternalID:  "go-only",
		Title:       "Go concurrency patterns",
		Description: "Workers and cancellation.",
		Type:        domain.Article,
		PublishedAt: time.Date(2026, time.May, 19, 12, 0, 0, 0, time.UTC),
		Tags:        []string{"language"},
	}, domain.ContentScore{Final: 21, ScoredAt: time.Now()})
	if err != nil {
		t.Fatalf("UpsertContent() error = %v", err)
	}

	page, err := store.Search(ctx, content.SearchRequest{
		Query:    "go api",
		Page:     1,
		PageSize: 10,
	})
	if err != nil {
		t.Fatalf("Search() error = %v", err)
	}

	if page.TotalCount != 1 {
		t.Fatalf("Search() TotalCount = %d, want 1", page.TotalCount)
	}
	if len(page.Items) != 1 {
		t.Fatalf("Search() items = %d, want 1", len(page.Items))
	}
	if page.Items[0].ExternalID != "rest-api-guide" {
		t.Errorf("Search() ExternalID = %q, want %q", page.Items[0].ExternalID, "rest-api-guide")
	}
}

func TestSearchSplitsCommaAndSemicolonQueryTokens(t *testing.T) {
	ctx := context.Background()
	store := newTestStore(t, ctx)
	provider := seedProvider(t, ctx, store)

	err := store.UpsertContent(ctx, provider, domain.ContentInput{
		ExternalID:  "punctuated-tokens",
		Title:       "Go query parsing",
		Description: "SQL search conditions.",
		Type:        domain.Article,
		PublishedAt: time.Date(2026, time.May, 20, 12, 0, 0, 0, time.UTC),
		Tags:        []string{"postgres"},
	}, domain.ContentScore{Final: 42, ScoredAt: time.Now()})
	if err != nil {
		t.Fatalf("UpsertContent() punctuated tokens error = %v", err)
	}

	err = store.UpsertContent(ctx, provider, domain.ContentInput{
		ExternalID:  "missing-sql",
		Title:       "Go query parsing",
		Description: "Search conditions.",
		Type:        domain.Article,
		PublishedAt: time.Date(2026, time.May, 19, 12, 0, 0, 0, time.UTC),
		Tags:        []string{"postgres"},
	}, domain.ContentScore{Final: 21, ScoredAt: time.Now()})
	if err != nil {
		t.Fatalf("UpsertContent() missing SQL error = %v", err)
	}

	page, err := store.Search(ctx, content.SearchRequest{
		Query:    "go, postgres; sql",
		Page:     1,
		PageSize: 10,
	})
	if err != nil {
		t.Fatalf("Search() error = %v", err)
	}

	if page.TotalCount != 1 || len(page.Items) != 1 {
		t.Fatalf("Search() page = %+v, want punctuated query to match one item", page)
	}
	if page.Items[0].ExternalID != "punctuated-tokens" {
		t.Errorf("Search() ExternalID = %q, want %q", page.Items[0].ExternalID, "punctuated-tokens")
	}
}

func TestSearchTokensDeduplicateNormalizedKeywords(t *testing.T) {
	got := searchTokens("Go go,postgres; GO  POSTGRES; api")
	want := []string{"go", "postgres", "api"}

	if len(got) != len(want) {
		t.Fatalf("searchTokens() = %v, want %v", got, want)
	}
	for index := range want {
		if got[index] != want[index] {
			t.Fatalf("searchTokens() = %v, want %v", got, want)
		}
	}
}

func TestSearchRelevanceRanksTagClassificationAboveTitleOnlyMatch(t *testing.T) {
	ctx := context.Background()
	store := newTestStore(t, ctx)
	provider := seedProvider(t, ctx, store)

	for _, item := range []struct {
		externalID string
		title      string
		tags       []string
		score      float64
		views      int64
	}{
		{externalID: "tag-only", title: "Container Operations", tags: []string{"kubernetes"}, score: 1, views: 1},
		{externalID: "title-only", title: "Kubernetes Basics", tags: []string{"containers"}, score: 100, views: 1_000},
	} {
		err := store.UpsertContent(ctx, provider, domain.ContentInput{
			ExternalID:  item.externalID,
			Title:       item.title,
			Description: "Platform notes.",
			Type:        domain.Video,
			PublishedAt: time.Date(2026, time.May, 21, 12, 0, 0, 0, time.UTC),
			Metrics:     domain.ContentMetrics{Views: item.views},
			Tags:        item.tags,
		}, domain.ContentScore{Final: item.score, ScoredAt: time.Now()})
		if err != nil {
			t.Fatalf("UpsertContent() %q error = %v", item.externalID, err)
		}
	}

	page, err := store.Search(ctx, content.SearchRequest{
		Query:         "kubernetes",
		SortBy:        "relevance",
		SortDirection: "desc",
		Page:          1,
		PageSize:      10,
	})
	if err != nil {
		t.Fatalf("Search() error = %v", err)
	}

	if len(page.Items) != 2 {
		t.Fatalf("Search() items = %d, want 2", len(page.Items))
	}
	if page.Items[0].ExternalID != "tag-only" || page.Items[1].ExternalID != "title-only" {
		t.Errorf("Search() relevance order = %q, %q, want tag classification before title-only match",
			page.Items[0].ExternalID, page.Items[1].ExternalID)
	}
}

func TestSearchRelevanceBreaksTiesByPopularityBeforeFinalScore(t *testing.T) {
	ctx := context.Background()
	store := newTestStore(t, ctx)
	provider := seedProvider(t, ctx, store)

	for _, item := range []struct {
		externalID string
		score      float64
		metrics    domain.ContentMetrics
	}{
		{
			externalID: "popular-low-score",
			score:      1,
			metrics:    domain.ContentMetrics{Views: 20_000, Likes: 500},
		},
		{
			externalID: "quiet-high-score",
			score:      100,
			metrics:    domain.ContentMetrics{Views: 20, Likes: 1},
		},
	} {
		err := store.UpsertContent(ctx, provider, domain.ContentInput{
			ExternalID:  item.externalID,
			Title:       "Container Notes " + item.externalID,
			Description: "Operations notes.",
			Type:        domain.Video,
			PublishedAt: time.Date(2026, time.May, 21, 12, 0, 0, 0, time.UTC),
			Metrics:     item.metrics,
			Tags:        []string{"kubernetes"},
		}, domain.ContentScore{Final: item.score, ScoredAt: time.Now()})
		if err != nil {
			t.Fatalf("UpsertContent() %q error = %v", item.externalID, err)
		}
	}

	page, err := store.Search(ctx, content.SearchRequest{
		Query:         "kubernetes",
		SortBy:        "relevance",
		SortDirection: "desc",
		Page:          1,
		PageSize:      10,
	})
	if err != nil {
		t.Fatalf("Search() error = %v", err)
	}

	if len(page.Items) != 2 {
		t.Fatalf("Search() items = %d, want 2", len(page.Items))
	}
	if page.Items[0].ExternalID != "popular-low-score" || page.Items[1].ExternalID != "quiet-high-score" {
		t.Errorf("Search() relevance tie order = %q, %q, want popularity before final score",
			page.Items[0].ExternalID, page.Items[1].ExternalID)
	}
}

func TestSearchRelevanceWithoutKeywordTokensFallsBackToFinalScore(t *testing.T) {
	ctx := context.Background()
	store := newTestStore(t, ctx)
	provider := seedProvider(t, ctx, store)

	for _, item := range []struct {
		externalID string
		score      float64
		views      int64
	}{
		{externalID: "quiet-high-score", score: 100, views: 1},
		{externalID: "popular-low-score", score: 1, views: 50_000},
	} {
		err := store.UpsertContent(ctx, provider, domain.ContentInput{
			ExternalID:  item.externalID,
			Title:       "Relevance fallback " + item.externalID,
			Description: "Sorting notes.",
			Type:        domain.Video,
			PublishedAt: time.Date(2026, time.May, 21, 12, 0, 0, 0, time.UTC),
			Metrics:     domain.ContentMetrics{Views: item.views},
		}, domain.ContentScore{Final: item.score, ScoredAt: time.Now()})
		if err != nil {
			t.Fatalf("UpsertContent() %q error = %v", item.externalID, err)
		}
	}

	page, err := store.Search(ctx, content.SearchRequest{
		Query:         " , ; ",
		SortBy:        "relevance",
		SortDirection: "desc",
		Page:          1,
		PageSize:      10,
	})
	if err != nil {
		t.Fatalf("Search() error = %v", err)
	}

	if len(page.Items) != 2 {
		t.Fatalf("Search() items = %d, want 2", len(page.Items))
	}
	if page.Items[0].ExternalID != "quiet-high-score" || page.Items[1].ExternalID != "popular-low-score" {
		t.Errorf("Search() no-token relevance order = %q, %q, want final score order",
			page.Items[0].ExternalID, page.Items[1].ExternalID)
	}
}

func TestSearchRelevanceRanksCommaSeparatedExactTagAbovePartialTag(t *testing.T) {
	ctx := context.Background()
	store := newTestStore(t, ctx)
	provider := seedProvider(t, ctx, store)

	for _, item := range []struct {
		externalID string
		tags       []string
		views      int64
		score      float64
	}{
		{externalID: "exact-tag", tags: []string{"backend, go"}, views: 1, score: 1},
		{externalID: "partial-tag", tags: []string{"golang"}, views: 50_000, score: 100},
	} {
		err := store.UpsertContent(ctx, provider, domain.ContentInput{
			ExternalID:  item.externalID,
			Title:       "Classification " + item.externalID,
			Description: "Search ranking notes.",
			Type:        domain.Video,
			PublishedAt: time.Date(2026, time.May, 21, 12, 0, 0, 0, time.UTC),
			Metrics:     domain.ContentMetrics{Views: item.views},
			Tags:        item.tags,
		}, domain.ContentScore{Final: item.score, ScoredAt: time.Now()})
		if err != nil {
			t.Fatalf("UpsertContent() %q error = %v", item.externalID, err)
		}
	}

	page, err := store.Search(ctx, content.SearchRequest{
		Query:         "go",
		SortBy:        "relevance",
		SortDirection: "desc",
		Page:          1,
		PageSize:      10,
	})
	if err != nil {
		t.Fatalf("Search() error = %v", err)
	}

	if len(page.Items) != 2 {
		t.Fatalf("Search() items = %d, want 2", len(page.Items))
	}
	if page.Items[0].ExternalID != "exact-tag" || page.Items[1].ExternalID != "partial-tag" {
		t.Errorf("Search() tag relevance order = %q, %q, want exact comma-separated tag before partial tag",
			page.Items[0].ExternalID, page.Items[1].ExternalID)
	}
}

func TestSearchRelevanceRanksTitlePhraseAboveSeparateTitleTokens(t *testing.T) {
	ctx := context.Background()
	store := newTestStore(t, ctx)
	provider := seedProvider(t, ctx, store)

	for _, item := range []struct {
		externalID string
		title      string
		views      int64
		score      float64
	}{
		{externalID: "title-phrase", title: "Go SQL Guide", views: 1, score: 1},
		{externalID: "separate-title-tokens", title: "SQL Patterns in Go", views: 50_000, score: 100},
	} {
		err := store.UpsertContent(ctx, provider, domain.ContentInput{
			ExternalID:  item.externalID,
			Title:       item.title,
			Description: "Search ranking notes.",
			Type:        domain.Video,
			PublishedAt: time.Date(2026, time.May, 21, 12, 0, 0, 0, time.UTC),
			Metrics:     domain.ContentMetrics{Views: item.views},
		}, domain.ContentScore{Final: item.score, ScoredAt: time.Now()})
		if err != nil {
			t.Fatalf("UpsertContent() %q error = %v", item.externalID, err)
		}
	}

	page, err := store.Search(ctx, content.SearchRequest{
		Query:         "go sql",
		SortBy:        "relevance",
		SortDirection: "desc",
		Page:          1,
		PageSize:      10,
	})
	if err != nil {
		t.Fatalf("Search() error = %v", err)
	}

	if len(page.Items) != 2 {
		t.Fatalf("Search() items = %d, want 2", len(page.Items))
	}
	if page.Items[0].ExternalID != "title-phrase" || page.Items[1].ExternalID != "separate-title-tokens" {
		t.Errorf("Search() title relevance order = %q, %q, want title phrase before separate title tokens",
			page.Items[0].ExternalID, page.Items[1].ExternalID)
	}
}

func TestProviderSyncStorePersistsDefaultsAndRecentRuns(t *testing.T) {
	ctx := context.Background()
	store := newTestStore(t, ctx)
	definitions := []providers.Definition{
		{Name: "XML Provider", Code: "xml-provider", BaseURL: "https://provider.test/xml"},
		{Name: "JSON Provider", Code: "json-provider", BaseURL: "https://provider.test/json"},
	}

	if err := store.EnsureDefaultProviders(ctx, definitions); err != nil {
		t.Fatalf("EnsureDefaultProviders() error = %v", err)
	}
	if err := store.EnsureDefaultProviders(ctx, definitions); err != nil {
		t.Fatalf("EnsureDefaultProviders() second call error = %v", err)
	}

	active, err := store.ActiveProviders(ctx)
	if err != nil {
		t.Fatalf("ActiveProviders() error = %v", err)
	}
	if len(active) != 2 {
		t.Fatalf("ActiveProviders() providers = %d, want 2", len(active))
	}
	if active[0].Code != "json-provider" || active[1].Code != "xml-provider" {
		t.Errorf("ActiveProviders() codes = %q, %q, want sorted defaults", active[0].Code, active[1].Code)
	}

	olderRun := domain.ProviderSyncRun{
		ProviderID:     active[0].ID,
		StartedAt:      time.Date(2026, time.May, 20, 10, 0, 0, 0, time.UTC),
		CompletedAt:    time.Date(2026, time.May, 20, 10, 1, 0, 0, time.UTC),
		Status:         domain.SyncFailed,
		TotalItems:     2,
		SucceededItems: 1,
		FailedItems:    1,
		ErrorMessage:   "provider timeout",
	}
	newerRun := domain.ProviderSyncRun{
		ProviderID:     active[0].ID,
		StartedAt:      time.Date(2026, time.May, 21, 10, 0, 0, 0, time.UTC),
		CompletedAt:    time.Date(2026, time.May, 21, 10, 1, 0, 0, time.UTC),
		Status:         domain.SyncCompleted,
		TotalItems:     3,
		SucceededItems: 3,
	}
	if err := store.SaveSyncRun(ctx, olderRun); err != nil {
		t.Fatalf("SaveSyncRun() older run error = %v", err)
	}
	if err := store.SaveSyncRun(ctx, newerRun); err != nil {
		t.Fatalf("SaveSyncRun() newer run error = %v", err)
	}

	runs, err := store.SyncRuns(ctx, 1)
	if err != nil {
		t.Fatalf("SyncRuns() error = %v", err)
	}
	if len(runs) != 1 {
		t.Fatalf("SyncRuns() runs = %d, want 1", len(runs))
	}
	if runs[0].Status != domain.SyncCompleted || runs[0].TotalItems != newerRun.TotalItems {
		t.Errorf("SyncRuns() newest run = %+v, want %+v", runs[0], newerRun)
	}
}

func TestDetailsReadsUpsertedContentAndClassifiesMissingRows(t *testing.T) {
	ctx := context.Background()
	store := newTestStore(t, ctx)
	provider := seedProvider(t, ctx, store)
	publishedAt := time.Date(2026, time.May, 18, 12, 0, 0, 0, time.UTC)
	scoredAt := time.Date(2026, time.May, 21, 12, 0, 0, 0, time.UTC)

	err := store.UpsertContent(ctx, provider, domain.ContentInput{
		ExternalID:  "details-1",
		Title:       "Go Store Details",
		Description: "A PostgreSQL record.",
		Type:        domain.Video,
		PublishedAt: publishedAt,
		Metrics: domain.ContentMetrics{
			Views:    100,
			Likes:    10,
			Comments: 3,
		},
		Tags:       []string{"go", "store"},
		RawPayload: `{"id":"details-1"}`,
	}, domain.ContentScore{
		Base:        1,
		Freshness:   2,
		Interaction: 3,
		Final:       6,
		ScoredAt:    scoredAt,
	})
	if err != nil {
		t.Fatalf("UpsertContent() error = %v", err)
	}

	page, err := store.Search(ctx, content.SearchRequest{Query: "details", Page: 1, PageSize: 1})
	if err != nil {
		t.Fatalf("Search() details lookup error = %v", err)
	}
	if len(page.Items) != 1 {
		t.Fatalf("Search() details lookup items = %d, want 1", len(page.Items))
	}

	details, err := store.Details(ctx, page.Items[0].ID)
	if err != nil {
		t.Fatalf("Details() error = %v", err)
	}
	if details.ExternalID != "details-1" || details.ProviderID != provider.ID {
		t.Errorf("Details() identity = %+v, want external ID and provider ID", details)
	}
	if details.Metrics.Views != 100 || details.Metrics.Likes != 10 || details.Metrics.Comments != 3 {
		t.Errorf("Details() metrics = %+v, want upserted metrics", details.Metrics)
	}
	if details.Score.Final != 6 || !details.Score.ScoredAt.Equal(scoredAt) {
		t.Errorf("Details() score = %+v, want upserted score at %v", details.Score, scoredAt)
	}

	_, err = store.Details(ctx, "00000000-0000-0000-0000-000000000000")
	if !errors.Is(err, domain.ErrNotFound) {
		t.Fatalf("Details() missing error = %v, want ErrNotFound", err)
	}

	_, err = store.Details(ctx, "not-a-uuid")
	if !errors.Is(err, domain.ErrNotFound) {
		t.Fatalf("Details() malformed ID error = %v, want ErrNotFound", err)
	}
}

func TestSearchNormalizesTextTypeAndPaginatesPopularitySort(t *testing.T) {
	ctx := context.Background()
	store := newTestStore(t, ctx)
	provider := seedProvider(t, ctx, store)

	for _, item := range []struct {
		externalID string
		kind       domain.ContentType
		views      int64
		score      float64
	}{
		{externalID: "article-popular", kind: domain.Article, views: 100, score: 1},
		{externalID: "article-quiet", kind: domain.Article, views: 10, score: 100},
		{externalID: "video-popular", kind: domain.Video, views: 1_000, score: 50},
	} {
		err := store.UpsertContent(ctx, provider, domain.ContentInput{
			ExternalID:  item.externalID,
			Title:       "PostgreSQL " + item.externalID,
			Type:        item.kind,
			PublishedAt: time.Date(2026, time.May, 21, 12, 0, 0, 0, time.UTC),
			Metrics:     domain.ContentMetrics{Views: item.views},
		}, domain.ContentScore{Final: item.score, ScoredAt: time.Now()})
		if err != nil {
			t.Fatalf("UpsertContent() %q error = %v", item.externalID, err)
		}
	}

	page, err := store.Search(ctx, content.SearchRequest{
		Type:          "text",
		SortBy:        "popularity",
		SortDirection: "desc",
		Page:          1,
		PageSize:      1,
	})
	if err != nil {
		t.Fatalf("Search() error = %v", err)
	}

	if page.TotalCount != 2 || len(page.Items) != 1 {
		t.Fatalf("Search() page = %+v, want one of two article items", page)
	}
	if page.Items[0].ExternalID != "article-popular" || page.Items[0].Type != string(domain.Article) {
		t.Errorf("Search() first item = %+v, want popular article", page.Items[0])
	}
}

func newTestStore(t *testing.T, ctx context.Context) *Store {
	t.Helper()

	databaseURL := os.Getenv("GO_SEARCH_ENGINE_TEST_DATABASE_URL")
	if databaseURL == "" {
		t.Skip("GO_SEARCH_ENGINE_TEST_DATABASE_URL is unset")
	}

	pool, err := Open(ctx, databaseURL)
	if err != nil {
		t.Fatalf("Open() error = %v", err)
	}
	t.Cleanup(pool.Close)

	runMigration(t, ctx, pool, "000001_create_search_engine_tables.down.sql")
	runMigration(t, ctx, pool, "000001_create_search_engine_tables.up.sql")

	return New(pool)
}

func seedProvider(t *testing.T, ctx context.Context, store *Store) domain.Provider {
	t.Helper()

	provider := domain.Provider{
		Name:     "JSON Provider",
		Code:     "json-provider",
		BaseURL:  "https://provider.test/json",
		IsActive: true,
	}

	err := store.pool.QueryRow(ctx, `
		INSERT INTO go_providers (id, name, code, base_url, is_active)
		VALUES (gen_random_uuid(), $1, $2, $3, $4)
		RETURNING id
	`, provider.Name, provider.Code, provider.BaseURL, provider.IsActive).Scan(&provider.ID)
	if err != nil {
		t.Fatalf("insert provider: %v", err)
	}

	return provider
}

func runMigration(t *testing.T, ctx context.Context, pool *pgxpool.Pool, name string) {
	t.Helper()

	_, testFile, _, ok := runtime.Caller(0)
	if !ok {
		t.Fatal("locate test file")
	}

	sql, err := os.ReadFile(filepath.Join(filepath.Dir(testFile), "..", "..", "..", "migrations", name))
	if err != nil {
		t.Fatalf("read migration %q: %v", name, err)
	}

	if _, err := pool.Exec(ctx, string(sql)); err != nil {
		t.Fatalf("run migration %q: %v", name, err)
	}
}

package httpapi

import (
	"context"
	"net/http"

	"github.com/go-chi/chi/v5"

	"github.com/MertOmgen/search-engine/go-search-engine/internal/content"
	"github.com/MertOmgen/search-engine/go-search-engine/internal/domain"
	contentsync "github.com/MertOmgen/search-engine/go-search-engine/internal/sync"
)

type ContentService interface {
	Search(context.Context, content.SearchRequest) (content.Page, error)
	Details(context.Context, string) (domain.Content, error)
}

type SyncService interface {
	Run(context.Context) (contentsync.Summary, error)
}

type SyncRunReader interface {
	SyncRuns(context.Context, int) ([]domain.ProviderSyncRun, error)
}

func NewRouter(
	contentService ContentService,
	syncService SyncService,
	syncRuns SyncRunReader,
	healthCheck func(context.Context) error,
) http.Handler {
	router := chi.NewRouter()
	contents := contentHandler{service: contentService}
	providers := providerHandler{sync: syncService, runs: syncRuns}
	health := healthHandler{check: healthCheck}

	router.Get("/api/contents/search", contents.search)
	router.Get("/api/contents/{id}", contents.details)
	router.Post("/api/providers/sync", providers.syncProviders)
	router.Get("/api/providers/sync-runs", providers.syncRuns)
	router.Get("/health", health.get)

	return router
}

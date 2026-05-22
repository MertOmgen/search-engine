package main

import (
	"context"
	"errors"
	"fmt"
	"log"
	"net/http"
	"os"
	"os/signal"
	"time"

	"github.com/MertOmgen/search-engine/go-search-engine/internal/cache"
	"github.com/MertOmgen/search-engine/go-search-engine/internal/config"
	"github.com/MertOmgen/search-engine/go-search-engine/internal/content"
	"github.com/MertOmgen/search-engine/go-search-engine/internal/domain"
	"github.com/MertOmgen/search-engine/go-search-engine/internal/httpapi"
	"github.com/MertOmgen/search-engine/go-search-engine/internal/providers"
	"github.com/MertOmgen/search-engine/go-search-engine/internal/store/postgres"
	contentsync "github.com/MertOmgen/search-engine/go-search-engine/internal/sync"
)

const (
	providerAttemptTimeout = 5 * time.Second
	shutdownTimeout        = 10 * time.Second
)

func main() {
	ctx, stop := signal.NotifyContext(context.Background(), os.Interrupt)
	defer stop()

	if err := run(ctx); err != nil {
		log.Fatal(err)
	}
}

func run(ctx context.Context) error {
	cfg, err := config.Load()
	if err != nil {
		return fmt.Errorf("load config: %w", err)
	}

	pool, err := postgres.Open(ctx, cfg.DatabaseURL)
	if err != nil {
		return fmt.Errorf("open postgres pool: %w", err)
	}
	defer pool.Close()

	store := postgres.New(pool)
	searchCache := cache.NewMemorySearchCache()
	now := time.Now
	scorer := domain.NewScoreService(now)

	providerHTTPClient := providers.NewProviderHTTPClient(providers.ProviderHTTPOptions{
		Timeout:           providerAttemptTimeout,
		RetryCount:        2,
		RequestsPerMinute: cfg.RequestPerMinute,
	})
	defaultProviders := providers.Defaults(cfg.JSONProviderURL, cfg.XMLProviderURL)
	providerClients := []providers.Client{
		providers.NewJSONClient(defaultProviders[0].Code, defaultProviders[0].BaseURL, providerHTTPClient),
		providers.NewXMLClient(defaultProviders[1].Code, defaultProviders[1].BaseURL, providerHTTPClient),
	}

	// Go often keeps dependency wiring explicit. This is the composition root
	// that .NET developers usually see in Program.cs and DI setup.
	contentService := content.NewService(store, searchCache)
	syncService := contentsync.NewService(store, providerClients, defaultProviders, scorer, searchCache, now)
	router := httpapi.NewRouter(contentService, syncService, store, pool.Ping)

	server := http.Server{
		Addr:              ":" + cfg.Port,
		Handler:           router,
		ReadHeaderTimeout: 5 * time.Second,
	}

	serveErrors := make(chan error, 1)
	go func() {
		serveErrors <- server.ListenAndServe()
	}()

	select {
	case err := <-serveErrors:
		if errors.Is(err, http.ErrServerClosed) {
			return nil
		}
		return fmt.Errorf("serve api: %w", err)
	case <-ctx.Done():
		shutdownCtx, cancel := context.WithTimeout(context.Background(), shutdownTimeout)
		defer cancel()

		if err := server.Shutdown(shutdownCtx); err != nil {
			return fmt.Errorf("shutdown api: %w", err)
		}
		if err := <-serveErrors; err != nil && !errors.Is(err, http.ErrServerClosed) {
			return fmt.Errorf("serve api during shutdown: %w", err)
		}
		return nil
	}
}

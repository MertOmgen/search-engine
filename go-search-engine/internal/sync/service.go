package sync

import (
	"context"
	"errors"
	"fmt"
	"time"

	"github.com/MertOmgen/search-engine/go-search-engine/internal/domain"
	"github.com/MertOmgen/search-engine/go-search-engine/internal/providers"
)

// Store keeps persistence details outside the provider sync use case.
type Store interface {
	EnsureDefaultProviders(context.Context, []providers.Definition) error
	ActiveProviders(context.Context) ([]domain.Provider, error)
	UpsertContent(context.Context, domain.Provider, domain.ContentInput, domain.ContentScore) error
	SaveSyncRun(context.Context, domain.ProviderSyncRun) error
}

type Summary struct {
	ProviderCount      int
	SucceededProviders int
	FailedProviders    int
	TotalItems         int
	SucceededItems     int
	FailedItems        int
}

type Service struct {
	store                      Store
	clients                    map[string]providers.Client
	defaultProviderDefinitions []providers.Definition
	scorer                     domain.ScoreService
	cacheInvalidator           interface{ Invalidate() }
	now                        func() time.Time
}

func NewService(
	store Store,
	clients []providers.Client,
	defaultProviderDefinitions []providers.Definition,
	scorer domain.ScoreService,
	cacheInvalidator interface{ Invalidate() },
	now func() time.Time,
) *Service {
	clientsByCode := make(map[string]providers.Client, len(clients))
	for _, client := range clients {
		clientsByCode[client.Code()] = client
	}

	return &Service{
		store:                      store,
		clients:                    clientsByCode,
		defaultProviderDefinitions: defaultProviderDefinitions,
		scorer:                     scorer,
		cacheInvalidator:           cacheInvalidator,
		now:                        now,
	}
}

func (s *Service) Run(ctx context.Context) (Summary, error) {
	if err := s.store.EnsureDefaultProviders(ctx, s.defaultProviderDefinitions); err != nil {
		return Summary{}, fmt.Errorf("ensure default providers: %w", err)
	}

	activeProviders, err := s.store.ActiveProviders(ctx)
	if err != nil {
		return Summary{}, fmt.Errorf("active providers: %w", err)
	}

	summary := Summary{ProviderCount: len(activeProviders)}
	contentMutated := false
	defer func() {
		if contentMutated {
			s.cacheInvalidator.Invalidate()
		}
	}()

	for _, provider := range activeProviders {
		run := domain.ProviderSyncRun{
			ProviderID: provider.ID,
			StartedAt:  s.now(),
		}
		client, ok := s.clients[provider.Code]
		if !ok {
			summary.FailedProviders++
			failRun(&run, s.now(), fmt.Sprintf("no provider client is registered for provider code %q", provider.Code))
			if err := s.saveRun(ctx, run); err != nil {
				return Summary{}, err
			}
			continue
		}

		items, err := client.Fetch(ctx)
		if err != nil {
			if errors.Is(err, context.Canceled) || errors.Is(err, context.DeadlineExceeded) {
				return Summary{}, fmt.Errorf("fetch content for provider %q: %w", provider.Code, err)
			}
			summary.FailedProviders++
			failRun(&run, s.now(), err.Error())
			if err := s.saveRun(ctx, run); err != nil {
				return Summary{}, err
			}
			continue
		}

		summary.SucceededProviders++
		run.TotalItems = len(items)
		for _, item := range items {
			summary.TotalItems++
			score, err := s.scorer.Calculate(item.Type, item.Metrics, item.PublishedAt)
			if err != nil {
				run.FailedItems++
				summary.FailedItems++
				continue
			}
			if err := s.store.UpsertContent(ctx, provider, item, score); err != nil {
				run.FailedItems++
				failure := fmt.Errorf("upsert content for provider %q item %q: %w", provider.Code, item.ExternalID, err)
				failRun(&run, s.now(), failure.Error())
				if err := s.saveRun(ctx, run); err != nil {
					return Summary{}, errors.Join(failure, err)
				}
				return Summary{}, failure
			}

			contentMutated = true
			run.SucceededItems++
			summary.SucceededItems++
		}

		run.Status = domain.SyncCompleted
		run.CompletedAt = s.now()
		if err := s.saveRun(ctx, run); err != nil {
			return Summary{}, err
		}
	}

	if !contentMutated {
		s.cacheInvalidator.Invalidate()
	}
	return summary, nil
}

func (s *Service) saveRun(ctx context.Context, run domain.ProviderSyncRun) error {
	if err := s.store.SaveSyncRun(ctx, run); err != nil {
		return fmt.Errorf("save provider %q sync run: %w", run.ProviderID, err)
	}

	return nil
}

func failRun(r *domain.ProviderSyncRun, completedAt time.Time, message string) {
	r.CompletedAt = completedAt
	r.Status = domain.SyncFailed
	r.ErrorMessage = message
}

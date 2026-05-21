package sync

import (
	"context"
	"errors"
	"reflect"
	"testing"
	"time"

	"github.com/MertOmgen/search-engine/go-search-engine/internal/domain"
	"github.com/MertOmgen/search-engine/go-search-engine/internal/providers"
)

func TestSyncBootstrapsMissingDefaultProviders(t *testing.T) {
	defaults := []providers.Definition{{
		Name:    "JSON Provider",
		Code:    "json-provider",
		BaseURL: "https://provider.test/json",
	}}
	store := &fakeStore{
		activeProviders: []domain.Provider{{
			ID:       "provider-1",
			Code:     "json-provider",
			IsActive: true,
		}},
	}
	service := newTestService(store, []providers.Client{
		&fakeClient{code: "json-provider"},
	}, defaults, &fakeInvalidator{})

	summary, err := service.Run(context.Background())
	if err != nil {
		t.Fatalf("Run() error = %v", err)
	}

	if !reflect.DeepEqual(store.ensuredDefaults, defaults) {
		t.Errorf("EnsureDefaultProviders() definitions = %+v, want %+v", store.ensuredDefaults, defaults)
	}
	if !reflect.DeepEqual(store.calls[:2], []string{"ensure defaults", "active providers"}) {
		t.Errorf("store calls = %v, want defaults before active provider read", store.calls)
	}
	if summary.ProviderCount != 1 || summary.SucceededProviders != 1 {
		t.Errorf("Run() summary = %+v, want one succeeded provider", summary)
	}
}

func TestSyncUpsertsScoredItemsAndInvalidatesCache(t *testing.T) {
	now := time.Date(2026, time.May, 21, 12, 0, 0, 0, time.UTC)
	provider := domain.Provider{
		ID:       "provider-1",
		Name:     "JSON Provider",
		Code:     "json-provider",
		IsActive: true,
	}
	item := domain.ContentInput{
		ProviderCode: "json-provider",
		ExternalID:   "video-1",
		Title:        "Scored content",
		Type:         domain.Video,
		PublishedAt:  now.Add(-24 * time.Hour),
		Metrics: domain.ContentMetrics{
			Views: 1_000,
			Likes: 50,
		},
	}
	store := &fakeStore{activeProviders: []domain.Provider{provider}}
	invalidator := &fakeInvalidator{}
	service := newTestService(store, []providers.Client{
		&fakeClient{
			code:  "json-provider",
			items: []domain.ContentInput{item},
		},
	}, nil, invalidator)

	summary, err := service.Run(context.Background())
	if err != nil {
		t.Fatalf("Run() error = %v", err)
	}

	if len(store.upserts) != 1 {
		t.Fatalf("UpsertContent() calls = %d, want 1", len(store.upserts))
	}
	upsert := store.upserts[0]
	if upsert.provider != provider {
		t.Errorf("UpsertContent() provider = %+v, want %+v", upsert.provider, provider)
	}
	if !reflect.DeepEqual(upsert.item, item) {
		t.Errorf("UpsertContent() item = %+v, want %+v", upsert.item, item)
	}
	if upsert.score.Final != 7.75 || !upsert.score.ScoredAt.Equal(now) {
		t.Errorf("UpsertContent() score = %+v, want final score 7.75 at %v", upsert.score, now)
	}
	if len(store.syncRuns) != 1 {
		t.Fatalf("SaveSyncRun() calls = %d, want 1", len(store.syncRuns))
	}
	run := store.syncRuns[0]
	if run.ProviderID != provider.ID || run.Status != domain.SyncCompleted {
		t.Errorf("saved run = %+v, want completed run for %q", run, provider.ID)
	}
	if run.TotalItems != 1 || run.SucceededItems != 1 || run.FailedItems != 0 {
		t.Errorf("saved run item counts = %+v, want 1 total and 1 succeeded", run)
	}
	if invalidator.calls != 1 {
		t.Errorf("cache Invalidate() calls = %d, want 1", invalidator.calls)
	}
	wantSummary := Summary{
		ProviderCount:      1,
		SucceededProviders: 1,
		TotalItems:         1,
		SucceededItems:     1,
	}
	if summary != wantSummary {
		t.Errorf("Run() summary = %+v, want %+v", summary, wantSummary)
	}
}

func TestSyncRecordsFailedProviderRun(t *testing.T) {
	now := time.Date(2026, time.May, 21, 12, 0, 0, 0, time.UTC)
	provider := domain.Provider{
		ID:       "provider-1",
		Code:     "json-provider",
		IsActive: true,
	}
	store := &fakeStore{activeProviders: []domain.Provider{provider}}
	fetchErr := errors.New("provider is unavailable")
	service := newTestService(store, []providers.Client{
		&fakeClient{code: "json-provider", fetchErr: fetchErr},
	}, nil, &fakeInvalidator{})

	summary, err := service.Run(context.Background())
	if err != nil {
		t.Fatalf("Run() error = %v", err)
	}

	if len(store.syncRuns) != 1 {
		t.Fatalf("SaveSyncRun() calls = %d, want 1", len(store.syncRuns))
	}
	run := store.syncRuns[0]
	if run.ProviderID != provider.ID || run.Status != domain.SyncFailed {
		t.Errorf("saved run = %+v, want failed run for %q", run, provider.ID)
	}
	if run.ErrorMessage != fetchErr.Error() {
		t.Errorf("saved run ErrorMessage = %q, want %q", run.ErrorMessage, fetchErr)
	}
	if !run.StartedAt.Equal(now) || !run.CompletedAt.Equal(now) {
		t.Errorf("saved run timestamps = %v to %v, want %v", run.StartedAt, run.CompletedAt, now)
	}
	wantSummary := Summary{ProviderCount: 1, FailedProviders: 1}
	if summary != wantSummary {
		t.Errorf("Run() summary = %+v, want %+v", summary, wantSummary)
	}
}

func newTestService(store Store, clients []providers.Client, defaults []providers.Definition, invalidator *fakeInvalidator) *Service {
	now := func() time.Time {
		return time.Date(2026, time.May, 21, 12, 0, 0, 0, time.UTC)
	}

	return NewService(store, clients, defaults, domain.NewScoreService(now), invalidator, now)
}

type fakeStore struct {
	calls           []string
	ensuredDefaults []providers.Definition
	activeProviders []domain.Provider
	upserts         []contentUpsert
	syncRuns        []domain.ProviderSyncRun
}

func (s *fakeStore) EnsureDefaultProviders(_ context.Context, definitions []providers.Definition) error {
	s.calls = append(s.calls, "ensure defaults")
	s.ensuredDefaults = append([]providers.Definition(nil), definitions...)
	return nil
}

func (s *fakeStore) ActiveProviders(context.Context) ([]domain.Provider, error) {
	s.calls = append(s.calls, "active providers")
	return append([]domain.Provider(nil), s.activeProviders...), nil
}

func (s *fakeStore) UpsertContent(_ context.Context, provider domain.Provider, item domain.ContentInput, score domain.ContentScore) error {
	s.upserts = append(s.upserts, contentUpsert{
		provider: provider,
		item:     item,
		score:    score,
	})
	return nil
}

func (s *fakeStore) SaveSyncRun(_ context.Context, run domain.ProviderSyncRun) error {
	s.syncRuns = append(s.syncRuns, run)
	return nil
}

type contentUpsert struct {
	provider domain.Provider
	item     domain.ContentInput
	score    domain.ContentScore
}

type fakeClient struct {
	code     string
	items    []domain.ContentInput
	fetchErr error
}

func (c *fakeClient) Code() string {
	return c.code
}

func (c *fakeClient) Fetch(context.Context) ([]domain.ContentInput, error) {
	return append([]domain.ContentInput(nil), c.items...), c.fetchErr
}

type fakeInvalidator struct {
	calls int
}

func (i *fakeInvalidator) Invalidate() {
	i.calls++
}

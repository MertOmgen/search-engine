package sync

import (
	"context"
	"errors"
	"fmt"
	"reflect"
	"strings"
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

func TestSyncRecordsScorerRejectedItems(t *testing.T) {
	provider := domain.Provider{
		ID:       "provider-1",
		Code:     "json-provider",
		IsActive: true,
	}
	rejectedItem := domain.ContentInput{
		ProviderCode: provider.Code,
		ExternalID:   "podcast-1",
		Title:        "Unsupported content",
		Type:         "podcast",
		PublishedAt:  time.Date(2026, time.May, 20, 12, 0, 0, 0, time.UTC),
	}
	store := &fakeStore{activeProviders: []domain.Provider{provider}}
	service := newTestService(store, []providers.Client{
		&fakeClient{code: provider.Code, items: []domain.ContentInput{rejectedItem}},
	}, nil, &fakeInvalidator{})

	summary, err := service.Run(context.Background())
	if err != nil {
		t.Fatalf("Run() error = %v", err)
	}

	if len(store.upserts) != 0 {
		t.Errorf("UpsertContent() calls = %d, want scorer-rejected item skipped", len(store.upserts))
	}
	if len(store.syncRuns) != 1 {
		t.Fatalf("SaveSyncRun() calls = %d, want completed run", len(store.syncRuns))
	}
	run := store.syncRuns[0]
	if run.Status != domain.SyncCompleted || run.TotalItems != 1 || run.SucceededItems != 0 || run.FailedItems != 1 {
		t.Errorf("saved run = %+v, want completed run with one scorer rejection", run)
	}
	wantSummary := Summary{
		ProviderCount:      1,
		SucceededProviders: 1,
		TotalItems:         1,
		FailedItems:        1,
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

func TestSyncContinuesAfterFailedProvider(t *testing.T) {
	failedProvider := domain.Provider{
		ID:       "provider-1",
		Code:     "unavailable-provider",
		IsActive: true,
	}
	successfulProvider := domain.Provider{
		ID:       "provider-2",
		Code:     "json-provider",
		IsActive: true,
	}
	item := domain.ContentInput{
		ProviderCode: successfulProvider.Code,
		ExternalID:   "video-1",
		Title:        "Content after outage",
		Type:         domain.Video,
		PublishedAt:  time.Date(2026, time.May, 20, 12, 0, 0, 0, time.UTC),
		Metrics: domain.ContentMetrics{
			Views: 1_000,
			Likes: 50,
		},
	}
	store := &fakeStore{activeProviders: []domain.Provider{failedProvider, successfulProvider}}
	service := newTestService(store, []providers.Client{
		&fakeClient{code: failedProvider.Code, fetchErr: errors.New("provider is unavailable")},
		&fakeClient{code: successfulProvider.Code, items: []domain.ContentInput{item}},
	}, nil, &fakeInvalidator{})

	summary, err := service.Run(context.Background())
	if err != nil {
		t.Fatalf("Run() error = %v", err)
	}

	if len(store.upserts) != 1 || store.upserts[0].provider != successfulProvider {
		t.Errorf("UpsertContent() calls = %+v, want successful provider item", store.upserts)
	}
	if len(store.syncRuns) != 2 {
		t.Fatalf("SaveSyncRun() calls = %d, want failed and completed runs", len(store.syncRuns))
	}
	if store.syncRuns[0].ProviderID != failedProvider.ID || store.syncRuns[0].Status != domain.SyncFailed {
		t.Errorf("first saved run = %+v, want failed run for %q", store.syncRuns[0], failedProvider.ID)
	}
	if store.syncRuns[1].ProviderID != successfulProvider.ID || store.syncRuns[1].Status != domain.SyncCompleted {
		t.Errorf("second saved run = %+v, want completed run for %q", store.syncRuns[1], successfulProvider.ID)
	}
	wantSummary := Summary{
		ProviderCount:      2,
		SucceededProviders: 1,
		FailedProviders:    1,
		TotalItems:         1,
		SucceededItems:     1,
	}
	if summary != wantSummary {
		t.Errorf("Run() summary = %+v, want %+v", summary, wantSummary)
	}
}

func TestSyncContinuesAfterProviderFetchTimeoutWithActiveCallerContext(t *testing.T) {
	timedOutProvider := domain.Provider{
		ID:       "provider-1",
		Code:     "timed-out-provider",
		IsActive: true,
	}
	successfulProvider := domain.Provider{
		ID:       "provider-2",
		Code:     "json-provider",
		IsActive: true,
	}
	item := domain.ContentInput{
		ProviderCode: successfulProvider.Code,
		ExternalID:   "video-1",
		Title:        "Content after provider timeout",
		Type:         domain.Video,
		PublishedAt:  time.Date(2026, time.May, 20, 12, 0, 0, 0, time.UTC),
		Metrics: domain.ContentMetrics{
			Views: 1_000,
			Likes: 50,
		},
	}
	fetchErr := fmt.Errorf(
		"provider timeout: %w: %w",
		domain.ErrProviderUnavailable,
		context.DeadlineExceeded,
	)
	store := &fakeStore{activeProviders: []domain.Provider{timedOutProvider, successfulProvider}}
	service := newTestService(store, []providers.Client{
		&fakeClient{code: timedOutProvider.Code, fetchErr: fetchErr},
		&fakeClient{code: successfulProvider.Code, items: []domain.ContentInput{item}},
	}, nil, &fakeInvalidator{})

	summary, err := service.Run(context.Background())
	if err != nil {
		t.Fatalf("Run() error = %v", err)
	}

	if len(store.upserts) != 1 || store.upserts[0].provider != successfulProvider {
		t.Errorf("UpsertContent() calls = %+v, want later provider item", store.upserts)
	}
	if len(store.syncRuns) != 2 {
		t.Fatalf("SaveSyncRun() calls = %d, want failed and completed runs", len(store.syncRuns))
	}
	if store.syncRuns[0].ProviderID != timedOutProvider.ID || store.syncRuns[0].Status != domain.SyncFailed {
		t.Errorf("first saved run = %+v, want failed run for %q", store.syncRuns[0], timedOutProvider.ID)
	}
	if store.syncRuns[0].ErrorMessage != fetchErr.Error() {
		t.Errorf("first saved run error = %q, want %q", store.syncRuns[0].ErrorMessage, fetchErr)
	}
	if store.syncRuns[1].ProviderID != successfulProvider.ID || store.syncRuns[1].Status != domain.SyncCompleted {
		t.Errorf("second saved run = %+v, want completed run for %q", store.syncRuns[1], successfulProvider.ID)
	}
	wantSummary := Summary{
		ProviderCount:      2,
		SucceededProviders: 1,
		FailedProviders:    1,
		TotalItems:         1,
		SucceededItems:     1,
	}
	if summary != wantSummary {
		t.Errorf("Run() summary = %+v, want %+v", summary, wantSummary)
	}
}

func TestSyncReturnsFetchContextErrors(t *testing.T) {
	tests := []struct {
		name       string
		fetchErr   error
		runContext func(t *testing.T) context.Context
		wantErr    error
	}{
		{
			name:     "canceled",
			fetchErr: fmt.Errorf("fetch stopped: %w", context.Canceled),
			runContext: func(t *testing.T) context.Context {
				t.Helper()
				ctx, cancel := context.WithCancel(context.Background())
				cancel()
				return ctx
			},
			wantErr: context.Canceled,
		},
		{
			name:     "deadline exceeded",
			fetchErr: fmt.Errorf("fetch stopped: %w", context.DeadlineExceeded),
			runContext: func(t *testing.T) context.Context {
				t.Helper()
				ctx, cancel := context.WithDeadline(context.Background(), time.Now().Add(-time.Second))
				t.Cleanup(cancel)
				return ctx
			},
			wantErr: context.DeadlineExceeded,
		},
	}

	for _, tt := range tests {
		t.Run(tt.name, func(t *testing.T) {
			provider := domain.Provider{
				ID:       "provider-1",
				Code:     "json-provider",
				IsActive: true,
			}
			store := &fakeStore{activeProviders: []domain.Provider{provider}}
			service := newTestService(store, []providers.Client{
				&fakeClient{
					code:     provider.Code,
					fetchErr: tt.fetchErr,
				},
			}, nil, &fakeInvalidator{})

			_, err := service.Run(tt.runContext(t))
			if !errors.Is(err, tt.wantErr) {
				t.Fatalf("Run() error = %v, want %v", err, tt.wantErr)
			}
			if len(store.syncRuns) != 0 {
				t.Errorf("SaveSyncRun() calls = %d, want context error returned without failed run", len(store.syncRuns))
			}
		})
	}
}

func TestSyncRecordsFailedProviderRunWhenUpsertFails(t *testing.T) {
	provider := domain.Provider{
		ID:       "provider-1",
		Code:     "json-provider",
		IsActive: true,
	}
	item := domain.ContentInput{
		ProviderCode: provider.Code,
		ExternalID:   "video-1",
		Title:        "Write failure",
		Type:         domain.Video,
		PublishedAt:  time.Date(2026, time.May, 20, 12, 0, 0, 0, time.UTC),
		Metrics: domain.ContentMetrics{
			Views: 1_000,
			Likes: 50,
		},
	}
	upsertErr := errors.New("content write failed")
	store := &fakeStore{
		activeProviders: []domain.Provider{provider},
		upsertErr:       upsertErr,
	}
	service := newTestService(store, []providers.Client{
		&fakeClient{code: provider.Code, items: []domain.ContentInput{item}},
	}, nil, &fakeInvalidator{})

	_, err := service.Run(context.Background())
	if !errors.Is(err, upsertErr) {
		t.Fatalf("Run() error = %v, want upsert failure", err)
	}
	if len(store.syncRuns) != 1 {
		t.Fatalf("SaveSyncRun() calls = %d, want failed run", len(store.syncRuns))
	}
	run := store.syncRuns[0]
	if run.ProviderID != provider.ID || run.Status != domain.SyncFailed {
		t.Errorf("saved run = %+v, want failed run for %q", run, provider.ID)
	}
	if run.TotalItems != 1 || run.SucceededItems != 0 || run.FailedItems != 1 {
		t.Errorf("saved run item counts = %+v, want failed item recorded", run)
	}
	if !strings.Contains(run.ErrorMessage, item.ExternalID) || !strings.Contains(run.ErrorMessage, upsertErr.Error()) {
		t.Errorf("saved run ErrorMessage = %q, want item and upsert error context", run.ErrorMessage)
	}
}

func TestSyncInvalidatesCacheAfterSuccessfulUpsertBeforeSaveFailure(t *testing.T) {
	provider := domain.Provider{
		ID:       "provider-1",
		Code:     "json-provider",
		IsActive: true,
	}
	item := domain.ContentInput{
		ProviderCode: provider.Code,
		ExternalID:   "video-1",
		Title:        "Written before save failure",
		Type:         domain.Video,
		PublishedAt:  time.Date(2026, time.May, 20, 12, 0, 0, 0, time.UTC),
		Metrics: domain.ContentMetrics{
			Views: 1_000,
			Likes: 50,
		},
	}
	saveErr := errors.New("sync run write failed")
	store := &fakeStore{
		activeProviders: []domain.Provider{provider},
		saveErr:         saveErr,
	}
	invalidator := &fakeInvalidator{}
	service := newTestService(store, []providers.Client{
		&fakeClient{code: provider.Code, items: []domain.ContentInput{item}},
	}, nil, invalidator)

	_, err := service.Run(context.Background())
	if !errors.Is(err, saveErr) {
		t.Fatalf("Run() error = %v, want sync run save failure", err)
	}
	if len(store.upserts) != 1 {
		t.Fatalf("UpsertContent() calls = %d, want content written before save failure", len(store.upserts))
	}
	if invalidator.calls != 1 {
		t.Errorf("cache Invalidate() calls = %d, want successful content mutation invalidated", invalidator.calls)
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
	upsertErr       error
	saveErr         error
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
	return s.upsertErr
}

func (s *fakeStore) SaveSyncRun(_ context.Context, run domain.ProviderSyncRun) error {
	s.syncRuns = append(s.syncRuns, run)
	return s.saveErr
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

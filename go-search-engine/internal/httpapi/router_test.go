package httpapi

import (
	"context"
	"encoding/json"
	"errors"
	"net/http"
	"net/http/httptest"
	"reflect"
	"testing"
	"time"

	"github.com/MertOmgen/search-engine/go-search-engine/internal/content"
	"github.com/MertOmgen/search-engine/go-search-engine/internal/domain"
	contentsync "github.com/MertOmgen/search-engine/go-search-engine/internal/sync"
)

func TestSearchReturnsPage(t *testing.T) {
	publishedAt := time.Date(2026, time.May, 22, 10, 30, 0, 0, time.UTC)
	want := content.Page{
		Items: []content.SearchItem{{
			ID:           "content-1",
			ProviderCode: "json-provider",
			ExternalID:   "go-search",
			Title:        "Go search APIs",
			Type:         "video",
			FinalScore:   19.5,
			PublishedAt:  publishedAt,
			Tags:         []string{"go", "api"},
		}},
		Page:       1,
		PageSize:   20,
		TotalCount: 1,
	}
	service := &fakeContentService{searchPage: want}
	router := NewRouter(service, &fakeSyncService{}, &fakeSyncRunReader{}, healthy)

	request := httptest.NewRequest(http.MethodGet, "/api/contents/search?q=go&type=video", nil)
	response := httptest.NewRecorder()

	router.ServeHTTP(response, request)

	if response.Code != http.StatusOK {
		t.Fatalf("status = %d, want %d", response.Code, http.StatusOK)
	}

	got := decodeJSONMap(t, response)
	assertJSONKeys(t, got, "items", "page", "pageSize", "totalCount")
	items, ok := got["items"].([]any)
	if !ok || len(items) != 1 {
		t.Fatalf("items = %#v, want one item", got["items"])
	}
	item, ok := items[0].(map[string]any)
	if !ok {
		t.Fatalf("item = %#v, want object", items[0])
	}
	assertJSONKeys(t, item, "id", "providerCode", "externalId", "title", "type", "finalScore", "publishedAt", "tags")
	if got["page"] != float64(want.Page) || got["pageSize"] != float64(want.PageSize) || got["totalCount"] != float64(want.TotalCount) {
		t.Errorf("page response = %#v, want page metadata %#v", got, want)
	}
	if item["providerCode"] != "json-provider" || item["externalId"] != "go-search" || item["publishedAt"] != publishedAt.Format(time.RFC3339) {
		t.Errorf("item = %#v, want provider, external id, and publication timestamp", item)
	}

	wantRequest := content.SearchRequest{
		Query:         "go",
		Type:          "video",
		SortBy:        "finalScore",
		SortDirection: "desc",
		Page:          1,
		PageSize:      20,
	}
	if !reflect.DeepEqual(service.searchRequest, wantRequest) {
		t.Errorf("Search() request = %#v, want %#v", service.searchRequest, wantRequest)
	}
}

func TestSearchRejectsUnsupportedEnums(t *testing.T) {
	tests := []struct {
		name  string
		query string
	}{
		{name: "type", query: "type=podcast"},
		{name: "sort by", query: "sortBy=title"},
		{name: "sort direction", query: "sortDirection=sideways"},
	}

	for _, test := range tests {
		t.Run(test.name, func(t *testing.T) {
			service := &fakeContentService{}
			router := NewRouter(service, &fakeSyncService{}, &fakeSyncRunReader{}, healthy)

			request := httptest.NewRequest(http.MethodGet, "/api/contents/search?"+test.query, nil)
			response := httptest.NewRecorder()

			router.ServeHTTP(response, request)

			if response.Code != http.StatusBadRequest {
				t.Fatalf("status = %d, want %d", response.Code, http.StatusBadRequest)
			}

			var got problem
			if err := json.NewDecoder(response.Body).Decode(&got); err != nil {
				t.Fatalf("decode response: %v", err)
			}
			if got.Code != "validation" {
				t.Errorf("error code = %q, want %q", got.Code, "validation")
			}
			if service.searchCalls != 0 {
				t.Errorf("Search() calls = %d, want 0", service.searchCalls)
			}
		})
	}
}

func TestSearchHidesUnexpectedErrorMessage(t *testing.T) {
	service := &fakeContentService{searchErr: errors.New("postgres password leaked")}
	router := NewRouter(service, &fakeSyncService{}, &fakeSyncRunReader{}, healthy)

	request := httptest.NewRequest(http.MethodGet, "/api/contents/search", nil)
	response := httptest.NewRecorder()

	router.ServeHTTP(response, request)

	if response.Code != http.StatusInternalServerError {
		t.Fatalf("status = %d, want %d", response.Code, http.StatusInternalServerError)
	}

	var got problem
	if err := json.NewDecoder(response.Body).Decode(&got); err != nil {
		t.Fatalf("decode response: %v", err)
	}
	if got.Code != "internal" || got.Message != "internal server error" {
		t.Errorf("problem = %#v, want stable internal problem", got)
	}
}

func TestDetailsReturnsExplicitWireFields(t *testing.T) {
	publishedAt := time.Date(2026, time.May, 22, 9, 0, 0, 0, time.UTC)
	scoredAt := publishedAt.Add(time.Minute)
	service := &fakeContentService{details: domain.Content{
		ID:          "content-1",
		ProviderID:  "provider-1",
		ExternalID:  "external-1",
		Title:       "Details",
		Description: "Detailed content",
		Type:        domain.Article,
		PublishedAt: publishedAt,
		Metrics: domain.ContentMetrics{
			Views:       11,
			Likes:       3,
			ReadingTime: 7,
			Reactions:   5,
			Comments:    2,
		},
		Score: domain.ContentScore{
			Base:        1,
			Freshness:   2,
			Interaction: 3,
			Final:       6,
			ScoredAt:    scoredAt,
		},
		Tags:       []string{"go", "details"},
		RawPayload: `{"source":"provider"}`,
	}}
	router := NewRouter(service, &fakeSyncService{}, &fakeSyncRunReader{}, healthy)

	request := httptest.NewRequest(http.MethodGet, "/api/contents/content-1", nil)
	response := httptest.NewRecorder()

	router.ServeHTTP(response, request)

	if response.Code != http.StatusOK {
		t.Fatalf("status = %d, want %d", response.Code, http.StatusOK)
	}

	got := decodeJSONMap(t, response)
	assertJSONKeys(t, got, "id", "providerId", "externalId", "title", "description", "type", "publishedAt", "metrics", "score", "tags", "rawPayload")
	metrics, ok := got["metrics"].(map[string]any)
	if !ok {
		t.Fatalf("metrics = %#v, want object", got["metrics"])
	}
	assertJSONKeys(t, metrics, "views", "likes", "readingTime", "reactions", "comments")
	score, ok := got["score"].(map[string]any)
	if !ok {
		t.Fatalf("score = %#v, want object", got["score"])
	}
	assertJSONKeys(t, score, "base", "freshness", "interaction", "final", "scoredAt")
	if got["providerId"] != "provider-1" || got["publishedAt"] != publishedAt.Format(time.RFC3339) || score["scoredAt"] != scoredAt.Format(time.RFC3339) {
		t.Errorf("details = %#v, want explicit detail values", got)
	}
}

func TestDetailsMapsNotFound(t *testing.T) {
	service := &fakeContentService{detailsErr: domain.ErrNotFound}
	router := NewRouter(service, &fakeSyncService{}, &fakeSyncRunReader{}, healthy)

	request := httptest.NewRequest(http.MethodGet, "/api/contents/missing-content", nil)
	response := httptest.NewRecorder()

	router.ServeHTTP(response, request)

	if response.Code != http.StatusNotFound {
		t.Fatalf("status = %d, want %d", response.Code, http.StatusNotFound)
	}

	var got problem
	if err := json.NewDecoder(response.Body).Decode(&got); err != nil {
		t.Fatalf("decode response: %v", err)
	}
	if got.Code != "not_found" {
		t.Errorf("error code = %q, want %q", got.Code, "not_found")
	}
}

func TestSyncReturnsSummary(t *testing.T) {
	want := contentsync.Summary{
		ProviderCount:      2,
		SucceededProviders: 1,
		FailedProviders:    1,
		TotalItems:         3,
		SucceededItems:     2,
		FailedItems:        1,
	}
	service := &fakeSyncService{summary: want}
	router := NewRouter(&fakeContentService{}, service, &fakeSyncRunReader{}, healthy)

	request := httptest.NewRequest(http.MethodPost, "/api/providers/sync", nil)
	response := httptest.NewRecorder()

	router.ServeHTTP(response, request)

	if response.Code != http.StatusOK {
		t.Fatalf("status = %d, want %d", response.Code, http.StatusOK)
	}

	got := decodeJSONMap(t, response)
	assertJSONKeys(t, got, "providerCount", "succeededProviders", "failedProviders", "totalItems", "succeededItems", "failedItems")
	if got["providerCount"] != float64(want.ProviderCount) || got["failedItems"] != float64(want.FailedItems) {
		t.Errorf("summary = %#v, want %#v", got, want)
	}
	if service.runs != 1 {
		t.Errorf("Run() calls = %d, want 1", service.runs)
	}
}

func TestRouterRegistersCaseStudyEndpoints(t *testing.T) {
	router := NewRouter(&fakeContentService{}, &fakeSyncService{}, &fakeSyncRunReader{}, healthy)

	tests := []struct {
		name   string
		method string
		path   string
	}{
		{name: "provider sync", method: http.MethodPost, path: "/api/providers/sync"},
		{name: "health", method: http.MethodGet, path: "/health"},
	}

	for _, test := range tests {
		t.Run(test.name, func(t *testing.T) {
			request := httptest.NewRequest(test.method, test.path, nil)
			response := httptest.NewRecorder()

			router.ServeHTTP(response, request)

			if response.Code != http.StatusOK {
				t.Fatalf("%s %s status = %d, want %d", test.method, test.path, response.Code, http.StatusOK)
			}
		})
	}
}

func TestSyncRunsReturnsExplicitWireFields(t *testing.T) {
	startedAt := time.Date(2026, time.May, 22, 8, 0, 0, 0, time.UTC)
	completedAt := startedAt.Add(2 * time.Minute)
	reader := &fakeSyncRunReader{runs: []domain.ProviderSyncRun{{
		ID:             "run-1",
		ProviderID:     "provider-1",
		StartedAt:      startedAt,
		CompletedAt:    completedAt,
		Status:         domain.SyncFailed,
		TotalItems:     4,
		SucceededItems: 3,
		FailedItems:    1,
		ErrorMessage:   "provider unavailable",
	}}}
	router := NewRouter(&fakeContentService{}, &fakeSyncService{}, reader, healthy)

	request := httptest.NewRequest(http.MethodGet, "/api/providers/sync-runs?limit=7", nil)
	response := httptest.NewRecorder()

	router.ServeHTTP(response, request)

	if response.Code != http.StatusOK {
		t.Fatalf("status = %d, want %d", response.Code, http.StatusOK)
	}

	got := decodeJSONArray(t, response)
	if len(got) != 1 {
		t.Fatalf("runs = %#v, want one run", got)
	}
	assertJSONKeys(t, got[0], "id", "providerId", "startedAt", "completedAt", "status", "totalItems", "succeededItems", "failedItems", "errorMessage")
	if got[0]["providerId"] != "provider-1" || got[0]["startedAt"] != startedAt.Format(time.RFC3339) || got[0]["completedAt"] != completedAt.Format(time.RFC3339) {
		t.Errorf("run = %#v, want explicit run values", got[0])
	}
	if reader.limit != 7 {
		t.Errorf("SyncRuns() limit = %d, want 7", reader.limit)
	}
}

func TestSyncRunsRejectsInvalidLimit(t *testing.T) {
	reader := &fakeSyncRunReader{}
	router := NewRouter(&fakeContentService{}, &fakeSyncService{}, reader, healthy)

	request := httptest.NewRequest(http.MethodGet, "/api/providers/sync-runs?limit=zero", nil)
	response := httptest.NewRecorder()

	router.ServeHTTP(response, request)

	if response.Code != http.StatusBadRequest {
		t.Fatalf("status = %d, want %d", response.Code, http.StatusBadRequest)
	}

	var got problem
	if err := json.NewDecoder(response.Body).Decode(&got); err != nil {
		t.Fatalf("decode response: %v", err)
	}
	if got.Code != "validation" {
		t.Errorf("error code = %q, want %q", got.Code, "validation")
	}
	if reader.calls != 0 {
		t.Errorf("SyncRuns() calls = %d, want 0", reader.calls)
	}
}

func TestHealthReturnsOK(t *testing.T) {
	router := NewRouter(&fakeContentService{}, &fakeSyncService{}, &fakeSyncRunReader{}, healthy)

	request := httptest.NewRequest(http.MethodGet, "/health", nil)
	response := httptest.NewRecorder()

	router.ServeHTTP(response, request)

	if response.Code != http.StatusOK {
		t.Fatalf("status = %d, want %d", response.Code, http.StatusOK)
	}
}

func TestHealthHidesUnexpectedCheckError(t *testing.T) {
	router := NewRouter(&fakeContentService{}, &fakeSyncService{}, &fakeSyncRunReader{}, func(context.Context) error {
		return errors.New("database DSN leaked")
	})

	request := httptest.NewRequest(http.MethodGet, "/health", nil)
	response := httptest.NewRecorder()

	router.ServeHTTP(response, request)

	if response.Code != http.StatusInternalServerError {
		t.Fatalf("status = %d, want %d", response.Code, http.StatusInternalServerError)
	}

	var got problem
	if err := json.NewDecoder(response.Body).Decode(&got); err != nil {
		t.Fatalf("decode response: %v", err)
	}
	if got.Code != "internal" || got.Message != "internal server error" {
		t.Errorf("problem = %#v, want stable internal problem", got)
	}
}

func healthy(context.Context) error {
	return nil
}

type fakeContentService struct {
	searchPage    content.Page
	searchErr     error
	searchRequest content.SearchRequest
	searchCalls   int
	details       domain.Content
	detailsErr    error
}

func (s *fakeContentService) Search(_ context.Context, request content.SearchRequest) (content.Page, error) {
	s.searchCalls++
	s.searchRequest = request
	return s.searchPage, s.searchErr
}

func (s *fakeContentService) Details(context.Context, string) (domain.Content, error) {
	return s.details, s.detailsErr
}

type fakeSyncService struct {
	summary contentsync.Summary
	err     error
	runs    int
}

func (s *fakeSyncService) Run(context.Context) (contentsync.Summary, error) {
	s.runs++
	return s.summary, s.err
}

type fakeSyncRunReader struct {
	runs  []domain.ProviderSyncRun
	err   error
	calls int
	limit int
}

func (r *fakeSyncRunReader) SyncRuns(_ context.Context, limit int) ([]domain.ProviderSyncRun, error) {
	r.calls++
	r.limit = limit
	return r.runs, r.err
}

func decodeJSONMap(t *testing.T, response *httptest.ResponseRecorder) map[string]any {
	t.Helper()

	var got map[string]any
	if err := json.NewDecoder(response.Body).Decode(&got); err != nil {
		t.Fatalf("decode response: %v", err)
	}

	return got
}

func decodeJSONArray(t *testing.T, response *httptest.ResponseRecorder) []map[string]any {
	t.Helper()

	var got []map[string]any
	if err := json.NewDecoder(response.Body).Decode(&got); err != nil {
		t.Fatalf("decode response: %v", err)
	}

	return got
}

func assertJSONKeys(t *testing.T, got map[string]any, want ...string) {
	t.Helper()

	keys := make([]string, 0, len(got))
	for key := range got {
		keys = append(keys, key)
	}
	if !reflect.DeepEqual(keysFor(want), keysFor(keys)) {
		t.Errorf("JSON keys = %v, want %v", keysFor(keys), keysFor(want))
	}
}

func keysFor(keys []string) map[string]bool {
	set := make(map[string]bool, len(keys))
	for _, key := range keys {
		set[key] = true
	}

	return set
}

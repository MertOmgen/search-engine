package httpapi

import (
	"context"
	"encoding/json"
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

	var got content.Page
	if err := json.NewDecoder(response.Body).Decode(&got); err != nil {
		t.Fatalf("decode response: %v", err)
	}
	if !reflect.DeepEqual(got, want) {
		t.Errorf("page = %#v, want %#v", got, want)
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

	var got contentsync.Summary
	if err := json.NewDecoder(response.Body).Decode(&got); err != nil {
		t.Fatalf("decode response: %v", err)
	}
	if !reflect.DeepEqual(got, want) {
		t.Errorf("summary = %#v, want %#v", got, want)
	}
	if service.runs != 1 {
		t.Errorf("Run() calls = %d, want 1", service.runs)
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

func healthy(context.Context) error {
	return nil
}

type fakeContentService struct {
	searchPage    content.Page
	searchErr     error
	searchRequest content.SearchRequest
	details       domain.Content
	detailsErr    error
}

func (s *fakeContentService) Search(_ context.Context, request content.SearchRequest) (content.Page, error) {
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
	runs []domain.ProviderSyncRun
	err  error
}

func (r *fakeSyncRunReader) SyncRuns(context.Context, int) ([]domain.ProviderSyncRun, error) {
	return r.runs, r.err
}

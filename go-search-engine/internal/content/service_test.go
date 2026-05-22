package content

import (
	"context"
	"errors"
	"fmt"
	"reflect"
	"testing"
	"time"

	"github.com/MertOmgen/search-engine/go-search-engine/internal/cache"
	"github.com/MertOmgen/search-engine/go-search-engine/internal/domain"
)

func TestServiceSearchValidatesPageAndPageSize(t *testing.T) {
	tests := []struct {
		name    string
		request SearchRequest
	}{
		{
			name:    "page",
			request: SearchRequest{Page: 0, PageSize: 10},
		},
		{
			name:    "page size",
			request: SearchRequest{Page: 1, PageSize: 0},
		},
		{
			name:    "page size over limit",
			request: SearchRequest{Page: 1, PageSize: 101},
		},
	}

	for _, tt := range tests {
		t.Run(tt.name, func(t *testing.T) {
			repository := &fakeRepository{}
			service := NewService(repository, cache.NewMemorySearchCache())

			_, err := service.Search(context.Background(), tt.request)
			if !errors.Is(err, domain.ErrValidation) {
				t.Fatalf("Search() error = %v, want ErrValidation", err)
			}
			if repository.searchCalls != 0 {
				t.Errorf("repository Search() calls = %d, want 0", repository.searchCalls)
			}
		})
	}
}

func TestServiceSearchCachesSuccessfulResult(t *testing.T) {
	publishedAt := time.Date(2026, time.May, 21, 12, 0, 0, 0, time.UTC)
	want := Page{
		Items: []SearchItem{{
			ID:           "content-1",
			ProviderCode: "json",
			ExternalID:   "article-1",
			Title:        "Cached search",
			Type:         "article",
			FinalScore:   42,
			PublishedAt:  publishedAt,
			Tags:         []string{"go"},
		}},
		Page:       1,
		PageSize:   10,
		TotalCount: 1,
	}
	repository := &fakeRepository{searchPage: want}
	service := NewService(repository, cache.NewMemorySearchCache())
	request := SearchRequest{Query: "cache", Page: 1, PageSize: 10}

	first, err := service.Search(context.Background(), request)
	if err != nil {
		t.Fatalf("Search() first error = %v", err)
	}
	second, err := service.Search(context.Background(), request)
	if err != nil {
		t.Fatalf("Search() second error = %v", err)
	}

	if !reflect.DeepEqual(first, want) {
		t.Errorf("Search() first = %#v, want %#v", first, want)
	}
	if !reflect.DeepEqual(second, want) {
		t.Errorf("Search() second = %#v, want %#v", second, want)
	}
	if repository.searchCalls != 1 {
		t.Errorf("repository Search() calls = %d, want 1", repository.searchCalls)
	}
}

func TestServiceSearchDoesNotCacheResultLoadedBeforeInvalidation(t *testing.T) {
	searchCache := cache.NewMemorySearchCache()
	searchStarted := make(chan struct{})
	releaseSearch := make(chan struct{})
	repository := &fakeRepository{
		searchPages: []Page{
			{
				Items:      []SearchItem{{Title: "stale search"}},
				Page:       1,
				PageSize:   10,
				TotalCount: 1,
			},
			{
				Items:      []SearchItem{{Title: "fresh search"}},
				Page:       1,
				PageSize:   10,
				TotalCount: 1,
			},
		},
		searchStarted: searchStarted,
		releaseSearch: releaseSearch,
	}
	service := NewService(repository, searchCache)
	request := SearchRequest{Query: "overlap", Page: 1, PageSize: 10}
	firstResult := make(chan searchResult, 1)

	go func() {
		page, err := service.Search(context.Background(), request)
		firstResult <- searchResult{page: page, err: err}
	}()

	<-searchStarted
	searchCache.Invalidate()
	close(releaseSearch)

	first := <-firstResult
	if first.err != nil {
		t.Fatalf("Search() overlapping error = %v", first.err)
	}

	second, err := service.Search(context.Background(), request)
	if err != nil {
		t.Fatalf("Search() after invalidation error = %v", err)
	}
	if got := second.Items[0].Title; got != "fresh search" {
		t.Errorf("Search() after invalidation title = %q, want %q", got, "fresh search")
	}
	if repository.searchCalls != 2 {
		t.Errorf("repository Search() calls = %d, want 2", repository.searchCalls)
	}
}

func TestServiceSearchDoesNotShareCachedPageSlices(t *testing.T) {
	repository := &fakeRepository{searchPage: Page{
		Items: []SearchItem{{
			Title: "Cached search",
			Tags:  []string{"go", "cache"},
		}},
		Page:       1,
		PageSize:   10,
		TotalCount: 1,
	}}
	service := NewService(repository, cache.NewMemorySearchCache())
	request := SearchRequest{Query: "snapshot", Page: 1, PageSize: 10}

	first, err := service.Search(context.Background(), request)
	if err != nil {
		t.Fatalf("Search() first error = %v", err)
	}
	first.Items[0].Title = "mutated repository result"
	first.Items[0].Tags[0] = "mutated repository tag"

	second, err := service.Search(context.Background(), request)
	if err != nil {
		t.Fatalf("Search() second error = %v", err)
	}
	if got := second.Items[0].Title; got != "Cached search" {
		t.Errorf("Search() second title = %q, want %q", got, "Cached search")
	}
	if got := second.Items[0].Tags[0]; got != "go" {
		t.Errorf("Search() second tag = %q, want %q", got, "go")
	}
	second.Items[0].Title = "mutated cached result"
	second.Items[0].Tags[1] = "mutated cached tag"

	third, err := service.Search(context.Background(), request)
	if err != nil {
		t.Fatalf("Search() third error = %v", err)
	}
	if got := third.Items[0].Title; got != "Cached search" {
		t.Errorf("Search() third title = %q, want %q", got, "Cached search")
	}
	if got := third.Items[0].Tags[1]; got != "cache" {
		t.Errorf("Search() third tag = %q, want %q", got, "cache")
	}
	if repository.searchCalls != 1 {
		t.Errorf("repository Search() calls = %d, want 1", repository.searchCalls)
	}
}

func TestServiceSearchDoesNotCacheFailedResult(t *testing.T) {
	repository := &fakeRepository{
		searchPage: Page{
			Items:      []SearchItem{{Title: "successful search"}},
			Page:       1,
			PageSize:   10,
			TotalCount: 1,
		},
		searchErr: errors.New("search failed"),
	}
	service := NewService(repository, cache.NewMemorySearchCache())
	request := SearchRequest{Query: "retry", Page: 1, PageSize: 10}

	if _, err := service.Search(context.Background(), request); err == nil {
		t.Fatal("Search() error = nil, want repository failure")
	}
	repository.searchErr = nil

	page, err := service.Search(context.Background(), request)
	if err != nil {
		t.Fatalf("Search() retry error = %v", err)
	}
	if got := page.Items[0].Title; got != "successful search" {
		t.Errorf("Search() retry title = %q, want %q", got, "successful search")
	}
	if repository.searchCalls != 2 {
		t.Errorf("repository Search() calls = %d, want 2", repository.searchCalls)
	}
}

func TestServiceDetailsMapsRepositoryNotFound(t *testing.T) {
	service := NewService(
		&fakeRepository{detailsErr: fmt.Errorf("repository details: %w", domain.ErrNotFound)},
		cache.NewMemorySearchCache(),
	)

	_, err := service.Details(context.Background(), "missing")
	if !errors.Is(err, domain.ErrNotFound) {
		t.Fatalf("Details() error = %v, want ErrNotFound", err)
	}
}

type fakeRepository struct {
	searchCalls   int
	searchPage    Page
	searchPages   []Page
	searchErr     error
	searchStarted chan struct{}
	releaseSearch chan struct{}
	details       domain.Content
	detailsErr    error
}

func (r *fakeRepository) Search(_ context.Context, _ SearchRequest) (Page, error) {
	r.searchCalls++
	page := r.searchPage
	if len(r.searchPages) > 0 {
		page = r.searchPages[r.searchCalls-1]
	}
	if r.searchCalls == 1 && r.searchStarted != nil {
		close(r.searchStarted)
	}
	if r.searchCalls == 1 && r.releaseSearch != nil {
		<-r.releaseSearch
	}
	return page, r.searchErr
}

func (r *fakeRepository) Details(_ context.Context, _ string) (domain.Content, error) {
	return r.details, r.detailsErr
}

type searchResult struct {
	page Page
	err  error
}

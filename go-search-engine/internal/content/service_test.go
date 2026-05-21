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
	searchCalls int
	searchPage  Page
	searchErr   error
	details     domain.Content
	detailsErr  error
}

func (r *fakeRepository) Search(_ context.Context, _ SearchRequest) (Page, error) {
	r.searchCalls++
	return r.searchPage, r.searchErr
}

func (r *fakeRepository) Details(_ context.Context, _ string) (domain.Content, error) {
	return r.details, r.detailsErr
}

package content

import (
	"context"
	"errors"
	"fmt"
	"time"

	"github.com/MertOmgen/search-engine/go-search-engine/internal/cache"
	"github.com/MertOmgen/search-engine/go-search-engine/internal/domain"
)

type SearchRequest struct {
	Query         string
	Type          string
	SortBy        string
	SortDirection string
	Page          int
	PageSize      int
}

type SearchItem struct {
	ID           string
	ProviderCode string
	ExternalID   string
	Title        string
	Type         string
	FinalScore   float64
	PublishedAt  time.Time
	Tags         []string
}

type Page struct {
	Items      []SearchItem
	Page       int
	PageSize   int
	TotalCount int
}

// Repository keeps persistence query details outside the content use case.
type Repository interface {
	Search(context.Context, SearchRequest) (Page, error)
	Details(context.Context, string) (domain.Content, error)
}

type Service struct {
	repository Repository
	cache      cache.SearchCache
}

func NewService(repository Repository, searchCache cache.SearchCache) *Service {
	return &Service{
		repository: repository,
		cache:      searchCache,
	}
}

func (s *Service) Search(ctx context.Context, request SearchRequest) (Page, error) {
	if request.Page <= 0 {
		return Page{}, fmt.Errorf("search page must be greater than zero: %w", domain.ErrValidation)
	}
	if request.PageSize <= 0 {
		return Page{}, fmt.Errorf("search page size must be greater than zero: %w", domain.ErrValidation)
	}

	key := searchCacheKey(request)
	if cached, ok := s.cache.Get(key); ok {
		if page, ok := cached.(Page); ok {
			return page, nil
		}
	}

	page, err := s.repository.Search(ctx, request)
	if err != nil {
		return Page{}, err
	}

	s.cache.Set(key, page)
	return page, nil
}

func (s *Service) Details(ctx context.Context, id string) (domain.Content, error) {
	content, err := s.repository.Details(ctx, id)
	if err == nil {
		return content, nil
	}
	if errors.Is(err, domain.ErrNotFound) {
		return domain.Content{}, fmt.Errorf("content details %q: %w", id, domain.ErrNotFound)
	}

	return domain.Content{}, fmt.Errorf("content details %q: %w", id, err)
}

func searchCacheKey(request SearchRequest) string {
	return fmt.Sprintf(
		"search:%q:%q:%q:%q:%d:%d",
		request.Query,
		request.Type,
		request.SortBy,
		request.SortDirection,
		request.Page,
		request.PageSize,
	)
}

package httpapi

import (
	"time"

	"github.com/MertOmgen/search-engine/go-search-engine/internal/content"
	"github.com/MertOmgen/search-engine/go-search-engine/internal/domain"
	contentsync "github.com/MertOmgen/search-engine/go-search-engine/internal/sync"
)

type searchPageResponse struct {
	Items      []searchItemResponse `json:"items"`
	Page       int                  `json:"page"`
	PageSize   int                  `json:"pageSize"`
	TotalCount int                  `json:"totalCount"`
}

type searchItemResponse struct {
	ID           string    `json:"id"`
	ProviderCode string    `json:"providerCode"`
	ExternalID   string    `json:"externalId"`
	Title        string    `json:"title"`
	Type         string    `json:"type"`
	FinalScore   float64   `json:"finalScore"`
	PublishedAt  time.Time `json:"publishedAt"`
	Tags         []string  `json:"tags"`
}

func newSearchPageResponse(page content.Page) searchPageResponse {
	items := make([]searchItemResponse, 0, len(page.Items))
	for _, item := range page.Items {
		items = append(items, searchItemResponse{
			ID:           item.ID,
			ProviderCode: item.ProviderCode,
			ExternalID:   item.ExternalID,
			Title:        item.Title,
			Type:         item.Type,
			FinalScore:   item.FinalScore,
			PublishedAt:  item.PublishedAt,
			Tags:         item.Tags,
		})
	}

	return searchPageResponse{
		Items:      items,
		Page:       page.Page,
		PageSize:   page.PageSize,
		TotalCount: page.TotalCount,
	}
}

type contentResponse struct {
	ID          string                 `json:"id"`
	ProviderID  string                 `json:"providerId"`
	ExternalID  string                 `json:"externalId"`
	Title       string                 `json:"title"`
	Description string                 `json:"description"`
	Type        domain.ContentType     `json:"type"`
	PublishedAt time.Time              `json:"publishedAt"`
	Metrics     contentMetricsResponse `json:"metrics"`
	Score       contentScoreResponse   `json:"score"`
	Tags        []string               `json:"tags"`
	RawPayload  string                 `json:"rawPayload"`
}

type contentMetricsResponse struct {
	Views       int64 `json:"views"`
	Likes       int64 `json:"likes"`
	ReadingTime int   `json:"readingTime"`
	Reactions   int64 `json:"reactions"`
	Comments    int64 `json:"comments"`
}

type contentScoreResponse struct {
	Base        float64   `json:"base"`
	Freshness   float64   `json:"freshness"`
	Interaction float64   `json:"interaction"`
	Final       float64   `json:"final"`
	ScoredAt    time.Time `json:"scoredAt"`
}

func newContentResponse(item domain.Content) contentResponse {
	return contentResponse{
		ID:          item.ID,
		ProviderID:  item.ProviderID,
		ExternalID:  item.ExternalID,
		Title:       item.Title,
		Description: item.Description,
		Type:        item.Type,
		PublishedAt: item.PublishedAt,
		Metrics: contentMetricsResponse{
			Views:       item.Metrics.Views,
			Likes:       item.Metrics.Likes,
			ReadingTime: item.Metrics.ReadingTime,
			Reactions:   item.Metrics.Reactions,
			Comments:    item.Metrics.Comments,
		},
		Score: contentScoreResponse{
			Base:        item.Score.Base,
			Freshness:   item.Score.Freshness,
			Interaction: item.Score.Interaction,
			Final:       item.Score.Final,
			ScoredAt:    item.Score.ScoredAt,
		},
		Tags:       item.Tags,
		RawPayload: item.RawPayload,
	}
}

type syncSummaryResponse struct {
	ProviderCount      int `json:"providerCount"`
	SucceededProviders int `json:"succeededProviders"`
	FailedProviders    int `json:"failedProviders"`
	TotalItems         int `json:"totalItems"`
	SucceededItems     int `json:"succeededItems"`
	FailedItems        int `json:"failedItems"`
}

func newSyncSummaryResponse(summary contentsync.Summary) syncSummaryResponse {
	return syncSummaryResponse{
		ProviderCount:      summary.ProviderCount,
		SucceededProviders: summary.SucceededProviders,
		FailedProviders:    summary.FailedProviders,
		TotalItems:         summary.TotalItems,
		SucceededItems:     summary.SucceededItems,
		FailedItems:        summary.FailedItems,
	}
}

type syncRunResponse struct {
	ID             string            `json:"id"`
	ProviderID     string            `json:"providerId"`
	StartedAt      time.Time         `json:"startedAt"`
	CompletedAt    time.Time         `json:"completedAt"`
	Status         domain.SyncStatus `json:"status"`
	TotalItems     int               `json:"totalItems"`
	SucceededItems int               `json:"succeededItems"`
	FailedItems    int               `json:"failedItems"`
	ErrorMessage   string            `json:"errorMessage"`
}

func newSyncRunResponses(runs []domain.ProviderSyncRun) []syncRunResponse {
	responses := make([]syncRunResponse, 0, len(runs))
	for _, run := range runs {
		responses = append(responses, syncRunResponse{
			ID:             run.ID,
			ProviderID:     run.ProviderID,
			StartedAt:      run.StartedAt,
			CompletedAt:    run.CompletedAt,
			Status:         run.Status,
			TotalItems:     run.TotalItems,
			SucceededItems: run.SucceededItems,
			FailedItems:    run.FailedItems,
			ErrorMessage:   run.ErrorMessage,
		})
	}

	return responses
}

package providers

import (
	"context"
	"encoding/json"
	"fmt"
	"net/http"
	"strings"
	"time"

	"github.com/MertOmgen/search-engine/go-search-engine/internal/domain"
)

type JSONClient struct {
	code   string
	url    string
	client *http.Client
}

func NewJSONClient(code, url string, client *http.Client) *JSONClient {
	if client == nil {
		client = http.DefaultClient
	}

	return &JSONClient{
		code:   code,
		url:    url,
		client: client,
	}
}

func (c *JSONClient) Code() string {
	return c.code
}

func (c *JSONClient) Fetch(ctx context.Context) ([]domain.ContentInput, error) {
	payload, err := getProviderPayload(ctx, c.client, c.url, c.code)
	if err != nil {
		return nil, err
	}

	items, err := mapJSON(c.code, payload)
	if err != nil {
		return nil, fmt.Errorf("%s provider payload: %w: %w", c.code, domain.ErrProviderUnavailable, err)
	}

	return items, nil
}

type jsonFeedDTO struct {
	Contents *[]json.RawMessage `json:"contents"`
}

type jsonContentDTO struct {
	ID          string         `json:"id"`
	Title       string         `json:"title"`
	Type        string         `json:"type"`
	Metrics     jsonMetricsDTO `json:"metrics"`
	PublishedAt string         `json:"published_at"`
	Tags        []string       `json:"tags"`
}

type jsonMetricsDTO struct {
	Views       int64 `json:"views"`
	Likes       int64 `json:"likes"`
	ReadingTime int   `json:"reading_time"`
	Reactions   int64 `json:"reactions"`
	Comments    int64 `json:"comments"`
}

func mapJSON(code string, payload []byte) ([]domain.ContentInput, error) {
	var feed jsonFeedDTO
	if err := json.Unmarshal(payload, &feed); err != nil {
		return nil, fmt.Errorf("parse JSON provider payload: %w", err)
	}
	if feed.Contents == nil {
		return nil, fmt.Errorf("parse JSON provider payload: missing contents")
	}

	items := make([]domain.ContentInput, 0, len(*feed.Contents))
	for _, raw := range *feed.Contents {
		var dto jsonContentDTO
		if err := json.Unmarshal(raw, &dto); err != nil {
			return nil, fmt.Errorf("parse JSON provider item: %w", err)
		}

		contentType, err := jsonContentType(dto.Type)
		if err != nil {
			return nil, err
		}

		publishedAt, err := time.Parse(time.RFC3339, dto.PublishedAt)
		if err != nil {
			return nil, fmt.Errorf("parse JSON provider published_at: %w", err)
		}

		items = append(items, domain.ContentInput{
			ProviderCode: code,
			ExternalID:   dto.ID,
			Title:        dto.Title,
			Description:  strings.Join(dto.Tags, ", "),
			Type:         contentType,
			PublishedAt:  publishedAt.UTC(),
			Metrics: domain.ContentMetrics{
				Views:       dto.Metrics.Views,
				Likes:       dto.Metrics.Likes,
				ReadingTime: dto.Metrics.ReadingTime,
				Reactions:   dto.Metrics.Reactions,
				Comments:    dto.Metrics.Comments,
			},
			Tags:       dto.Tags,
			RawPayload: string(raw),
		})
	}

	return items, nil
}

func jsonContentType(value string) (domain.ContentType, error) {
	switch strings.ToLower(strings.TrimSpace(value)) {
	case "video":
		return domain.Video, nil
	case "article", "text":
		return domain.Article, nil
	default:
		return "", fmt.Errorf("unsupported JSON provider content type %q", value)
	}
}

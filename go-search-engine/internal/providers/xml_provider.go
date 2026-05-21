package providers

import (
	"context"
	"encoding/xml"
	"fmt"
	"net/http"
	"strings"
	"time"

	"github.com/MertOmgen/search-engine/go-search-engine/internal/domain"
)

type XMLClient struct {
	code   string
	url    string
	client *http.Client
}

func NewXMLClient(code, url string, client *http.Client) *XMLClient {
	if client == nil {
		client = http.DefaultClient
	}

	return &XMLClient{
		code:   code,
		url:    url,
		client: client,
	}
}

func (c *XMLClient) Code() string {
	return c.code
}

func (c *XMLClient) Fetch(ctx context.Context) ([]domain.ContentInput, error) {
	payload, err := getProviderPayload(ctx, c.client, c.url, c.code)
	if err != nil {
		return nil, err
	}

	return mapXML(c.code, payload)
}

type xmlFeedDTO struct {
	Items []xmlContentDTO `xml:"items>item"`
}

type xmlContentDTO struct {
	XMLName         xml.Name    `xml:"item"`
	ID              string      `xml:"id"`
	Headline        string      `xml:"headline"`
	Type            string      `xml:"type"`
	Stats           xmlStatsDTO `xml:"stats"`
	PublicationDate string      `xml:"publication_date"`
	Categories      []string    `xml:"categories>category"`
}

type xmlStatsDTO struct {
	Views       int64 `xml:"views"`
	Likes       int64 `xml:"likes"`
	ReadingTime int   `xml:"reading_time"`
	Reactions   int64 `xml:"reactions"`
	Comments    int64 `xml:"comments"`
}

func mapXML(code string, payload []byte) ([]domain.ContentInput, error) {
	var feed xmlFeedDTO
	if err := xml.Unmarshal(payload, &feed); err != nil {
		return nil, fmt.Errorf("parse XML provider payload: %w", err)
	}

	items := make([]domain.ContentInput, 0, len(feed.Items))
	for _, dto := range feed.Items {
		contentType, err := xmlContentType(dto.Type)
		if err != nil {
			return nil, err
		}

		publishedAt, err := time.Parse("2006-01-02", dto.PublicationDate)
		if err != nil {
			return nil, fmt.Errorf("parse XML provider publication_date: %w", err)
		}

		raw, err := xml.Marshal(dto)
		if err != nil {
			return nil, fmt.Errorf("marshal XML provider item: %w", err)
		}

		items = append(items, domain.ContentInput{
			ProviderCode: code,
			ExternalID:   dto.ID,
			Title:        dto.Headline,
			Description:  strings.Join(dto.Categories, ", "),
			Type:         contentType,
			PublishedAt:  publishedAt.UTC(),
			Metrics: domain.ContentMetrics{
				Views:       dto.Stats.Views,
				Likes:       dto.Stats.Likes,
				ReadingTime: dto.Stats.ReadingTime,
				Reactions:   dto.Stats.Reactions,
				Comments:    dto.Stats.Comments,
			},
			Tags:       dto.Categories,
			RawPayload: string(raw),
		})
	}

	return items, nil
}

func xmlContentType(value string) (domain.ContentType, error) {
	switch strings.ToLower(strings.TrimSpace(value)) {
	case "video":
		return domain.Video, nil
	case "article", "text":
		return domain.Article, nil
	default:
		return "", fmt.Errorf("unsupported XML provider content type %q", value)
	}
}

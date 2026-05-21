package providers

import (
	"bytes"
	"context"
	"encoding/xml"
	"fmt"
	"io"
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

	items, err := mapXML(c.code, payload)
	if err != nil {
		return nil, fmt.Errorf("%s provider payload: %w: %w", c.code, domain.ErrProviderUnavailable, err)
	}

	return items, nil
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
	sourceItems, err := xmlSourceItems(payload)
	if err != nil {
		return nil, fmt.Errorf("parse XML provider payload: %w", err)
	}

	items := make([]domain.ContentInput, 0, len(sourceItems))
	for _, sourceItem := range sourceItems {
		dto := sourceItem.content
		contentType, err := xmlContentType(dto.Type)
		if err != nil {
			return nil, err
		}

		publishedAt, err := time.Parse("2006-01-02", dto.PublicationDate)
		if err != nil {
			return nil, fmt.Errorf("parse XML provider publication_date: %w", err)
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
			RawPayload: sourceItem.rawPayload,
		})
	}

	return items, nil
}

type xmlSourceItem struct {
	content    xmlContentDTO
	rawPayload string
}

func xmlSourceItems(payload []byte) ([]xmlSourceItem, error) {
	decoder := xml.NewDecoder(bytes.NewReader(payload))
	var path []xml.Name
	var items []xmlSourceItem

	for {
		itemOffset := decoder.InputOffset()
		token, err := decoder.Token()
		if err == io.EOF {
			return items, nil
		}
		if err != nil {
			return nil, err
		}

		switch token := token.(type) {
		case xml.StartElement:
			path = append(path, token.Name)
			if token.Name.Local != "item" || !xmlParentIsItems(path) {
				continue
			}

			if err := decoder.Skip(); err != nil {
				return nil, err
			}

			rawPayload := string(payload[itemOffset:decoder.InputOffset()])
			var content xmlContentDTO
			if err := xml.Unmarshal([]byte(rawPayload), &content); err != nil {
				return nil, err
			}

			items = append(items, xmlSourceItem{
				content:    content,
				rawPayload: rawPayload,
			})
			path = path[:len(path)-1]
		case xml.EndElement:
			if len(path) != 0 {
				path = path[:len(path)-1]
			}
		}
	}
}

func xmlParentIsItems(path []xml.Name) bool {
	return len(path) > 1 && path[len(path)-2].Local == "items"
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

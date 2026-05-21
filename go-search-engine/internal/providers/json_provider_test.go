package providers

import (
	"context"
	"errors"
	"net/http"
	"net/http/httptest"
	"strings"
	"sync/atomic"
	"testing"
	"time"

	"github.com/MertOmgen/search-engine/go-search-engine/internal/domain"
)

func TestMapJSONMapsVideoContent(t *testing.T) {
	payload := []byte(`{
	  "contents": [
	    {
	      "id": "v3",
	      "title": "Building RESTful APIs with Go",
	      "type": "video",
	      "metrics": {
	        "views": 15600,
	        "likes": 1280
	      },
	      "published_at": "2024-03-15T10:00:00Z",
	      "tags": ["go", "apis"]
	    }
	  ]
	}`)

	items, err := mapJSON("json-provider", payload)
	if err != nil {
		t.Fatalf("mapJSON returned error: %v", err)
	}
	if len(items) != 1 {
		t.Fatalf("mapJSON returned %d items, want 1", len(items))
	}

	got := items[0]
	wantPublishedAt := time.Date(2024, time.March, 15, 10, 0, 0, 0, time.UTC)
	if got.ProviderCode != "json-provider" {
		t.Errorf("ProviderCode = %q, want %q", got.ProviderCode, "json-provider")
	}
	if got.ExternalID != "v3" {
		t.Errorf("ExternalID = %q, want %q", got.ExternalID, "v3")
	}
	if got.Title != "Building RESTful APIs with Go" {
		t.Errorf("Title = %q, want video title", got.Title)
	}
	if got.Description != "go, apis" {
		t.Errorf("Description = %q, want joined tags", got.Description)
	}
	if got.Type != domain.Video {
		t.Errorf("Type = %q, want %q", got.Type, domain.Video)
	}
	if !got.PublishedAt.Equal(wantPublishedAt) || got.PublishedAt.Location() != time.UTC {
		t.Errorf("PublishedAt = %v, want UTC %v", got.PublishedAt, wantPublishedAt)
	}
	if got.Metrics.Views != 15600 || got.Metrics.Likes != 1280 {
		t.Errorf("Metrics = %+v, want video views and likes", got.Metrics)
	}
	if len(got.Tags) != 2 || got.Tags[0] != "go" || got.Tags[1] != "apis" {
		t.Errorf("Tags = %v, want [go apis]", got.Tags)
	}
	if !strings.Contains(got.RawPayload, `"id":"v3"`) && !strings.Contains(got.RawPayload, `"id": "v3"`) {
		t.Errorf("RawPayload = %q, want item payload with id", got.RawPayload)
	}
}

func TestDefaultsReturnsJSONAndXMLProviders(t *testing.T) {
	definitions := Defaults("https://provider.test/json", "https://provider.test/xml")
	if len(definitions) != 2 {
		t.Fatalf("Defaults returned %d definitions, want 2", len(definitions))
	}

	if definitions[0] != (Definition{Name: "JSON Provider", Code: "json-provider", BaseURL: "https://provider.test/json"}) {
		t.Errorf("JSON definition = %+v, want JSON provider default", definitions[0])
	}
	if definitions[1] != (Definition{Name: "XML Provider", Code: "xml-provider", BaseURL: "https://provider.test/xml"}) {
		t.Errorf("XML definition = %+v, want XML provider default", definitions[1])
	}
}

func TestJSONClientFetchMapsSuccessResponse(t *testing.T) {
	server := httptest.NewServer(http.HandlerFunc(func(w http.ResponseWriter, _ *http.Request) {
		w.Header().Set("Content-Type", "application/json")
		_, _ = w.Write([]byte(`{
		  "contents": [
		    {
		      "id": "json-fetch",
		      "title": "Fetched JSON",
		      "type": "text",
		      "metrics": {"reading_time": 4, "reactions": 11, "comments": 2},
		      "published_at": "2026-05-12T00:00:00+03:00",
		      "tags": ["fetch"]
		    }
		  ]
		}`))
	}))
	defer server.Close()

	client := NewJSONClient("json-provider", server.URL, server.Client())
	items, err := client.Fetch(context.Background())
	if err != nil {
		t.Fatalf("Fetch returned error: %v", err)
	}
	if client.Code() != "json-provider" {
		t.Errorf("Code = %q, want json-provider", client.Code())
	}
	if len(items) != 1 || items[0].ExternalID != "json-fetch" || items[0].Type != domain.Article {
		t.Errorf("Fetch items = %+v, want normalized text article", items)
	}
	wantPublishedAt := time.Date(2026, time.May, 11, 21, 0, 0, 0, time.UTC)
	if !items[0].PublishedAt.Equal(wantPublishedAt) || items[0].PublishedAt.Location() != time.UTC {
		t.Errorf("PublishedAt = %v, want UTC %v", items[0].PublishedAt, wantPublishedAt)
	}
}

func TestJSONClientFetchRetriesStalledSuccessBody(t *testing.T) {
	var attempts atomic.Int32
	server := httptest.NewServer(http.HandlerFunc(func(w http.ResponseWriter, r *http.Request) {
		if attempts.Add(1) == 1 {
			w.Header().Set("Content-Type", "application/json")
			w.WriteHeader(http.StatusOK)
			w.(http.Flusher).Flush()
			<-r.Context().Done()
			return
		}

		w.Header().Set("Content-Type", "application/json")
		_, _ = w.Write([]byte(`{
		  "contents": [
		    {
		      "id": "json-retry",
		      "title": "Retried JSON",
		      "type": "text",
		      "published_at": "2026-05-21T00:00:00Z"
		    }
		  ]
		}`))
	}))
	defer server.Close()

	client := NewJSONClient("json-provider", server.URL, NewProviderHTTPClient(ProviderHTTPOptions{
		Timeout:           20 * time.Millisecond,
		RetryCount:        1,
		RequestsPerMinute: 10,
	}))
	items, err := client.Fetch(context.Background())
	if err != nil {
		t.Fatalf("Fetch returned error: %v", err)
	}

	if len(items) != 1 || items[0].ExternalID != "json-retry" {
		t.Errorf("Fetch items = %+v, want retried JSON item", items)
	}
	if attempts.Load() != 2 {
		t.Errorf("attempts = %d, want stalled body retry", attempts.Load())
	}
}

func TestJSONClientFetchWrapsMissingContentsEnvelope(t *testing.T) {
	server := httptest.NewServer(http.HandlerFunc(func(w http.ResponseWriter, _ *http.Request) {
		w.Header().Set("Content-Type", "application/json")
		_, _ = w.Write([]byte(`{"items":[]}`))
	}))
	defer server.Close()

	client := NewJSONClient("json-provider", server.URL, server.Client())
	_, err := client.Fetch(context.Background())

	if !errors.Is(err, domain.ErrProviderUnavailable) {
		t.Fatalf("Fetch error = %v, want ErrProviderUnavailable", err)
	}
}

func TestJSONClientFetchWrapsUnavailableStatus(t *testing.T) {
	server := httptest.NewServer(http.HandlerFunc(func(w http.ResponseWriter, _ *http.Request) {
		http.Error(w, "offline", http.StatusServiceUnavailable)
	}))
	defer server.Close()

	client := NewJSONClient("json-provider", server.URL, server.Client())
	_, err := client.Fetch(context.Background())

	if !errors.Is(err, domain.ErrProviderUnavailable) {
		t.Fatalf("Fetch error = %v, want ErrProviderUnavailable", err)
	}
}

func TestJSONClientFetchPreservesCallerCancellation(t *testing.T) {
	ctx, cancel := context.WithCancel(context.Background())
	cancel()

	client := NewJSONClient("json-provider", "http://provider.test", http.DefaultClient)
	_, err := client.Fetch(ctx)

	if !errors.Is(err, context.Canceled) {
		t.Fatalf("Fetch error = %v, want context.Canceled", err)
	}
	if errors.Is(err, domain.ErrProviderUnavailable) {
		t.Fatalf("Fetch error = %v, do not want ErrProviderUnavailable", err)
	}
}

func TestJSONClientFetchPreservesCallerDeadline(t *testing.T) {
	server := httptest.NewServer(http.HandlerFunc(func(_ http.ResponseWriter, r *http.Request) {
		<-r.Context().Done()
	}))
	defer server.Close()

	ctx, cancel := context.WithTimeout(context.Background(), 20*time.Millisecond)
	defer cancel()

	client := NewJSONClient("json-provider", server.URL, NewProviderHTTPClient(ProviderHTTPOptions{
		Timeout:           time.Second,
		RetryCount:        1,
		RequestsPerMinute: 10,
	}))
	_, err := client.Fetch(ctx)

	if !errors.Is(err, context.DeadlineExceeded) {
		t.Fatalf("Fetch error = %v, want context.DeadlineExceeded", err)
	}
	if errors.Is(err, domain.ErrProviderUnavailable) {
		t.Fatalf("Fetch error = %v, do not want ErrProviderUnavailable", err)
	}
}

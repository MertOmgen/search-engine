package providers

import (
	"context"
	"errors"
	"net/http"
	"net/http/httptest"
	"strings"
	"testing"
	"time"

	"github.com/MertOmgen/search-engine/go-search-engine/internal/domain"
)

func TestMapXMLMapsArticleContent(t *testing.T) {
	payload := []byte(`<?xml version="1.0" encoding="UTF-8"?>
	<feed>
	  <items>
	    <item>
	      <id>a1</id>
	      <headline>Clean Architecture in Go</headline>
	      <type>article</type>
	      <stats>
	        <reading_time>8</reading_time>
	        <reactions>450</reactions>
	        <comments>25</comments>
	      </stats>
	      <publication_date>2024-03-14</publication_date>
	      <categories>
	        <category>programming</category>
	        <category>architecture</category>
	      </categories>
	    </item>
	  </items>
	</feed>`)

	items, err := mapXML("xml-provider", payload)
	if err != nil {
		t.Fatalf("mapXML returned error: %v", err)
	}
	if len(items) != 1 {
		t.Fatalf("mapXML returned %d items, want 1", len(items))
	}

	got := items[0]
	wantPublishedAt := time.Date(2024, time.March, 14, 0, 0, 0, 0, time.UTC)
	if got.ProviderCode != "xml-provider" {
		t.Errorf("ProviderCode = %q, want %q", got.ProviderCode, "xml-provider")
	}
	if got.ExternalID != "a1" {
		t.Errorf("ExternalID = %q, want %q", got.ExternalID, "a1")
	}
	if got.Title != "Clean Architecture in Go" {
		t.Errorf("Title = %q, want article headline", got.Title)
	}
	if got.Description != "programming, architecture" {
		t.Errorf("Description = %q, want joined categories", got.Description)
	}
	if got.Type != domain.Article {
		t.Errorf("Type = %q, want %q", got.Type, domain.Article)
	}
	if !got.PublishedAt.Equal(wantPublishedAt) || got.PublishedAt.Location() != time.UTC {
		t.Errorf("PublishedAt = %v, want UTC %v", got.PublishedAt, wantPublishedAt)
	}
	if got.Metrics.ReadingTime != 8 || got.Metrics.Reactions != 450 || got.Metrics.Comments != 25 {
		t.Errorf("Metrics = %+v, want article reading time, reactions, and comments", got.Metrics)
	}
	if len(got.Tags) != 2 || got.Tags[0] != "programming" || got.Tags[1] != "architecture" {
		t.Errorf("Tags = %v, want [programming architecture]", got.Tags)
	}
	if !strings.Contains(got.RawPayload, "<id>a1</id>") {
		t.Errorf("RawPayload = %q, want XML item payload with id", got.RawPayload)
	}
}

func TestMapXMLPreservesSourceItemRawPayload(t *testing.T) {
	const rawItem = `<item provider_id="xml-raw">
	      <id>raw-1</id>
	      <headline>Raw XML Payload</headline>
	      <type>article</type>
	      <stats><reading_time>4</reading_time><reactions>12</reactions><comments>2</comments></stats>
	      <publication_date>2026-05-21</publication_date>
	      <categories><category>raw</category></categories>
	      <provider_metadata priority="urgent">keep me</provider_metadata>
	    </item>`
	payload := []byte(`<feed><items>` + rawItem + `</items></feed>`)

	items, err := mapXML("xml-provider", payload)
	if err != nil {
		t.Fatalf("mapXML returned error: %v", err)
	}
	if len(items) != 1 {
		t.Fatalf("mapXML returned %d items, want 1", len(items))
	}

	if items[0].RawPayload != rawItem {
		t.Errorf("RawPayload = %q, want source item %q", items[0].RawPayload, rawItem)
	}
}

func TestXMLClientFetchMapsSuccessResponse(t *testing.T) {
	server := httptest.NewServer(http.HandlerFunc(func(w http.ResponseWriter, _ *http.Request) {
		w.Header().Set("Content-Type", "application/xml")
		_, _ = w.Write([]byte(`<feed>
		  <items>
		    <item>
		      <id>xml-fetch</id>
		      <headline>Fetched XML</headline>
		      <type>text</type>
		      <stats><reading_time>7</reading_time><reactions>13</reactions><comments>3</comments></stats>
		      <publication_date>2026-05-12</publication_date>
		      <categories><category>fetch</category></categories>
		    </item>
		  </items>
		</feed>`))
	}))
	defer server.Close()

	client := NewXMLClient("xml-provider", server.URL, server.Client())
	items, err := client.Fetch(context.Background())
	if err != nil {
		t.Fatalf("Fetch returned error: %v", err)
	}
	if client.Code() != "xml-provider" {
		t.Errorf("Code = %q, want xml-provider", client.Code())
	}
	if len(items) != 1 || items[0].ExternalID != "xml-fetch" || items[0].Type != domain.Article {
		t.Errorf("Fetch items = %+v, want normalized text article", items)
	}
}

func TestXMLClientFetchWrapsMalformedPayload(t *testing.T) {
	server := httptest.NewServer(http.HandlerFunc(func(w http.ResponseWriter, _ *http.Request) {
		w.Header().Set("Content-Type", "application/xml")
		_, _ = w.Write([]byte(`<feed><items><item>`))
	}))
	defer server.Close()

	client := NewXMLClient("xml-provider", server.URL, server.Client())
	_, err := client.Fetch(context.Background())

	if !errors.Is(err, domain.ErrProviderUnavailable) {
		t.Fatalf("Fetch error = %v, want ErrProviderUnavailable", err)
	}
}

package providers

import (
	"errors"
	"io"
	"net/http"
	"net/http/httptest"
	"sync/atomic"
	"testing"
	"time"

	"github.com/MertOmgen/search-engine/go-search-engine/internal/domain"
)

func TestProviderHTTPClientRetriesTransientStatus(t *testing.T) {
	var attempts atomic.Int32
	server := httptest.NewServer(http.HandlerFunc(func(w http.ResponseWriter, _ *http.Request) {
		if attempts.Add(1) == 1 {
			http.Error(w, "try again", http.StatusInternalServerError)
			return
		}

		_, _ = w.Write([]byte("ok"))
	}))
	defer server.Close()

	client := NewProviderHTTPClient(ProviderHTTPOptions{
		Timeout:           time.Second,
		RetryCount:        1,
		RequestsPerMinute: 10,
	})
	response, err := client.Get(server.URL)
	if err != nil {
		t.Fatalf("Get returned error: %v", err)
	}
	defer response.Body.Close()

	body, err := io.ReadAll(response.Body)
	if err != nil {
		t.Fatalf("ReadAll returned error: %v", err)
	}
	if response.StatusCode != http.StatusOK || string(body) != "ok" {
		t.Errorf("response = %s %q, want 200 ok", response.Status, body)
	}
	if attempts.Load() != 2 {
		t.Errorf("attempts = %d, want 2", attempts.Load())
	}
}

func TestProviderHTTPClientRetriesAttemptTimeout(t *testing.T) {
	var attempts atomic.Int32
	server := httptest.NewServer(http.HandlerFunc(func(w http.ResponseWriter, r *http.Request) {
		if attempts.Add(1) == 1 {
			<-r.Context().Done()
			return
		}

		_, _ = w.Write([]byte("ok"))
	}))
	defer server.Close()

	client := NewProviderHTTPClient(ProviderHTTPOptions{
		Timeout:           20 * time.Millisecond,
		RetryCount:        1,
		RequestsPerMinute: 10,
	})
	response, err := client.Get(server.URL)
	if err != nil {
		t.Fatalf("Get returned error: %v", err)
	}
	defer response.Body.Close()

	if response.StatusCode != http.StatusOK {
		t.Errorf("response status = %s, want 200 OK", response.Status)
	}
	if attempts.Load() != 2 {
		t.Errorf("attempts = %d, want timeout retry", attempts.Load())
	}
}

func TestProviderHTTPClientReturnsRateLimitedWhenLocalBudgetIsExhausted(t *testing.T) {
	var requests atomic.Int32
	server := httptest.NewServer(http.HandlerFunc(func(w http.ResponseWriter, _ *http.Request) {
		requests.Add(1)
		_, _ = w.Write([]byte("ok"))
	}))
	defer server.Close()

	client := NewProviderHTTPClient(ProviderHTTPOptions{
		Timeout:           time.Second,
		RetryCount:        1,
		RequestsPerMinute: 1,
	})

	first, err := client.Get(server.URL)
	if err != nil {
		t.Fatalf("first Get returned error: %v", err)
	}
	first.Body.Close()

	_, err = client.Get(server.URL)
	if !errors.Is(err, domain.ErrRateLimited) {
		t.Fatalf("second Get error = %v, want ErrRateLimited", err)
	}
	if requests.Load() != 1 {
		t.Errorf("requests = %d, want one request sent", requests.Load())
	}
}

func TestProviderHTTPClientStopsRetryWhenAttemptBudgetIsExhausted(t *testing.T) {
	var attempts atomic.Int32
	server := httptest.NewServer(http.HandlerFunc(func(w http.ResponseWriter, _ *http.Request) {
		if attempts.Add(1) == 1 {
			http.Error(w, "retry me", http.StatusInternalServerError)
			return
		}

		_, _ = w.Write([]byte("ok"))
	}))
	defer server.Close()

	client := NewProviderHTTPClient(ProviderHTTPOptions{
		Timeout:           time.Second,
		RetryCount:        1,
		RequestsPerMinute: 1,
	})

	_, err := client.Get(server.URL)
	if !errors.Is(err, domain.ErrRateLimited) {
		t.Fatalf("Get error = %v, want ErrRateLimited before retry attempt", err)
	}
	if attempts.Load() != 1 {
		t.Errorf("attempts = %d, want local budget to stop the retry", attempts.Load())
	}
}

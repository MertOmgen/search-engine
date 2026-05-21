package providers

import (
	"bytes"
	"context"
	"fmt"
	"io"
	"net/http"
	"sync"
	"time"

	"github.com/MertOmgen/search-engine/go-search-engine/internal/domain"
)

type ProviderHTTPOptions struct {
	Timeout           time.Duration
	RetryCount        int
	RequestsPerMinute int
}

// NewProviderHTTPClient keeps provider resilience at the outbound HTTP boundary.
// This transport is the Go equivalent of the .NET provider HTTP resilience
// pipeline: retry transient responses before adapters map provider payloads.
func NewProviderHTTPClient(options ProviderHTTPOptions) *http.Client {
	retryCount := options.RetryCount
	if retryCount < 0 {
		retryCount = 0
	}

	return &http.Client{
		Transport: &providerRoundTripper{
			next:           http.DefaultTransport,
			attemptTimeout: options.Timeout,
			retryCount:     retryCount,
			budget:         newProviderBudget(options.RequestsPerMinute),
		},
	}
}

type providerRoundTripper struct {
	next           http.RoundTripper
	attemptTimeout time.Duration
	retryCount     int
	budget         *providerBudget
}

func (t *providerRoundTripper) RoundTrip(request *http.Request) (*http.Response, error) {
	var lastResponse *http.Response
	var lastErr error
	for attempt := 0; attempt <= t.retryCount; attempt++ {
		currentRequest, err := retryRequest(request, attempt)
		if err != nil {
			return nil, err
		}

		if t.budget != nil && !t.budget.take() {
			return nil, fmt.Errorf("provider request budget exhausted: %w", domain.ErrRateLimited)
		}

		currentRequest, cancel := withAttemptTimeout(currentRequest, t.attemptTimeout)
		lastResponse, lastErr = t.next.RoundTrip(currentRequest)
		if lastErr == nil {
			if err := bufferSuccessfulResponse(lastResponse); err != nil {
				lastResponse = nil
				lastErr = err
			}
		}
		if !transientProviderResult(lastResponse, lastErr) || attempt == t.retryCount {
			cancelResponseOnClose(lastResponse, cancel)
			return lastResponse, lastErr
		}

		if lastResponse != nil {
			_, _ = io.Copy(io.Discard, lastResponse.Body)
			lastResponse.Body.Close()
		}
		cancel()

		if err := waitForProviderRetry(request); err != nil {
			return nil, err
		}
	}

	return lastResponse, lastErr
}

func bufferSuccessfulResponse(response *http.Response) error {
	if response == nil || response.StatusCode < http.StatusOK || response.StatusCode >= http.StatusMultipleChoices {
		return nil
	}

	payload, err := io.ReadAll(response.Body)
	response.Body.Close()
	if err != nil {
		return err
	}

	response.Body = io.NopCloser(bytes.NewReader(payload))
	return nil
}

func retryRequest(request *http.Request, attempt int) (*http.Request, error) {
	if attempt == 0 || request.Body == nil {
		return request, nil
	}

	if request.GetBody == nil {
		return nil, fmt.Errorf("provider request body cannot be retried")
	}

	body, err := request.GetBody()
	if err != nil {
		return nil, fmt.Errorf("clone provider request body: %w", err)
	}

	cloned := request.Clone(request.Context())
	cloned.Body = body
	return cloned, nil
}

func withAttemptTimeout(request *http.Request, timeout time.Duration) (*http.Request, context.CancelFunc) {
	if timeout <= 0 {
		return request, func() {}
	}

	ctx, cancel := context.WithTimeout(request.Context(), timeout)
	return request.Clone(ctx), cancel
}

func cancelResponseOnClose(response *http.Response, cancel context.CancelFunc) {
	if response == nil {
		cancel()
		return
	}

	response.Body = cancelReadCloser{
		ReadCloser: response.Body,
		cancel:     cancel,
	}
}

type cancelReadCloser struct {
	io.ReadCloser
	cancel context.CancelFunc
}

func (c cancelReadCloser) Close() error {
	c.cancel()
	return c.ReadCloser.Close()
}

func transientProviderResult(response *http.Response, err error) bool {
	if err != nil {
		return true
	}
	if response == nil {
		return false
	}

	return response.StatusCode == http.StatusRequestTimeout ||
		response.StatusCode == http.StatusTooManyRequests ||
		response.StatusCode >= http.StatusInternalServerError
}

func waitForProviderRetry(request *http.Request) error {
	timer := time.NewTimer(10 * time.Millisecond)
	defer timer.Stop()

	select {
	case <-request.Context().Done():
		return request.Context().Err()
	case <-timer.C:
		return nil
	}
}

type providerBudget struct {
	mu        sync.Mutex
	limit     int
	remaining int
	refillAt  time.Time
}

func newProviderBudget(limit int) *providerBudget {
	if limit <= 0 {
		return nil
	}

	return &providerBudget{limit: limit}
}

func (b *providerBudget) take() bool {
	b.mu.Lock()
	defer b.mu.Unlock()

	now := time.Now()
	if b.refillAt.IsZero() || !now.Before(b.refillAt) {
		b.remaining = b.limit
		b.refillAt = now.Add(time.Minute)
	}

	if b.remaining == 0 {
		return false
	}

	b.remaining--
	return true
}

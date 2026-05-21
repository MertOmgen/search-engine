package providers

import (
	"context"
	"errors"
	"fmt"
	"io"
	"net/http"

	"github.com/MertOmgen/search-engine/go-search-engine/internal/domain"
)

// Client is implemented implicitly in Go: a type with Code and Fetch methods
// satisfies this interface without an explicit "implements" declaration.
type Client interface {
	Code() string
	Fetch(context.Context) ([]domain.ContentInput, error)
}

func getProviderPayload(ctx context.Context, client *http.Client, url, code string) ([]byte, error) {
	req, err := http.NewRequestWithContext(ctx, http.MethodGet, url, nil)
	if err != nil {
		return nil, fmt.Errorf("%s provider request: %w", code, err)
	}

	response, err := client.Do(req)
	if err != nil {
		if errors.Is(err, domain.ErrRateLimited) {
			return nil, fmt.Errorf("%s provider request: %w", code, domain.ErrRateLimited)
		}
		if callerContextFailed(ctx, err) {
			return nil, fmt.Errorf("%s provider request: %w", code, err)
		}

		return nil, fmt.Errorf("%s provider request: %w: %w", code, domain.ErrProviderUnavailable, err)
	}
	defer response.Body.Close()

	if response.StatusCode < http.StatusOK || response.StatusCode >= http.StatusMultipleChoices {
		if response.StatusCode == http.StatusTooManyRequests {
			return nil, fmt.Errorf("%s provider returned %s: %w", code, response.Status, domain.ErrRateLimited)
		}

		return nil, fmt.Errorf("%s provider returned %s: %w", code, response.Status, domain.ErrProviderUnavailable)
	}

	payload, err := io.ReadAll(response.Body)
	if err != nil {
		if callerContextFailed(ctx, err) {
			return nil, fmt.Errorf("%s provider response body: %w", code, err)
		}

		return nil, fmt.Errorf("%s provider response body: %w: %w", code, domain.ErrProviderUnavailable, err)
	}

	return payload, nil
}

func callerContextFailed(ctx context.Context, err error) bool {
	return ctx.Err() != nil && errors.Is(err, ctx.Err())
}

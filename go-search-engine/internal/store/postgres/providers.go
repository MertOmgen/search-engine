package postgres

import (
	"context"

	"github.com/MertOmgen/search-engine/go-search-engine/internal/domain"
	"github.com/MertOmgen/search-engine/go-search-engine/internal/providers"
)

func (s *Store) EnsureDefaultProviders(ctx context.Context, definitions []providers.Definition) error {
	tx, err := s.pool.Begin(ctx)
	if err != nil {
		return err
	}
	defer tx.Rollback(ctx)

	for _, definition := range definitions {
		_, err := tx.Exec(ctx, `
			INSERT INTO go_providers (name, code, base_url, is_active)
			VALUES ($1, $2, $3, true)
			ON CONFLICT (code) DO UPDATE SET
				name = EXCLUDED.name,
				base_url = EXCLUDED.base_url,
				updated_at = now()
		`, definition.Name, definition.Code, definition.BaseURL)
		if err != nil {
			return err
		}
	}

	return tx.Commit(ctx)
}

func (s *Store) ActiveProviders(ctx context.Context) ([]domain.Provider, error) {
	rows, err := s.pool.Query(ctx, `
		SELECT id, name, code, base_url, is_active
		FROM go_providers
		WHERE is_active
		ORDER BY code
	`)
	if err != nil {
		return nil, err
	}
	defer rows.Close()

	var active []domain.Provider
	for rows.Next() {
		var provider domain.Provider
		if err := rows.Scan(
			&provider.ID,
			&provider.Name,
			&provider.Code,
			&provider.BaseURL,
			&provider.IsActive,
		); err != nil {
			return nil, err
		}
		active = append(active, provider)
	}

	if err := rows.Err(); err != nil {
		return nil, err
	}

	return active, nil
}

func (s *Store) SaveSyncRun(ctx context.Context, run domain.ProviderSyncRun) error {
	_, err := s.pool.Exec(ctx, `
		INSERT INTO go_provider_sync_runs (
			provider_id,
			started_at,
			completed_at,
			status,
			total_items,
			succeeded_items,
			failed_items,
			error_message
		)
		VALUES ($1, $2, $3, $4, $5, $6, $7, $8)
	`,
		run.ProviderID,
		run.StartedAt,
		run.CompletedAt,
		run.Status,
		run.TotalItems,
		run.SucceededItems,
		run.FailedItems,
		run.ErrorMessage,
	)
	return err
}

func (s *Store) SyncRuns(ctx context.Context, limit int) ([]domain.ProviderSyncRun, error) {
	if limit <= 0 {
		limit = 20
	}

	rows, err := s.pool.Query(ctx, `
		SELECT
			id,
			provider_id,
			started_at,
			completed_at,
			status,
			total_items,
			succeeded_items,
			failed_items,
			error_message
		FROM go_provider_sync_runs
		ORDER BY started_at DESC, id DESC
		LIMIT $1
	`, limit)
	if err != nil {
		return nil, err
	}
	defer rows.Close()

	var runs []domain.ProviderSyncRun
	for rows.Next() {
		var run domain.ProviderSyncRun
		if err := rows.Scan(
			&run.ID,
			&run.ProviderID,
			&run.StartedAt,
			&run.CompletedAt,
			&run.Status,
			&run.TotalItems,
			&run.SucceededItems,
			&run.FailedItems,
			&run.ErrorMessage,
		); err != nil {
			return nil, err
		}
		runs = append(runs, run)
	}

	if err := rows.Err(); err != nil {
		return nil, err
	}

	return runs, nil
}

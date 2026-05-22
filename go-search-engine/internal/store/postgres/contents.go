package postgres

import (
	"context"
	"errors"
	"fmt"
	"strings"
	"unicode"

	"github.com/jackc/pgx/v5"
	"github.com/jackc/pgx/v5/pgtype"

	"github.com/MertOmgen/search-engine/go-search-engine/internal/content"
	"github.com/MertOmgen/search-engine/go-search-engine/internal/domain"
)

func (s *Store) UpsertContent(
	ctx context.Context,
	provider domain.Provider,
	input domain.ContentInput,
	score domain.ContentScore,
) error {
	tags := input.Tags
	if tags == nil {
		tags = []string{}
	}

	_, err := s.pool.Exec(ctx, `
		INSERT INTO go_contents (
			provider_id,
			external_id,
			title,
			description,
			type,
			published_at,
			views,
			likes,
			reading_time,
			reactions,
			comments,
			score_base,
			score_freshness,
			score_interaction,
			score_final,
			score_scored_at,
			tags,
			raw_payload
		)
		VALUES (
			$1, $2, $3, $4, $5, $6,
			$7, $8, $9, $10, $11,
			$12, $13, $14, $15, $16,
			$17, $18
		)
		ON CONFLICT (provider_id, external_id) DO UPDATE SET
			title = EXCLUDED.title,
			description = EXCLUDED.description,
			type = EXCLUDED.type,
			published_at = EXCLUDED.published_at,
			views = EXCLUDED.views,
			likes = EXCLUDED.likes,
			reading_time = EXCLUDED.reading_time,
			reactions = EXCLUDED.reactions,
			comments = EXCLUDED.comments,
			score_base = EXCLUDED.score_base,
			score_freshness = EXCLUDED.score_freshness,
			score_interaction = EXCLUDED.score_interaction,
			score_final = EXCLUDED.score_final,
			score_scored_at = EXCLUDED.score_scored_at,
			tags = EXCLUDED.tags,
			raw_payload = EXCLUDED.raw_payload,
			updated_at = now()
	`,
		provider.ID,
		input.ExternalID,
		input.Title,
		input.Description,
		input.Type,
		input.PublishedAt,
		input.Metrics.Views,
		input.Metrics.Likes,
		input.Metrics.ReadingTime,
		input.Metrics.Reactions,
		input.Metrics.Comments,
		score.Base,
		score.Freshness,
		score.Interaction,
		score.Final,
		score.ScoredAt,
		tags,
		input.RawPayload,
	)
	return err
}

func (s *Store) Search(ctx context.Context, request content.SearchRequest) (content.Page, error) {
	tokens := searchTokens(request.Query)
	contentType := searchType(request.Type)
	offset := (request.Page - 1) * request.PageSize

	page := content.Page{
		Page:     request.Page,
		PageSize: request.PageSize,
	}

	err := s.pool.QueryRow(ctx, searchCountSQL, tokens, contentType, request.Query).Scan(&page.TotalCount)
	if err != nil {
		return content.Page{}, err
	}

	rows, err := s.pool.Query(
		ctx,
		fmt.Sprintf(searchItemsSQL, searchOrderBy(request.SortBy, request.SortDirection, len(tokens))),
		tokens,
		contentType,
		request.Query,
		request.PageSize,
		offset,
	)
	if err != nil {
		return content.Page{}, err
	}
	defer rows.Close()

	for rows.Next() {
		var item content.SearchItem
		if err := rows.Scan(
			&item.ID,
			&item.ProviderCode,
			&item.ExternalID,
			&item.Title,
			&item.Type,
			&item.FinalScore,
			&item.PublishedAt,
			&item.Tags,
		); err != nil {
			return content.Page{}, err
		}
		page.Items = append(page.Items, item)
	}

	if err := rows.Err(); err != nil {
		return content.Page{}, err
	}

	return page, nil
}

func (s *Store) Details(ctx context.Context, id string) (domain.Content, error) {
	var parsedID pgtype.UUID
	if err := parsedID.Scan(id); err != nil {
		return domain.Content{}, fmt.Errorf("content %q: %w", id, domain.ErrNotFound)
	}

	var item domain.Content
	err := s.pool.QueryRow(ctx, `
		SELECT
			id,
			provider_id,
			external_id,
			title,
			description,
			type,
			published_at,
			views,
			likes,
			reading_time,
			reactions,
			comments,
			score_base,
			score_freshness,
			score_interaction,
			score_final,
			score_scored_at,
			tags,
			raw_payload
		FROM go_contents
		WHERE id = $1
	`, id).Scan(
		&item.ID,
		&item.ProviderID,
		&item.ExternalID,
		&item.Title,
		&item.Description,
		&item.Type,
		&item.PublishedAt,
		&item.Metrics.Views,
		&item.Metrics.Likes,
		&item.Metrics.ReadingTime,
		&item.Metrics.Reactions,
		&item.Metrics.Comments,
		&item.Score.Base,
		&item.Score.Freshness,
		&item.Score.Interaction,
		&item.Score.Final,
		&item.Score.ScoredAt,
		&item.Tags,
		&item.RawPayload,
	)
	if errors.Is(err, pgx.ErrNoRows) {
		return domain.Content{}, fmt.Errorf("content %q: %w", id, domain.ErrNotFound)
	}
	if err != nil {
		return domain.Content{}, err
	}

	return item, nil
}

const searchFilterSQL = `
	FROM go_contents c
	JOIN go_providers p ON p.id = c.provider_id
	CROSS JOIN (SELECT lower(trim($3::text)) AS query) search_query
	WHERE ($2 = '' OR c.type = $2)
		AND NOT EXISTS (
			SELECT 1
			FROM unnest($1::text[]) AS token
			WHERE strpos(lower(c.title), token) = 0
				AND strpos(lower(c.description), token) = 0
				AND strpos(lower(array_to_string(c.tags, ' ')), token) = 0
		)
`

const searchCountSQL = `SELECT count(*)` + searchFilterSQL

const searchItemsSQL = `
	SELECT
		c.id,
		p.code,
		c.external_id,
		c.title,
		c.type,
		c.score_final,
		c.published_at,
		c.tags
` + searchFilterSQL + `
	ORDER BY %s, c.score_final DESC, c.published_at DESC, c.id
	LIMIT $4 OFFSET $5
`

func searchTokens(query string) []string {
	tokens := strings.FieldsFunc(strings.ToLower(query), func(r rune) bool {
		return unicode.IsSpace(r) || r == ',' || r == ';'
	})
	uniqueTokens := make([]string, 0, len(tokens))
	seen := make(map[string]struct{}, len(tokens))
	for _, token := range tokens {
		if _, ok := seen[token]; ok {
			continue
		}
		seen[token] = struct{}{}
		uniqueTokens = append(uniqueTokens, token)
	}

	return uniqueTokens
}

func searchType(kind string) string {
	kind = strings.ToLower(strings.TrimSpace(kind))
	if kind == "text" {
		return string(domain.Article)
	}

	return kind
}

func searchOrderBy(sortBy string, sortDirection string, tokenCount int) string {
	direction := "DESC"
	if strings.EqualFold(strings.TrimSpace(sortDirection), "asc") {
		direction = "ASC"
	}

	switch strings.ToLower(strings.TrimSpace(sortBy)) {
	case "popularity":
		return "(c.views + c.likes + c.reactions + c.comments) " + direction
	case "publishedat":
		return "c.published_at " + direction
	case "relevance":
		if tokenCount == 0 {
			return "c.score_final DESC"
		}
		return searchRelevanceSQL + " " + direction + ", " + searchPopularitySQL + " DESC"
	case "finalscore":
		return "c.score_final " + direction
	default:
		return "c.score_final DESC"
	}
}

const searchPopularitySQL = `(c.views + c.likes + c.reactions + c.comments)`

const searchRelevanceSQL = `(
	(CASE WHEN strpos(lower(c.title), search_query.query) > 0 THEN 80 ELSE 0 END) +
	coalesce((
		SELECT sum(
			(CASE WHEN strpos(lower(c.title), token) > 0 THEN 20 ELSE 0 END) +
			(tag_matches.exact_count * 140) +
			(tag_matches.partial_count * 70)
		)
		FROM unnest($1::text[]) AS token
		CROSS JOIN LATERAL (
			SELECT
				count(*) FILTER (WHERE tag = token) AS exact_count,
				count(*) FILTER (WHERE tag <> token AND strpos(tag, token) > 0) AS partial_count
			FROM (
				SELECT DISTINCT lower(trim(tag_part.value)) AS tag
				FROM unnest(c.tags) AS raw_tag(value)
				CROSS JOIN LATERAL regexp_split_to_table(raw_tag.value, ',') AS tag_part(value)
				WHERE trim(tag_part.value) <> ''
			) normalized_tags
		) tag_matches
	), 0) +
	(CASE WHEN strpos(lower(c.title), search_query.query) > 0 THEN 20 ELSE 0 END)
)`

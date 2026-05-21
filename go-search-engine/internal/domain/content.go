package domain

import "time"

type ContentType string

const (
	Video   ContentType = "video"
	Article ContentType = "article"
)

type ContentMetrics struct {
	Views       int64
	Likes       int64
	ReadingTime int
	Reactions   int64
	Comments    int64
}

type ContentScore struct {
	Base        float64
	Freshness   float64
	Interaction float64
	Final       float64
	ScoredAt    time.Time
}

// ContentInput is the normalized boundary shared by provider adapters and scoring.
type ContentInput struct {
	ProviderCode string
	ExternalID   string
	Title        string
	Description  string
	ContentType  ContentType
	PublishedAt  time.Time
	Metrics      ContentMetrics
	Tags         []string
	RawPayload   string
}

type Content struct {
	ID          string
	ProviderID  string
	ExternalID  string
	Title       string
	Description string
	ContentType ContentType
	PublishedAt time.Time
	Metrics     ContentMetrics
	Score       ContentScore
	Tags        []string
	RawPayload  string
	CreatedAt   time.Time
	UpdatedAt   time.Time
}

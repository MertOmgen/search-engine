package domain

import (
	"fmt"
	"time"
)

// scoringStrategy keeps content-specific formulas separate from final score composition.
type scoringStrategy interface {
	Coefficient() float64
	Base(metrics ContentMetrics) float64
	Interaction(metrics ContentMetrics) float64
}

type videoStrategy struct{}

func (videoStrategy) Coefficient() float64 {
	return 1.5
}

func (videoStrategy) Base(metrics ContentMetrics) float64 {
	return float64(metrics.Views)/1000 + float64(metrics.Likes)/100
}

func (videoStrategy) Interaction(metrics ContentMetrics) float64 {
	if metrics.Views <= 0 {
		return 0
	}

	return float64(metrics.Likes) / float64(metrics.Views) * 10
}

type articleStrategy struct{}

func (articleStrategy) Coefficient() float64 {
	return 1
}

func (articleStrategy) Base(metrics ContentMetrics) float64 {
	return float64(metrics.ReadingTime) + float64(metrics.Reactions)/50
}

func (articleStrategy) Interaction(metrics ContentMetrics) float64 {
	if metrics.ReadingTime <= 0 {
		return 0
	}

	return float64(metrics.Reactions) / float64(metrics.ReadingTime) * 5
}

type ScoreService struct {
	clock      func() time.Time
	strategies map[ContentType]scoringStrategy
}

func NewScoreService(clock func() time.Time) ScoreService {
	return ScoreService{
		clock: clock,
		strategies: map[ContentType]scoringStrategy{
			Video:   videoStrategy{},
			Article: articleStrategy{},
		},
	}
}

func (s ScoreService) Calculate(kind ContentType, metrics ContentMetrics, publishedAt time.Time) (ContentScore, error) {
	strategy, ok := s.strategies[kind]
	if !ok {
		return ContentScore{}, fmt.Errorf("unsupported content type %q: %w", kind, ErrValidation)
	}

	now := s.clock()
	base := strategy.Base(metrics)
	freshness := freshnessScore(now, publishedAt)
	interaction := strategy.Interaction(metrics)

	return ContentScore{
		Base:        base,
		Freshness:   freshness,
		Interaction: interaction,
		Final:       base*strategy.Coefficient() + freshness + interaction,
		ScoredAt:    now,
	}, nil
}

func freshnessScore(now time.Time, publishedAt time.Time) float64 {
	age := now.Sub(publishedAt)

	switch {
	case age <= 7*24*time.Hour:
		return 5
	case age <= 30*24*time.Hour:
		return 3
	case age <= 90*24*time.Hour:
		return 1
	default:
		return 0
	}
}

package domain

import (
	"errors"
	"testing"
	"time"
)

func TestScoreServiceCalculate(t *testing.T) {
	now := time.Date(2026, time.May, 21, 12, 0, 0, 0, time.UTC)

	tests := []struct {
		name    string
		kind    ContentType
		metrics ContentMetrics
		want    float64
	}{
		{
			name:    "video",
			kind:    Video,
			metrics: ContentMetrics{Views: 1000, Likes: 100},
			want:    9,
		},
		{
			name:    "article",
			kind:    Article,
			metrics: ContentMetrics{ReadingTime: 10, Reactions: 50},
			want:    41,
		},
	}

	service := NewScoreService(now)

	for _, tt := range tests {
		t.Run(tt.name, func(t *testing.T) {
			score, err := service.Calculate(tt.kind, tt.metrics, now.AddDate(0, 0, -3))
			if err != nil {
				t.Fatalf("Calculate() error = %v", err)
			}

			if score.Final != tt.want {
				t.Errorf("Final = %v, want %v", score.Final, tt.want)
			}
		})
	}
}

func TestScoreServiceCalculateRejectsUnknownContentType(t *testing.T) {
	now := time.Date(2026, time.May, 21, 12, 0, 0, 0, time.UTC)
	service := NewScoreService(now)

	_, err := service.Calculate("podcast", ContentMetrics{}, now)
	if !errors.Is(err, ErrValidation) {
		t.Fatalf("Calculate() error = %v, want ErrValidation", err)
	}
}

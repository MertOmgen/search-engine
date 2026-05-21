package domain

import (
	"errors"
	"reflect"
	"testing"
	"time"
)

func TestScoreServiceCalculate(t *testing.T) {
	now := time.Date(2026, time.May, 21, 12, 0, 0, 0, time.UTC)

	tests := []struct {
		name         string
		kind         ContentType
		metrics      ContentMetrics
		wantBase     float64
		wantFresh    float64
		wantInteract float64
		wantFinal    float64
	}{
		{
			name:         "video",
			kind:         Video,
			metrics:      ContentMetrics{Views: 1000, Likes: 100},
			wantBase:     2,
			wantFresh:    5,
			wantInteract: 1,
			wantFinal:    9,
		},
		{
			name:         "article",
			kind:         Article,
			metrics:      ContentMetrics{ReadingTime: 10, Reactions: 50},
			wantBase:     11,
			wantFresh:    5,
			wantInteract: 25,
			wantFinal:    41,
		},
	}

	service := NewScoreService(func() time.Time { return now })

	for _, tt := range tests {
		t.Run(tt.name, func(t *testing.T) {
			score, err := service.Calculate(tt.kind, tt.metrics, now.AddDate(0, 0, -3))
			if err != nil {
				t.Fatalf("Calculate() error = %v", err)
			}

			if score.Base != tt.wantBase {
				t.Errorf("Base = %v, want %v", score.Base, tt.wantBase)
			}

			if score.Freshness != tt.wantFresh {
				t.Errorf("Freshness = %v, want %v", score.Freshness, tt.wantFresh)
			}

			if score.Interaction != tt.wantInteract {
				t.Errorf("Interaction = %v, want %v", score.Interaction, tt.wantInteract)
			}

			if score.Final != tt.wantFinal {
				t.Errorf("Final = %v, want %v", score.Final, tt.wantFinal)
			}

			if !score.ScoredAt.Equal(now) {
				t.Errorf("ScoredAt = %v, want %v", score.ScoredAt, now)
			}
		})
	}
}

func TestScoreServiceCalculateRejectsUnknownContentType(t *testing.T) {
	now := time.Date(2026, time.May, 21, 12, 0, 0, 0, time.UTC)
	service := NewScoreService(func() time.Time { return now })

	_, err := service.Calculate("podcast", ContentMetrics{}, now)
	if !errors.Is(err, ErrValidation) {
		t.Fatalf("Calculate() error = %v, want ErrValidation", err)
	}
}

func TestScoreServiceCalculateFreshnessTiers(t *testing.T) {
	now := time.Date(2026, time.May, 21, 12, 0, 0, 0, time.UTC)

	tests := []struct {
		name          string
		age           time.Duration
		wantFreshness float64
	}{
		{name: "at seven days", age: 7 * 24 * time.Hour, wantFreshness: 5},
		{name: "after seven days", age: 7*24*time.Hour + time.Nanosecond, wantFreshness: 3},
		{name: "at thirty days", age: 30 * 24 * time.Hour, wantFreshness: 3},
		{name: "after thirty days", age: 30*24*time.Hour + time.Nanosecond, wantFreshness: 1},
		{name: "at ninety days", age: 90 * 24 * time.Hour, wantFreshness: 1},
		{name: "beyond ninety days", age: 90*24*time.Hour + time.Nanosecond, wantFreshness: 0},
	}

	service := NewScoreService(func() time.Time { return now })

	for _, tt := range tests {
		t.Run(tt.name, func(t *testing.T) {
			score, err := service.Calculate(Article, ContentMetrics{}, now.Add(-tt.age))
			if err != nil {
				t.Fatalf("Calculate() error = %v", err)
			}

			if score.Freshness != tt.wantFreshness {
				t.Errorf("Freshness = %v, want %v", score.Freshness, tt.wantFreshness)
			}

			if score.Final != tt.wantFreshness {
				t.Errorf("Final = %v, want freshness-only score %v", score.Final, tt.wantFreshness)
			}
		})
	}
}

func TestScoreServiceCalculateAvoidsNonPositiveInteractionDivisors(t *testing.T) {
	now := time.Date(2026, time.May, 21, 12, 0, 0, 0, time.UTC)

	tests := []struct {
		name    string
		kind    ContentType
		metrics ContentMetrics
	}{
		{name: "video zero views", kind: Video, metrics: ContentMetrics{Views: 0, Likes: 25}},
		{name: "video negative views", kind: Video, metrics: ContentMetrics{Views: -10, Likes: 25}},
		{name: "article zero reading time", kind: Article, metrics: ContentMetrics{ReadingTime: 0, Reactions: 40}},
		{name: "article negative reading time", kind: Article, metrics: ContentMetrics{ReadingTime: -10, Reactions: 40}},
	}

	service := NewScoreService(func() time.Time { return now })

	for _, tt := range tests {
		t.Run(tt.name, func(t *testing.T) {
			score, err := service.Calculate(tt.kind, tt.metrics, now.Add(-100*24*time.Hour))
			if err != nil {
				t.Fatalf("Calculate() error = %v", err)
			}

			if score.Interaction != 0 {
				t.Errorf("Interaction = %v, want 0", score.Interaction)
			}
		})
	}
}

func TestScoreServiceCalculateEvaluatesClockDuringCalculation(t *testing.T) {
	firstNow := time.Date(2026, time.May, 21, 12, 0, 0, 0, time.UTC)
	calculateNow := firstNow.Add(48 * time.Hour)
	now := firstNow
	service := NewScoreService(func() time.Time { return now })
	now = calculateNow

	score, err := service.Calculate(Article, ContentMetrics{}, calculateNow.Add(-8*24*time.Hour))
	if err != nil {
		t.Fatalf("Calculate() error = %v", err)
	}

	if score.Freshness != 3 {
		t.Errorf("Freshness = %v, want calculation-time tier 3", score.Freshness)
	}

	if !score.ScoredAt.Equal(calculateNow) {
		t.Errorf("ScoredAt = %v, want %v", score.ScoredAt, calculateNow)
	}
}

func TestDomainModelPlanContract(t *testing.T) {
	contentType := reflect.TypeOf(ContentType(""))
	timeType := reflect.TypeOf(time.Time{})

	inputTypeField, ok := reflect.TypeOf(ContentInput{}).FieldByName("Type")
	if !ok || inputTypeField.Type != contentType {
		t.Errorf("ContentInput.Type = %v, want ContentType", inputTypeField.Type)
	}

	contentTypeFields := reflect.TypeOf(Content{})
	persistedTypeField, ok := contentTypeFields.FieldByName("Type")
	if !ok || persistedTypeField.Type != contentType {
		t.Errorf("Content.Type = %v, want ContentType", persistedTypeField.Type)
	}

	for _, name := range []string{"CreatedAt", "UpdatedAt"} {
		if _, ok := contentTypeFields.FieldByName(name); ok {
			t.Errorf("Content.%s must stay outside the Task 2 contract", name)
		}
	}

	completedAtField, ok := reflect.TypeOf(ProviderSyncRun{}).FieldByName("CompletedAt")
	if !ok || completedAtField.Type != timeType {
		t.Errorf("ProviderSyncRun.CompletedAt = %v, want time.Time", completedAtField.Type)
	}
}

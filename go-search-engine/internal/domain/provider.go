package domain

import "time"

type Provider struct {
	ID       string
	Name     string
	Code     string
	BaseURL  string
	IsActive bool
}

type SyncStatus string

const (
	SyncCompleted SyncStatus = "completed"
	SyncFailed    SyncStatus = "failed"
)

type ProviderSyncRun struct {
	ID             string
	ProviderID     string
	StartedAt      time.Time
	CompletedAt    *time.Time
	Status         SyncStatus
	TotalItems     int
	SucceededItems int
	FailedItems    int
	ErrorMessage   string
}

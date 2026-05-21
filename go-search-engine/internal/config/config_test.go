package config

import "testing"

func TestLoadUsesLearningDefaultsForEmptyEnvironment(t *testing.T) {
	t.Setenv("GO_SEARCH_ENGINE_DATABASE_URL", "")
	t.Setenv("GO_SEARCH_ENGINE_PORT", "")

	cfg, err := Load()
	if err != nil {
		t.Fatalf("Load() error = %v", err)
	}

	if cfg.Port != "8081" {
		t.Errorf("Port = %q, want %q", cfg.Port, "8081")
	}

	if cfg.DatabaseURL == "" {
		t.Error("DatabaseURL should not be empty")
	}
}

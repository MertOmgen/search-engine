package config

import "testing"

func TestLoadUsesLearningDefaultsForEmptyEnvironment(t *testing.T) {
	t.Setenv("GO_SEARCH_ENGINE_DATABASE_URL", "")
	t.Setenv("GO_SEARCH_ENGINE_PORT", "")
	t.Setenv("GO_SEARCH_ENGINE_JSON_PROVIDER_URL", "")
	t.Setenv("GO_SEARCH_ENGINE_XML_PROVIDER_URL", "")

	cfg, err := Load()
	if err != nil {
		t.Fatalf("Load() error = %v", err)
	}

	if cfg.Port != "8081" {
		t.Errorf("Port = %q, want %q", cfg.Port, "8081")
	}

	if cfg.DatabaseURL != "postgres://search_engine:search_engine@localhost:5432/search_engine?sslmode=disable" {
		t.Errorf("DatabaseURL = %q, want learning default", cfg.DatabaseURL)
	}

	if cfg.JSONProviderURL != "https://raw.githubusercontent.com/WEG-Technology/mock/refs/heads/main/v2/provider1" {
		t.Errorf("JSONProviderURL = %q, want learning default", cfg.JSONProviderURL)
	}

	if cfg.XMLProviderURL != "https://raw.githubusercontent.com/WEG-Technology/mock/refs/heads/main/v2/provider2" {
		t.Errorf("XMLProviderURL = %q, want learning default", cfg.XMLProviderURL)
	}
}

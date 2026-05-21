package config

import "os"

const (
	defaultPort            = "8081"
	defaultDatabaseURL     = "postgres://search_engine:search_engine@localhost:5432/search_engine?sslmode=disable"
	defaultJSONProviderURL = "https://raw.githubusercontent.com/WEG-Technology/mock/refs/heads/main/v2/provider1"
	defaultXMLProviderURL  = "https://raw.githubusercontent.com/WEG-Technology/mock/refs/heads/main/v2/provider2"
)

// Config keeps runtime settings explicit for Go learners, instead of hiding them
// inside dependency-injection wiring that is harder to trace while learning.
type Config struct {
	Port             string
	DatabaseURL      string
	JSONProviderURL  string
	XMLProviderURL   string
	RequestPerMinute int
}

func Load() (Config, error) {
	cfg := Config{
		Port:             defaultPort,
		DatabaseURL:      defaultDatabaseURL,
		JSONProviderURL:  defaultJSONProviderURL,
		XMLProviderURL:   defaultXMLProviderURL,
		RequestPerMinute: 60,
	}

	if port := os.Getenv("GO_SEARCH_ENGINE_PORT"); port != "" {
		cfg.Port = port
	}

	if databaseURL := os.Getenv("GO_SEARCH_ENGINE_DATABASE_URL"); databaseURL != "" {
		cfg.DatabaseURL = databaseURL
	}

	if jsonProviderURL := os.Getenv("GO_SEARCH_ENGINE_JSON_PROVIDER_URL"); jsonProviderURL != "" {
		cfg.JSONProviderURL = jsonProviderURL
	}

	if xmlProviderURL := os.Getenv("GO_SEARCH_ENGINE_XML_PROVIDER_URL"); xmlProviderURL != "" {
		cfg.XMLProviderURL = xmlProviderURL
	}

	return cfg, nil
}

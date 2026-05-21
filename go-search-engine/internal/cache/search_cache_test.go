package cache

import "testing"

func TestMemorySearchCacheInvalidatesGeneration(t *testing.T) {
	cache := NewMemorySearchCache()
	cache.Set("query", "first result")

	cache.Invalidate()

	if _, ok := cache.Get("query"); ok {
		t.Fatal("Get() returned a value from an invalidated generation")
	}

	cache.Set("query", "next result")

	got, ok := cache.Get("query")
	if !ok {
		t.Fatal("Get() missed a value from the active generation")
	}
	if got != "next result" {
		t.Errorf("Get() = %v, want %q", got, "next result")
	}
}

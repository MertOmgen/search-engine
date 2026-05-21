package cache

import "testing"

func TestMemorySearchCacheInvalidatesGeneration(t *testing.T) {
	cache := NewMemorySearchCache()
	_, generation, ok := cache.Get("query")
	if ok {
		t.Fatal("Get() returned an uncached value")
	}
	if !cache.Set("query", generation, "first result") {
		t.Fatal("Set() rejected a value from the active generation")
	}

	cache.Invalidate()

	if _, generation, ok = cache.Get("query"); ok {
		t.Fatal("Get() returned a value from an invalidated generation")
	}

	if !cache.Set("query", generation, "next result") {
		t.Fatal("Set() rejected a value from the active generation")
	}

	got, _, ok := cache.Get("query")
	if !ok {
		t.Fatal("Get() missed a value from the active generation")
	}
	if got != "next result" {
		t.Errorf("Get() = %v, want %q", got, "next result")
	}
}

func TestMemorySearchCacheRejectsStaleGenerationWrite(t *testing.T) {
	cache := NewMemorySearchCache()
	_, generation, ok := cache.Get("query")
	if ok {
		t.Fatal("Get() returned an uncached value")
	}

	cache.Invalidate()

	if cache.Set("query", generation, "stale result") {
		t.Fatal("Set() accepted a value for an invalidated generation")
	}
	if _, _, ok := cache.Get("query"); ok {
		t.Fatal("Get() returned a stale value")
	}
}

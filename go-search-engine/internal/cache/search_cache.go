package cache

import "sync"

type SearchCache interface {
	Get(string) (any, uint64, bool)
	Set(string, uint64, any) bool
	Invalidate()
}

type MemorySearchCache struct {
	mu         sync.Mutex
	generation uint64
	values     map[string]searchCacheEntry
}

type searchCacheEntry struct {
	generation uint64
	value      any
}

func NewMemorySearchCache() *MemorySearchCache {
	return &MemorySearchCache{values: make(map[string]searchCacheEntry)}
}

func (c *MemorySearchCache) Get(key string) (any, uint64, bool) {
	c.mu.Lock()
	defer c.mu.Unlock()

	entry, ok := c.values[key]
	if !ok || entry.generation != c.generation {
		return nil, c.generation, false
	}

	return entry.value, c.generation, true
}

func (c *MemorySearchCache) Set(key string, generation uint64, value any) bool {
	c.mu.Lock()
	defer c.mu.Unlock()

	if generation != c.generation {
		return false
	}
	if c.values == nil {
		c.values = make(map[string]searchCacheEntry)
	}

	c.values[key] = searchCacheEntry{
		generation: c.generation,
		value:      value,
	}

	return true
}

// Generations let sync invalidate all prior searches without coupling to key shape.
func (c *MemorySearchCache) Invalidate() {
	c.mu.Lock()
	defer c.mu.Unlock()

	c.generation++
}

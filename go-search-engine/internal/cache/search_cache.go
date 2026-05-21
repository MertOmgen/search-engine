package cache

import "sync"

type SearchCache interface {
	Get(string) (any, bool)
	Set(string, any)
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

func (c *MemorySearchCache) Get(key string) (any, bool) {
	c.mu.Lock()
	defer c.mu.Unlock()

	entry, ok := c.values[key]
	if !ok || entry.generation != c.generation {
		return nil, false
	}

	return entry.value, true
}

func (c *MemorySearchCache) Set(key string, value any) {
	c.mu.Lock()
	defer c.mu.Unlock()

	if c.values == nil {
		c.values = make(map[string]searchCacheEntry)
	}

	c.values[key] = searchCacheEntry{
		generation: c.generation,
		value:      value,
	}
}

// Generations let sync invalidate all prior searches without coupling to key shape.
func (c *MemorySearchCache) Invalidate() {
	c.mu.Lock()
	defer c.mu.Unlock()

	c.generation++
}

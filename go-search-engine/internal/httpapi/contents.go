package httpapi

import (
	"fmt"
	"net/http"
	"strconv"

	"github.com/go-chi/chi/v5"

	"github.com/MertOmgen/search-engine/go-search-engine/internal/content"
	"github.com/MertOmgen/search-engine/go-search-engine/internal/domain"
)

type contentHandler struct {
	service ContentService
}

func (h contentHandler) search(w http.ResponseWriter, r *http.Request) {
	request, err := parseSearchRequest(r)
	if err != nil {
		writeError(w, err)
		return
	}

	page, err := h.service.Search(r.Context(), request)
	if err != nil {
		writeError(w, err)
		return
	}

	writeJSON(w, http.StatusOK, page)
}

func (h contentHandler) details(w http.ResponseWriter, r *http.Request) {
	item, err := h.service.Details(r.Context(), chi.URLParam(r, "id"))
	if err != nil {
		writeError(w, err)
		return
	}

	writeJSON(w, http.StatusOK, item)
}

func parseSearchRequest(r *http.Request) (content.SearchRequest, error) {
	query := r.URL.Query()

	page, err := queryInt(query.Get("page"), 1, "page")
	if err != nil {
		return content.SearchRequest{}, err
	}
	pageSize, err := queryInt(query.Get("pageSize"), 20, "page size")
	if err != nil {
		return content.SearchRequest{}, err
	}

	return content.SearchRequest{
		Query:         query.Get("q"),
		Type:          query.Get("type"),
		SortBy:        queryString(query.Get("sortBy"), "finalScore"),
		SortDirection: queryString(query.Get("sortDirection"), "desc"),
		Page:          page,
		PageSize:      pageSize,
	}, nil
}

func queryString(value string, fallback string) string {
	if value == "" {
		return fallback
	}

	return value
}

func queryInt(value string, fallback int, name string) (int, error) {
	if value == "" {
		return fallback, nil
	}

	parsed, err := strconv.Atoi(value)
	if err != nil || parsed <= 0 {
		return 0, fmt.Errorf("%s must be greater than zero: %w", name, domain.ErrValidation)
	}

	return parsed, nil
}

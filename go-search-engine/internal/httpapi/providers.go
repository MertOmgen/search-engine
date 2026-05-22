package httpapi

import (
	"net/http"
)

type providerHandler struct {
	sync SyncService
	runs SyncRunReader
}

func (h providerHandler) syncProviders(w http.ResponseWriter, r *http.Request) {
	summary, err := h.sync.Run(r.Context())
	if err != nil {
		writeError(w, err)
		return
	}

	writeJSON(w, http.StatusOK, newSyncSummaryResponse(summary))
}

func (h providerHandler) syncRuns(w http.ResponseWriter, r *http.Request) {
	limit, err := queryInt(r.URL.Query().Get("limit"), 20, "limit")
	if err != nil {
		writeError(w, err)
		return
	}

	runs, err := h.runs.SyncRuns(r.Context(), limit)
	if err != nil {
		writeError(w, err)
		return
	}

	writeJSON(w, http.StatusOK, newSyncRunResponses(runs))
}

package httpapi

import (
	"context"
	"net/http"
)

type healthHandler struct {
	check func(context.Context) error
}

func (h healthHandler) get(w http.ResponseWriter, r *http.Request) {
	if h.check != nil {
		if err := h.check(r.Context()); err != nil {
			writeError(w, err)
			return
		}
	}

	writeJSON(w, http.StatusOK, map[string]string{"status": "ok"})
}

# InteliVej — Roadmap

> See [GOAL.md](GOAL.md) for the full product vision.

---

## Done

- [x] **3-service architecture** — MCP server (5000) + ASP.NET Core API (5001) + Blazor Server UI (5021)
- [x] **DAR API integration** — Danish address autocomplete via `api.dataforsyningen.dk/autocomplete` with fuzzy search
- [x] **MCP tool bus** — `search_dar_locations`, `get_spell_correction`, `get_spell_suggestions` exposed over JSON-RPC 2.0
- [x] **Blazor UI** — MudBlazor autocomplete, address detail form, OpenLayers map with marker
- [x] **Bug fixes** — swapped spell-tool handlers, lat/lon parameter swap, hardcoded postal code
- [x] **Few-shot examples in system prompt** — 3 structured examples in `AiSearchService.BuildSystemPrompt()`
- [x] **Docker Compose** — `Dockerfile` per service, health-check-gated startup order, `.env.example` for secrets
- [x] **Dead code cleanup** — removed demo pages, unused models, fixed `server.json` package name
- [x] **Conversation memory (backend)** — `ConversationStore` + `HandleChatAsync` with session history (kept for future use, not wired to UI)
- [x] **Personal GitHub repo** — code pushed to `github.com/Sathwikbangera/InteliVej` (private)

---

## In Progress

- [ ] **Deterministic search pipeline** — replace agentic loop with:
  1. `QueryPreprocessor`: AI expands user input into 3–4 search variants
  2. Parallel DAR calls for each variant via `AIMcpClientService`
  3. Aggregate + deduplicate results
  4. `ResultReranker`: score by closeness to original query (starts-with > contains > char-overlap)
  5. UI: remove chat panel, show "Found X matches" status for 3 seconds

---

## Up Next

- [ ] **LangSmith tracing** — instrument the search pipeline with trace spans per variant call; record latency and result counts (free Developer tier)
- [ ] **RAG + Pinecone** — embed documents with `text-embedding-3-small` (Azure OpenAI), upsert to Pinecone, retrieve top-k at query time, inject context into preprocessing prompt

---

## Future / Nice to Have

- [ ] **Personalised reranking** — boost addresses the user has previously selected
- [ ] **Geofencing** — rank addresses near user's registered work location higher
- [ ] Upgrade `ConversationStore` from in-memory to Redis
- [ ] Move Azure OpenAI keys from `appsettings.json` to Azure Key Vault or user secrets
- [ ] Rate limiting on the search endpoint
- [ ] CORS restricted to known origins (currently `AllowAnyOrigin`)
- [ ] Remove unused `EntityFrameworkCore.SqlServer` dependency from API project
- [ ] Auth on API and MCP endpoints (production readiness)

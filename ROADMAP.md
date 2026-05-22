# AiDAR Roadmap

## Quick Wins

- [x] **Few-shot examples in system prompt** — 3 structured examples added to `AiDarSearchApi/Services/AiSearchService.cs`
- [x] **Docker Compose** — `Dockerfile` per service + `docker-compose.yml` with health-check-gated startup order; secrets via `.env` file (see `.env.example`)
- [x] **Dead code cleanup** — removed `Counter.razor`, `FetchData.razor`, `WeatherForecast.cs`, `WeatherForecastService.cs`, `MCPResponse.cs`; fixed `server.json` package name; removed dead NavMenu links; API base URL now configurable via `ApiBaseUrl` env var; Index.razor uses relative URL

## Medium Effort

- [ ] **Persistent conversation memory** — Redis or in-memory session store keyed by session ID; thread message history through `/api/search/chat`; wire UI to use the chat endpoint instead of ai-search for follow-up queries.
- [ ] **Observability / tracing** — instrument the agentic loop with trace spans per tool call and per iteration using Azure Application Insights or LangSmith. Record token counts, latency, and tool hit rates.

## Bigger Lift

- [ ] **RAG + Pinecone** — document ingestion pipeline, embed with `text-embedding-3-small` (Azure OpenAI), upsert to Pinecone, retrieve top-k at query time, inject retrieved context into the prompt before the AI answers.

## Fixed (done)

- [x] Swapped spell tool handlers in `McpJsonController.cs` (`get_spell_correction` ↔ `get_spell_suggestion`)
- [x] Lat/Lon parameter swap in `Index.razor` → `LocationMap` call
- [x] Hardcoded postal code `"2990"` — replaced with optional user-controlled filter field

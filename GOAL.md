# InteliVej — Product Goal

## The Core Idea

User searches a keyword → AI enhances it → DAR API returns results → AI reranks them → user gets the best results first.

**The AI is not a chatbot. It is invisible middleware.**

---

## How It Works

```
User types "cop"
        ↓
AI Preprocessing
  Generates expanded/corrected search variants:
  ["cop", "copenhagen", "københavn", "copholm"]
        ↓
Parallel DAR API Searches
  search_dar_locations("cop")
  search_dar_locations("copenhagen")
  search_dar_locations("københavn")
  search_dar_locations("copholm")
        ↓
Aggregate + Deduplicate
  Merge all results, remove duplicates by address ID
        ↓
Rerank
  Closest match to original input ("cop") ranks first:
  1. Copenhagen (starts with "cop") ← highest
  2. Copholm
  3. ...
        ↓
UI shows ranked address list in autocomplete dropdown
```

---

## UI Behaviour

| State | What the user sees |
|---|---|
| Typing | Debounced 400ms — nothing yet |
| Searching | Floating panel: "AI Cooking… AI Searching… AI Thinking…" with animated dots |
| Done | Floating panel: "Found 12 matches" ✓ — disappears after 3 seconds |
| Select | Address form fills in (street, number, postal code, city) + map marker |

---

## What the AI Does (and Does NOT Do)

| AI does | AI does NOT do |
|---|---|
| Correct misspellings ("Koopenhavn" → "København") | Have conversations |
| Expand short queries ("cop" → "Copenhagen") | Explain results in text |
| Generate multiple search variants | Answer questions |
| Help deduplicate and rank results | Remember past sessions (yet) |

---

## Future Enhancements

1. **Personalised reranking** — rank results based on the user's past search history (addresses they've selected before appear higher)
2. **Geofencing** — show addresses near the user's registered work location at the top
3. **Session persistence** — upgrade in-memory store to Redis for cross-restart continuity
4. **RAG pipeline** — embed address documents in Pinecone vector store for semantic retrieval

---

## Architecture (3-Service Stack)

```
AiDarSearchUI  (Blazor Server, port 5021)
      ↓ HTTP POST /api/search/ai-search
AiDarSearchApi (ASP.NET Core, port 5001)
      ↓ JSON-RPC via AIMcpClientService
AIDarSearchMCP (MCP Server, port 5000)
      ↓ HTTPS
api.dataforsyningen.dk  (Danish DAR API — free, no auth)
```

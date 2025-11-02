using AiDarSearchApi.Models;

namespace AiDarSearchApi.Services;

public class AiRerankerService : IReranker
{
    public Task<List<SuggestionDto>> RerankAsync(SearchRequest request, List<SuggestionDto> candidates, ParseResult parseResult, CancellationToken ct = default)
    {
        // Simple ranking logic:
        // 1. Boost local postnr
        // 2. Keep original order for others
        foreach (var c in candidates)
        {
            c.Score = c.Postnr == request.UserLocation?.Postnr ? 1.0 : 0.5;
            c.Reasons.Add(c.Postnr == request.UserLocation?.Postnr ? "local_boost" : "fallback");
        }
        var ranked = candidates.OrderByDescending(x => x.Score).ToList();
        return Task.FromResult(ranked);
    }
}


using AiDarSearchApi.Models;

namespace AiDarSearchApi.Services;

public interface IReranker
{
    Task<List<SuggestionDto>> RerankAsync(SearchRequest request, List<SuggestionDto> candidates, ParseResult parseResult, CancellationToken ct = default);
}


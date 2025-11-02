using AiDarSearchApi.Models;

namespace AiDarSearchApi.Services;

public interface IDarClient
{
    Task<List<DarCandidate>> AutocompleteAsync(string query, string postnr = null, CancellationToken ct = default);
}

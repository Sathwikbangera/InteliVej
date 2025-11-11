using AiDarSearchApi.Models;

namespace AiDarSearchApi.Services;

public interface ILLMService
{
    Task<ParseResult> ParseQueryAsync(string query, int caretPos, UserLocation userLocation, CancellationToken ct = default);
    Task<string> GetSpellingSuggestionAsync(string quer, CancellationToken ct = default);
    Task<string> GetChatReply(string quer, CancellationToken ct = default);

    Task<string> GetAutofill(string quer, CancellationToken ct = default);
    Task<List<string>> GetSuggestions(string query, CancellationToken ct = default);


}

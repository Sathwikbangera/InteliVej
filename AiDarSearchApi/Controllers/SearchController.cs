using AiDarSearchApi.Services;
using Microsoft.AspNetCore.Mvc;

namespace AiDarSearchApi.Controllers
{

    [ApiController]
    [Route("api/[controller]")]
    public class SearchController : ControllerBase
    {
        private readonly AiSearchService _aiSearch;
        private readonly ConversationStore _conversationStore;
        private readonly ILogger<SearchController> _logger;

        public SearchController(AiSearchService aiSearch, ConversationStore conversationStore, ILogger<SearchController> logger)
        {
            _aiSearch = aiSearch;
            _conversationStore = conversationStore;
            _logger = logger;
        }

        /// <summary>
        /// AI-powered search endpoint that intelligently routes queries to the right MCP tools
        /// </summary>
        /// <param name="request">Search request with query and optional context</param>
        /// <param name="ct">Cancellation token</param>
        /// <returns>AI-generated response with tool execution details</returns>
        [HttpPost("ai-search")]
        public async Task<IActionResult> AiSearch([FromBody] SearchRequest request, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(request.Query))
            {
                return BadRequest(new { error = "Query is required" });
            }

            _logger.LogInformation("AI Search request Query: {Query}", request.Query);
            _logger.LogInformation("AI Search request postnr: {postnr}", request.Postnr);

            try
            {
                var result = await _aiSearch.HandleQueryAsync(
                    request.Query,
                    request.Postnr,
                    ct);
                Console.WriteLine("AI Search completed successfully.");
                return Ok(new
                {
                    success = result.Success, //true false
                    answer = result.Answer, //ai text
                    query = request.Query, //text
                    toolExecutions = result.ToolExecutions.Select(te => new
                    {
                        tool = te.ToolName,
                        arguments = te.Arguments,
                        result = te.Result,
                        error = te.Error
                    }),
                    iterations = result.TotalIterations,
                    timestamp = DateTime.UtcNow
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in AI search");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        /// <summary>
        /// Conversational chat endpoint with persistent session history
        /// </summary>
        [HttpPost("chat")]
        public async Task<IActionResult> Chat([FromBody] ChatRequest request, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(request.Message))
                return BadRequest(new { error = "Message is required" });

            var sessionId = request.SessionId ?? ConversationStore.NewSessionId();
            var history = _conversationStore.GetHistory(sessionId);

            _logger.LogInformation("Chat [{SessionId}] history={Turns} message={Message}",
                sessionId, history.Count, request.Message);

            try
            {
                var result = await _aiSearch.HandleChatAsync(request.Message, history, request.Postnr, ct);
                _conversationStore.SaveHistory(sessionId, result.UpdatedHistory);

                return Ok(new
                {
                    success = true,
                    reply = result.Answer,
                    sessionId,
                    toolExecutions = result.ToolExecutions.Select(te => new
                    {
                        tool = te.ToolName,
                        result = te.Result,
                        error = te.Error
                    }),
                    iterations = result.TotalIterations
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in chat session {SessionId}", sessionId);
                return StatusCode(500, new { error = ex.Message, sessionId });
            }
        }

        /// <summary>
        /// Health check endpoint
        /// </summary>
        [HttpGet("health")]
        public IActionResult Health()
        {
            return Ok(new
            {
                status = "healthy",
                service = "AI-Powered Search API",
                timestamp = DateTime.UtcNow
            });
        }
    }

    // Request models
    public class SearchRequest
    {
        public string Query { get; set; } = string.Empty;
        public string? Postnr { get; set; }
    }

    public class ChatRequest
    {
        public string Message { get; set; } = string.Empty;
        public string? SessionId { get; set; }
        public string? Postnr { get; set; }
    }
}
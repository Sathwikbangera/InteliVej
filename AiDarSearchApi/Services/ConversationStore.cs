using OpenAI.Chat;
using System.Collections.Concurrent;

namespace AiDarSearchApi.Services;

// TODO: upgrade to Redis for persistence across restarts and horizontal scaling
public class ConversationStore
{
    private static readonly TimeSpan SessionTimeout = TimeSpan.FromMinutes(30);
    private readonly ConcurrentDictionary<string, ConversationSession> _sessions = new();

    public static string NewSessionId() => Guid.NewGuid().ToString("N");

    public List<ChatMessage> GetHistory(string sessionId)
    {
        if (_sessions.TryGetValue(sessionId, out var session) &&
            DateTime.UtcNow - session.LastAccessed < SessionTimeout)
        {
            session.LastAccessed = DateTime.UtcNow;
            return session.Messages;
        }
        _sessions.TryRemove(sessionId, out _);
        return new List<ChatMessage>();
    }

    public void SaveHistory(string sessionId, List<ChatMessage> messages)
    {
        _sessions[sessionId] = new ConversationSession
        {
            Messages = messages,
            LastAccessed = DateTime.UtcNow
        };
        PurgeExpired();
    }

    public void ClearSession(string sessionId) => _sessions.TryRemove(sessionId, out _);

    private void PurgeExpired()
    {
        var cutoff = DateTime.UtcNow - SessionTimeout;
        foreach (var key in _sessions.Keys.ToList())
            if (_sessions.TryGetValue(key, out var s) && s.LastAccessed < cutoff)
                _sessions.TryRemove(key, out _);
    }
}

public class ConversationSession
{
    public List<ChatMessage> Messages { get; set; } = new();
    public DateTime LastAccessed { get; set; } = DateTime.UtcNow;
}

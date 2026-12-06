namespace Lumivox.Server.Services;

public sealed class GeminiOptions
{
    public string ApiKey { get; set; } = string.Empty;
    public string Model { get; set; } = "gemini-hydrogen";
    public string Endpoint { get; set; } = "https://generativelanguage.googleapis.com/v1beta";
    public int TimeoutSeconds { get; set; } = 25;
    public int RequestsPerMinutePerUser { get; set; } = 15;
}

public sealed record AiResult<T>(bool Success, T? Value, string? ErrorMessage = null);

public sealed record ModerationClassification(bool ShouldFlag, string Reason);

public interface IAiAssistant
{
    bool IsConfigured { get; }
    string ModelName { get; }

    IAsyncEnumerable<string> StreamBotReplyAsync(
        Guid userId,
        string prompt,
        IReadOnlyList<string> contextMessages,
        CancellationToken ct = default);

    Task<AiResult<string>> SummarizeChannelAsync(
        Guid userId,
        IReadOnlyList<string> messages,
        CancellationToken ct = default);

    Task<AiResult<IReadOnlyList<string>>> SuggestRepliesAsync(
        Guid userId,
        IReadOnlyList<string> recentMessages,
        CancellationToken ct = default);

    Task<AiResult<ModerationClassification>> ClassifyModerationAsync(
        Guid userId,
        string messageContent,
        CancellationToken ct = default);

    Task<AiResult<string>> TranslateMessageAsync(
        Guid userId,
        string messageContent,
        string targetLanguage,
        CancellationToken ct = default);
}

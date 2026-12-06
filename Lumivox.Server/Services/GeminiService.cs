using System.Collections.Concurrent;
using System.Net;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace Lumivox.Server.Services;

public sealed class GeminiService(
    HttpClient httpClient,
    IOptions<GeminiOptions> options,
    ILogger<GeminiService> logger) : IAiAssistant
{
    private readonly GeminiOptions _options = options.Value;
    private readonly ConcurrentDictionary<Guid, Queue<DateTimeOffset>> _rateWindows = new();

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_options.ApiKey);
    public string ModelName => string.IsNullOrWhiteSpace(_options.Model) ? "gemini-hydrogen" : _options.Model;

    public async IAsyncEnumerable<string> StreamBotReplyAsync(
        Guid userId,
        string prompt,
        IReadOnlyList<string> contextMessages,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        if (!IsConfigured)
        {
            yield break;
        }

        if (!TryAcquireRateSlot(userId))
        {
            yield return "Rate limit reached. Please wait a moment before asking Lumi again.";
            yield break;
        }

        var contextBlock = contextMessages.Count > 0
            ? "Recent channel context:\n" + string.Join("\n", contextMessages.TakeLast(10)) + "\n\n"
            : string.Empty;

        var fullPrompt =
            "You are Lumi, a concise, friendly community assistant in Lumivox. " +
            "Answer helpfully in 1-4 sentences unless more detail is requested.\n\n" +
            contextBlock +
            $"User message: {prompt}";

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(Math.Max(5, _options.TimeoutSeconds)));

        var url = $"{_options.Endpoint.TrimEnd('/')}/models/{Uri.EscapeDataString(ModelName)}:streamGenerateContent?alt=sse";
        using var req = new HttpRequestMessage(HttpMethod.Post, url);
        req.Headers.Add("x-goog-api-key", _options.ApiKey);
        req.Content = BuildPayload(fullPrompt);

        HttpResponseMessage? resp = null;
        try
        {
            resp = await SendWithRetryAsync(req, cts.Token);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Gemini streaming request failed for user {UserId}", userId);
        }

        if (resp is null || !resp.IsSuccessStatusCode)
        {
            resp?.Dispose();
            yield break;
        }

        using (resp)
        {
            await using var stream = await resp.Content.ReadAsStreamAsync(cts.Token);
            using var reader = new StreamReader(stream);

            while (!reader.EndOfStream && !cts.Token.IsCancellationRequested)
            {
                var line = await reader.ReadLineAsync(cts.Token);
                if (string.IsNullOrWhiteSpace(line) || !line.StartsWith("data:", StringComparison.Ordinal))
                    continue;

                var json = line["data:".Length..].Trim();
                if (json == "[DONE]")
                    break;

                var chunk = ExtractTextFromResponse(json);
                if (!string.IsNullOrEmpty(chunk))
                    yield return chunk;
            }
        }
    }

    public async Task<AiResult<string>> SummarizeChannelAsync(
        Guid userId,
        IReadOnlyList<string> messages,
        CancellationToken ct = default)
    {
        if (messages.Count == 0)
            return new AiResult<string>(false, null, "No messages to summarize.");

        var prompt =
            "Summarize the following community chat messages into 3-5 concise bullet points highlighting key topics and decisions:\n\n" +
            string.Join("\n", messages.TakeLast(40));

        return await GenerateTextAsync(userId, prompt, ct);
    }

    public async Task<AiResult<IReadOnlyList<string>>> SuggestRepliesAsync(
        Guid userId,
        IReadOnlyList<string> recentMessages,
        CancellationToken ct = default)
    {
        if (recentMessages.Count == 0)
            return new AiResult<IReadOnlyList<string>>(false, null, "No context messages.");

        var prompt =
            "Given the recent chat messages below, suggest exactly 3 short, natural casual reply chips (each under 8 words). " +
            "Return ONLY a JSON array of 3 strings.\n\n" +
            string.Join("\n", recentMessages.TakeLast(8));

        var result = await GenerateTextAsync(userId, prompt, ct);
        if (!result.Success || string.IsNullOrWhiteSpace(result.Value))
            return new AiResult<IReadOnlyList<string>>(false, null, result.ErrorMessage);

        try
        {
            var raw = result.Value.Trim();
            if (raw.StartsWith("```"))
            {
                var start = raw.IndexOf('[');
                var end = raw.LastIndexOf(']');
                if (start >= 0 && end > start)
                    raw = raw[start..(end + 1)];
            }

            var parsed = JsonSerializer.Deserialize<List<string>>(raw);
            if (parsed is { Count: > 0 })
                return new AiResult<IReadOnlyList<string>>(true, parsed.Take(3).ToList());
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Failed parsing smart reply JSON from Gemini");
        }

        var lines = result.Value
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(l => l.TrimStart('-', '*', '•', '1', '2', '3', '.', ' '))
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .Take(3)
            .ToList();

        return lines.Count > 0
            ? new AiResult<IReadOnlyList<string>>(true, lines)
            : new AiResult<IReadOnlyList<string>>(false, null, "Unable to parse reply suggestions.");
    }

    public async Task<AiResult<ModerationClassification>> ClassifyModerationAsync(
        Guid userId,
        string messageContent,
        CancellationToken ct = default)
    {
        var prompt =
            "Classify whether the following chat message violates community safety rules (harassment, hate speech, severe abuse, phishing/scam). " +
            "Respond ONLY with JSON: {\"flag\": true|false, \"reason\": \"short reason\"}.\n\n" +
            $"Message: {messageContent}";

        var result = await GenerateTextAsync(userId, prompt, ct);
        if (!result.Success || string.IsNullOrWhiteSpace(result.Value))
            return new AiResult<ModerationClassification>(false, null, result.ErrorMessage);

        try
        {
            var raw = result.Value.Trim();
            var start = raw.IndexOf('{');
            var end = raw.LastIndexOf('}');
            if (start >= 0 && end > start)
                raw = raw[start..(end + 1)];

            using var doc = JsonDocument.Parse(raw);
            var root = doc.RootElement;
            bool flag = root.TryGetProperty("flag", out var f) && f.GetBoolean();
            string reason = root.TryGetProperty("reason", out var r) ? r.GetString() ?? "Flagged by Guardian AI" : "Flagged by Guardian AI";
            return new AiResult<ModerationClassification>(true, new ModerationClassification(flag, reason));
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Failed parsing moderation classification JSON");
            return new AiResult<ModerationClassification>(false, null, "Moderation classification unavailable.");
        }
    }

    public async Task<AiResult<string>> TranslateMessageAsync(
        Guid userId,
        string messageContent,
        string targetLanguage,
        CancellationToken ct = default)
    {
        var prompt =
            $"Translate the following message into {targetLanguage}. Return ONLY the translated text without quotes or commentary:\n\n{messageContent}";
        return await GenerateTextAsync(userId, prompt, ct);
    }

    private async Task<AiResult<string>> GenerateTextAsync(Guid userId, string prompt, CancellationToken ct)
    {
        if (!IsConfigured)
            return new AiResult<string>(false, null, "Gemini API key is not configured.");

        if (!TryAcquireRateSlot(userId))
            return new AiResult<string>(false, null, "AI rate limit reached. Try again in a minute.");

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(Math.Max(5, _options.TimeoutSeconds)));

        var url = $"{_options.Endpoint.TrimEnd('/')}/models/{Uri.EscapeDataString(ModelName)}:generateContent";

        try
        {
            using var resp = await SendWithRetryAsync(() =>
            {
                var req = new HttpRequestMessage(HttpMethod.Post, url);
                req.Headers.Add("x-goog-api-key", _options.ApiKey);
                req.Content = BuildPayload(prompt);
                return req;
            }, cts.Token);

            if (!resp.IsSuccessStatusCode)
            {
                logger.LogWarning("Gemini returned HTTP {StatusCode}", (int)resp.StatusCode);
                return new AiResult<string>(false, null, $"Gemini service returned {(int)resp.StatusCode}.");
            }

            var json = await resp.Content.ReadAsStringAsync(cts.Token);
            var text = ExtractTextFromResponse(json);
            return string.IsNullOrWhiteSpace(text)
                ? new AiResult<string>(false, null, "Empty response from Gemini.")
                : new AiResult<string>(true, text.Trim());
        }
        catch (OperationCanceledException)
        {
            return new AiResult<string>(false, null, "Gemini request timed out.");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Gemini request failed for user {UserId}", userId);
            return new AiResult<string>(false, null, "Gemini service unavailable.");
        }
    }

    private async Task<HttpResponseMessage> SendWithRetryAsync(HttpRequestMessage singleReq, CancellationToken ct)
    {
        // For streaming initial connect, clone payload once per retry
        var bodyBytes = singleReq.Content is not null ? await singleReq.Content.ReadAsByteArrayAsync(ct) : Array.Empty<byte>();
        return await SendWithRetryAsync(() =>
        {
            var req = new HttpRequestMessage(singleReq.Method, singleReq.RequestUri);
            req.Headers.Add("x-goog-api-key", _options.ApiKey);
            req.Content = new ByteArrayContent(bodyBytes);
            req.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/json");
            return req;
        }, ct);
    }

    private async Task<HttpResponseMessage> SendWithRetryAsync(Func<HttpRequestMessage> requestFactory, CancellationToken ct)
    {
        int[] delaysMs = [400, 800, 1600];
        HttpResponseMessage? lastResp = null;

        for (int attempt = 0; attempt <= delaysMs.Length; attempt++)
        {
            using var req = requestFactory();
            try
            {
                lastResp = await httpClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
                if (lastResp.StatusCode != HttpStatusCode.TooManyRequests && (int)lastResp.StatusCode < 500)
                    return lastResp;

                if (attempt == delaysMs.Length)
                    return lastResp;

                lastResp.Dispose();
            }
            catch (HttpRequestException) when (attempt < delaysMs.Length)
            {
                // transient network error, retry with backoff
            }

            await Task.Delay(delaysMs[attempt], ct);
        }

        return lastResp!;
    }

    private bool TryAcquireRateSlot(Guid userId)
    {
        var limit = Math.Max(1, _options.RequestsPerMinutePerUser);
        var queue = _rateWindows.GetOrAdd(userId, _ => new Queue<DateTimeOffset>());
        var cutoff = DateTimeOffset.UtcNow.AddMinutes(-1);

        lock (queue)
        {
            while (queue.Count > 0 && queue.Peek() < cutoff)
                queue.Dequeue();

            if (queue.Count >= limit)
                return false;

            queue.Enqueue(DateTimeOffset.UtcNow);
            return true;
        }
    }

    private static StringContent BuildPayload(string prompt)
    {
        var payload = new
        {
            contents = new[]
            {
                new
                {
                    role = "user",
                    parts = new[] { new { text = prompt } }
                }
            }
        };
        return new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
    }

    private static string ExtractTextFromResponse(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("candidates", out var candidates) || candidates.GetArrayLength() == 0)
                return string.Empty;

            var first = candidates[0];
            if (!first.TryGetProperty("content", out var content))
                return string.Empty;
            if (!content.TryGetProperty("parts", out var parts))
                return string.Empty;

            var sb = new StringBuilder();
            foreach (var part in parts.EnumerateArray())
            {
                if (part.TryGetProperty("text", out var txt))
                    sb.Append(txt.GetString());
            }
            return sb.ToString();
        }
        catch
        {
            return string.Empty;
        }
    }
}

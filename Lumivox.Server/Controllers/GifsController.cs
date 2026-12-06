using System.Text.Json;
using Lumivox.Shared.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Lumivox.Server.Controllers;

[Authorize]
[ApiController]
[Route("api/gifs")]
public sealed class GifsController(IHttpClientFactory httpClientFactory, IConfiguration config) : ControllerBase
{
    [HttpGet("status")]
    public IActionResult Status()
    {
        var key = config["Gif:ApiKey"];
        return Ok(new { configured = !string.IsNullOrWhiteSpace(key) });
    }

    [HttpGet("search")]
    public async Task<ActionResult<IReadOnlyList<GifResultDto>>> Search([FromQuery] string q, CancellationToken ct)
    {
        var apiKey = config["Gif:ApiKey"];
        if (string.IsNullOrWhiteSpace(apiKey))
            return StatusCode(503, new { error = "GIF provider key is not configured." });

        var client = httpClientFactory.CreateClient();
        var url = $"https://tenor.googleapis.com/v2/search?q={Uri.EscapeDataString(q)}&key={Uri.EscapeDataString(apiKey)}&limit=12";
        using var resp = await client.GetAsync(url, ct);
        if (!resp.IsSuccessStatusCode)
            return StatusCode(503, new { error = "GIF provider unavailable." });

        var json = await resp.Content.ReadAsStringAsync(ct);
        using var doc = JsonDocument.Parse(json);
        var list = new List<GifResultDto>();
        if (doc.RootElement.TryGetProperty("results", out var results))
        {
            foreach (var item in results.EnumerateArray())
            {
                var id = item.TryGetProperty("id", out var idEl) ? idEl.GetString() ?? "" : "";
                var title = item.TryGetProperty("content_description", out var descEl) ? descEl.GetString() ?? "GIF" : "GIF";
                if (item.TryGetProperty("media_formats", out var formats) &&
                    formats.TryGetProperty("tinygif", out var tiny) &&
                    tiny.TryGetProperty("url", out var urlEl))
                {
                    var mediaUrl = urlEl.GetString() ?? "";
                    list.Add(new GifResultDto(id, title, mediaUrl, mediaUrl));
                }
            }
        }
        return Ok(list);
    }
}

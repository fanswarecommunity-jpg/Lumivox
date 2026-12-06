using Lumivox.Shared.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Lumivox.Server.Controllers;

[Authorize]
[ApiController]
[Route("api/voice")]
public sealed class VoiceController(IConfiguration config) : ControllerBase
{
    [HttpGet("ice-servers")]
    public ActionResult<IReadOnlyList<IceServerDto>> GetIceServers()
    {
        var list = new List<IceServerDto>();

        var stunRaw = config["WebRtc:StunUrls"] ?? "stun:stun.l.google.com:19302";
        foreach (var stun in stunRaw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            list.Add(new IceServerDto(stun));
        }

        var turnUrl = config["WebRtc:TurnUrl"];
        if (!string.IsNullOrWhiteSpace(turnUrl))
        {
            list.Add(new IceServerDto(
                turnUrl.Trim(),
                config["WebRtc:TurnUsername"],
                config["WebRtc:TurnCredential"]));
        }

        if (list.Count == 0)
            list.Add(new IceServerDto("stun:stun.l.google.com:19302"));

        return Ok(list);
    }
}

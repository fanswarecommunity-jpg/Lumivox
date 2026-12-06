using System.Security.Claims;
using Lumivox.Server.Data;
using Lumivox.Shared.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Lumivox.Server.Controllers;

[Authorize]
[ApiController]
[Route("api/attachments")]
public sealed class AttachmentsController(
    LumivoxDbContext db,
    IConfiguration config) : ControllerBase
{
    private Guid CurrentUserId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpPost]
    [RequestSizeLimit(10_485_760)]
    public async Task<ActionResult<AttachmentDto>> Upload(IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new { error = "Empty file." });

        long maxBytes = config.GetValue<long>("Storage:MaxUploadBytes", 10_485_760);
        if (file.Length > maxBytes)
            return BadRequest(new { error = $"File exceeds {maxBytes / (1024 * 1024)} MB limit." });

        var uploadsDir = Path.GetFullPath(config.GetValue<string>("Storage:UploadsPath") ?? "uploads");
        Directory.CreateDirectory(uploadsDir);

        var id = Guid.NewGuid();
        var ext = Path.GetExtension(file.FileName);
        var safeStoredName = $"{id}{ext}";
        var fullPath = Path.Combine(uploadsDir, safeStoredName);

        await using (var fs = System.IO.File.Create(fullPath))
        {
            await file.CopyToAsync(fs, ct);
        }

        var entity = new AttachmentEntity
        {
            Id = id,
            UploaderId = CurrentUserId,
            FileName = Path.GetFileName(file.FileName),
            ContentType = string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType,
            SizeBytes = file.Length,
            StoragePath = fullPath,
            CreatedAt = DateTimeOffset.UtcNow
        };

        db.Attachments.Add(entity);
        await db.SaveChangesAsync(ct);

        return Ok(new AttachmentDto(
            entity.Id,
            entity.FileName,
            entity.ContentType,
            entity.SizeBytes,
            $"/api/attachments/{entity.Id}",
            entity.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)));
    }

    [AllowAnonymous]
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Download(Guid id, CancellationToken ct)
    {
        var att = await db.Attachments.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id, ct);
        if (att is null || !System.IO.File.Exists(att.StoragePath))
            return NotFound();

        return PhysicalFile(att.StoragePath, att.ContentType, att.FileName);
    }
}

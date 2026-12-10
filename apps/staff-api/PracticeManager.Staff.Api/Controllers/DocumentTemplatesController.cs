using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PracticeManager.Staff.Application.Abstractions;

namespace PracticeManager.Staff.Api.Controllers;

/// <summary>Versioned DOCX catalog; student templates are stored but not rendered by Staff.</summary>
public sealed class DocumentTemplatesController : StaffControllerBase
{
    private readonly IDocumentTemplateService _service;

    public DocumentTemplatesController(IDocumentTemplateService service) => _service = service;

    /// <summary>Lists templates.</summary>
    [HttpGet("api/v1/document-templates")]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
        => Ok(await _service.ListAsync(GetPaging(), GetFilters(), cancellationToken));

    /// <summary>Uploads a DOCX template with metadata (admin only).</summary>
    [HttpPost("api/v1/document-templates")]
    [EnableRateLimiting("upload")]
    public async Task<IActionResult> Create(IFormFile file, [FromForm] string? metadata, CancellationToken cancellationToken)
    {
        if (file is null) throw Errors.BadRequest("Файл не загружен");
        var created = await _service.CreateAsync(await ReadAsync(file), file.FileName, ParseJson(metadata), cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    /// <summary>Gets template detail, placeholders and validation report.</summary>
    [HttpGet("api/v1/document-templates/{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
        => Ok(await _service.GetAsync(id, cancellationToken));

    /// <summary>Renames or deactivates a template.</summary>
    [HttpPatch("api/v1/document-templates/{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] JsonElement body, CancellationToken cancellationToken)
        => Ok(await _service.UpdateAsync(id, body, cancellationToken));

    /// <summary>Deletes an inactive unused template.</summary>
    [HttpDelete("api/v1/document-templates/{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await _service.DeleteAsync(id, cancellationToken);
        return NoContent();
    }

    /// <summary>Activates a template version for its scope.</summary>
    [HttpPost("api/v1/document-templates/{id:guid}/activate")]
    public async Task<IActionResult> Activate(Guid id, CancellationToken cancellationToken)
        => Ok(await _service.ActivateAsync(id, cancellationToken));

    /// <summary>Downloads the template file.</summary>
    [HttpGet("api/v1/document-templates/{id:guid}/download")]
    public async Task<IActionResult> Download(Guid id, CancellationToken cancellationToken)
        => Download(await _service.DownloadAsync(id, cancellationToken));

    /// <summary>Re-runs placeholder validation.</summary>
    [HttpPost("api/v1/document-templates/{id:guid}/validate")]
    public async Task<IActionResult> Validate(Guid id, CancellationToken cancellationToken)
        => Ok(await _service.ValidateAsync(id, cancellationToken));

    [HttpPost("api/v1/document-templates/{id:guid}/versions")]
    [EnableRateLimiting("upload")]
    public async Task<IActionResult> Version(Guid id, IFormFile file, CancellationToken ct)
    {
        var db = HttpContext.RequestServices.GetRequiredService<IAppDbContext>();
        var template = await db.DocumentTemplates.FindAsync([id], ct) ?? throw Errors.NotFound("Шаблон не найден");
        var metadata = JsonSerializer.SerializeToElement(new { template.Code, template.Name, template.DocumentTypeId, template.PracticeTypeId, template.ProfessionalModule }, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        return StatusCode(201, await _service.CreateAsync(await ReadAsync(file), file.FileName, metadata, ct));
    }

    [HttpPatch("api/v1/document-templates/{id:guid}/activation")]
    public async Task<IActionResult> Activation(Guid id, ActivationInput input, CancellationToken ct)
        => input.IsActive ? Ok(await _service.ActivateAsync(id, ct)) : Ok(await _service.UpdateAsync(id, JsonSerializer.SerializeToElement(new { isActive = false }), ct));
}

public sealed record ActivationInput(bool IsActive);

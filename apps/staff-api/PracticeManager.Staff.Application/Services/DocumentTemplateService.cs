using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PracticeManager.Staff.Application.Abstractions;
using PracticeManager.Staff.Application.Dtos;
using PracticeManager.Staff.Application.Json;
using PracticeManager.Staff.Application.Validation;
using PracticeManager.Staff.Domain.Entities;

namespace PracticeManager.Staff.Application.Services;

public sealed class DocumentTemplateService : IDocumentTemplateService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUser _user;
    private readonly IFileStorage _storage;
    private readonly IDocumentRenderer _renderer;
    private readonly TimeProvider _clock;

    public DocumentTemplateService(IAppDbContext db, ICurrentUser user, IFileStorage storage, IDocumentRenderer renderer, TimeProvider clock)
    {
        _db = db;
        _user = user;
        _storage = storage;
        _renderer = renderer;
        _clock = clock;
    }

    public async Task<PagedResult<object>> ListAsync(Paging paging, IReadOnlyDictionary<string, string?> filters, CancellationToken cancellationToken = default)
    {
        var query = _db.DocumentTemplates.AsNoTracking().AsQueryable();
        if (filters.TryGetValue("documentTypeId", out var documentType) && Guid.TryParse(documentType, out var dtid)) query = query.Where(t => t.DocumentTypeId == dtid);
        if (filters.TryGetValue("practiceTypeId", out var practiceType) && Guid.TryParse(practiceType, out var ptid)) query = query.Where(t => t.PracticeTypeId == ptid);
        if (filters.TryGetValue("professionalModule", out var module) && !string.IsNullOrWhiteSpace(module)) query = query.Where(t => t.ProfessionalModule == module);
        if (filters.TryGetValue("isActive", out var active) && bool.TryParse(active, out var flag)) query = query.Where(t => t.IsActive == flag);
        if (!string.IsNullOrWhiteSpace(paging.Search)) query = query.Where(t => t.Name.Contains(paging.Search) || t.Code.Contains(paging.Search));
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(t => t.Version).Skip(paging.Skip).Take(paging.Take).Cast<object>().ToListAsync(cancellationToken);
        return new PagedResult<object>(items, Math.Max(paging.Page, 1), paging.Take, total);
    }

    public async Task<object> GetAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var template = await _db.DocumentTemplates.FindAsync([id], cancellationToken) ?? throw Errors.NotFound("Шаблон не найден");
        var issues = await ValidateAsync(id, cancellationToken);
        return new { template, placeholders = ParsePlaceholders(template), validation = issues };
    }

    public async Task<object> CreateAsync(byte[] content, string fileName, JsonElement metadata, CancellationToken cancellationToken = default)
    {
        if (!_user.IsAdmin && _user.TeacherId is null) throw Errors.Forbidden("Недостаточно прав");
        UploadGuard.Validate(content, fileName, [".docx"], 5 * 1024 * 1024);
        var name = JsonMapper.String(metadata, "name", Path.GetFileNameWithoutExtension(fileName));
        var code = OptionalString(metadata, "code");
        if (string.IsNullOrWhiteSpace(code)) code = Slugify(name);
        var practiceTypeId = ParseGuid(metadata, "practiceTypeId");
        var documentTypeId = ParseGuid(metadata, "documentTypeId");
        var documentTypeName = OptionalString(metadata, "documentTypeName");
        var activate = metadata.ValueKind == JsonValueKind.Object
            && metadata.TryGetProperty("activate", out var activateValue)
            && activateValue.ValueKind == JsonValueKind.True;
        if (documentTypeId == null && !string.IsNullOrWhiteSpace(documentTypeName))
        {
            var type = await _db.DocumentTypes.FirstOrDefaultAsync(
                t => t.Name.ToLower() == documentTypeName.ToLower(), cancellationToken);
            if (type == null)
            {
                type = new DocumentType
                {
                    Id = Guid.NewGuid(),
                    Code = "custom-" + Guid.NewGuid().ToString("N")[..8],
                    Name = documentTypeName.Trim()
                };
                _db.DocumentTypes.Add(type);
            }
            documentTypeId = type.Id;
        }
        var module = OptionalString(metadata, "professionalModule");

        using var stream = new MemoryStream(content);
        using var archive = new System.IO.Compression.ZipArchive(stream, System.IO.Compression.ZipArchiveMode.Read);
        if (archive.GetEntry("[Content_Types].xml") is null) throw Errors.UnsupportedMedia("Файл не является DOCX: отсутствует [Content_Types].xml");

        var stored = await _storage.SaveAsync(content, "templates", fileName, "application/vnd.openxmlformats-officedocument.wordprocessingml.document", cancellationToken);
        var siblings = await _db.DocumentTemplates.Where(t => t.Code == code && t.PracticeTypeId == practiceTypeId && t.ProfessionalModule == module).ToListAsync(cancellationToken);
        var template = new DocumentTemplate
        {
            Id = Guid.NewGuid(), Code = code, Name = name, DocumentTypeId = documentTypeId, PracticeTypeId = practiceTypeId,
            ProfessionalModule = module, FileName = fileName, FilePath = stored.RelativePath, Sha256 = stored.Sha256,
            Version = siblings.Select(t => t.Version).DefaultIfEmpty(0).Max() + 1, IsActive = activate,
            CreatedAt = _clock.GetUtcNow()
        };
        var path = _storage.FullPath(stored.RelativePath);
        var issues = _renderer.ValidateTemplate(path, code);
        if (issues.Count > 0) throw Errors.Unprocessable("Шаблон прошел проверку с замечаниями: " + string.Join("; ", issues));
        if (activate)
            foreach (var sibling in siblings.Where(t => t.IsActive)) sibling.IsActive = false;
        template.PlaceholdersJson = JsonSerializer.Serialize(new { tokens = TokenDictionary.All, blocks = TokenDictionary.Blocks });
        _db.DocumentTemplates.Add(template);
        await _db.SaveChangesAsync(cancellationToken);
        return new { template, validation = issues };
    }

    public async Task<object> UpdateAsync(Guid id, JsonElement body, CancellationToken cancellationToken = default)
    {
        RequireAdmin();
        var template = await _db.DocumentTemplates.FindAsync([id], cancellationToken) ?? throw Errors.NotFound("Шаблон не найден");
        JsonMapper.Apply(body, template, "Id", "Code", "FilePath", "FileName", "Sha256", "Version", "CreatedAt", "PlaceholdersJson");
        var documentTypeName = OptionalString(body, "documentTypeName");
        if (!string.IsNullOrWhiteSpace(documentTypeName))
            template.DocumentTypeId = (await ResolveDocumentTypeAsync(documentTypeName, cancellationToken)).Id;
        await _db.SaveChangesAsync(cancellationToken);
        return template;
    }

    public async Task<object> ReplaceFileAsync(Guid id, byte[] content, string fileName, CancellationToken cancellationToken = default)
    {
        RequireAdmin();
        var template = await _db.DocumentTemplates.FindAsync([id], cancellationToken) ?? throw Errors.NotFound("Шаблон не найден");
        UploadGuard.Validate(content, fileName, [".docx"], 5 * 1024 * 1024);
        using (var stream = new MemoryStream(content))
        using (var archive = new System.IO.Compression.ZipArchive(stream, System.IO.Compression.ZipArchiveMode.Read))
        {
            if (archive.GetEntry("[Content_Types].xml") is null)
                throw Errors.UnsupportedMedia("Файл не является DOCX: отсутствует [Content_Types].xml");
        }
        var stored = await _storage.SaveAsync(content, "templates", fileName,
            "application/vnd.openxmlformats-officedocument.wordprocessingml.document", cancellationToken);
        var path = _storage.FullPath(stored.RelativePath);
        var issues = _renderer.ValidateTemplate(path, template.Code);
        if (issues.Count > 0)
            throw Errors.Unprocessable("Шаблон не прошёл проверку: " + string.Join("; ", issues));
        var previousPath = template.FilePath;
        template.FilePath = stored.RelativePath;
        template.FileName = fileName;
        template.Sha256 = stored.Sha256;
        template.Version += 1;
        template.PlaceholdersJson = JsonSerializer.Serialize(new { tokens = TokenDictionary.All, blocks = TokenDictionary.Blocks });
        await _db.SaveChangesAsync(cancellationToken);
        if (!string.IsNullOrWhiteSpace(previousPath) && previousPath != stored.RelativePath)
            await _storage.DeleteAsync(previousPath, cancellationToken);
        return template;
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        RequireAdmin();
        var template = await _db.DocumentTemplates.FindAsync([id], cancellationToken) ?? throw Errors.NotFound("Шаблон не найден");
        if (template.IsActive) throw Errors.Conflict("Сначала деактивируйте шаблон");
        if (await _db.Documents.AnyAsync(d => d.TemplateId == id, cancellationToken)) throw Errors.Conflict("Шаблон используется документами");
        _db.DocumentTemplates.Remove(template);
        await _db.SaveChangesAsync(cancellationToken);
        await _storage.DeleteAsync(template.FilePath!, cancellationToken);
    }

    public async Task<object> ActivateAsync(Guid id, CancellationToken cancellationToken = default)
    {
        RequireAdmin();
        var template = await _db.DocumentTemplates.FindAsync([id], cancellationToken) ?? throw Errors.NotFound("Шаблон не найден");
        var issues = _renderer.ValidateTemplate(_storage.FullPath(template.FilePath!), template.Code);
        if (issues.Count > 0) throw Errors.Unprocessable("Шаблон не прошёл валидацию: " + string.Join("; ", issues));
        var previous = await _db.DocumentTemplates.Where(t => t.Id != id && t.Code == template.Code
            && t.PracticeTypeId == template.PracticeTypeId && t.ProfessionalModule == template.ProfessionalModule && t.IsActive).ToListAsync(cancellationToken);
        foreach (var item in previous) item.IsActive = false;
        template.IsActive = true;
        await _db.SaveChangesAsync(cancellationToken);
        return template;
    }

    public async Task<StoredFile> DownloadAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var template = await _db.DocumentTemplates.FindAsync([id], cancellationToken) ?? throw Errors.NotFound("Шаблон не найден");
        var bytes = await _storage.ReadAsync(template.FilePath!, cancellationToken);
        return new StoredFile(template.FilePath!, template.FileName ?? "template.docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document", bytes.Length, template.Sha256 ?? string.Empty, bytes);
    }

    public async Task<object> ValidateAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var template = await _db.DocumentTemplates.FindAsync([id], cancellationToken) ?? throw Errors.NotFound("Шаблон не найден");
        var issues = _renderer.ValidateTemplate(_storage.FullPath(template.FilePath!), template.Code);
        return new { templateId = id, code = template.Code, valid = issues.Count == 0, issues, placeholders = ParsePlaceholders(template) };
    }

    private static object ParsePlaceholders(DocumentTemplate template)
    {
        if (template.PlaceholdersJson is null) return new { tokens = Array.Empty<string>(), blocks = Array.Empty<string>() };
        try
        {
            using var json = JsonDocument.Parse(template.PlaceholdersJson);
            return new
            {
                tokens = json.RootElement.TryGetProperty("tokens", out var tokens) && tokens.ValueKind == JsonValueKind.Array
                    ? tokens.EnumerateArray().Select(x => x.GetString() ?? string.Empty).ToArray() : Array.Empty<string>(),
                blocks = json.RootElement.TryGetProperty("blocks", out var blocks) && blocks.ValueKind == JsonValueKind.Array
                    ? blocks.EnumerateArray().Select(x => x.GetString() ?? string.Empty).ToArray() : Array.Empty<string>()
            };
        }
        catch (JsonException)
        {
            return new { tokens = Array.Empty<string>(), blocks = Array.Empty<string>() };
        }
    }

    private async Task<DocumentType> ResolveDocumentTypeAsync(string name, CancellationToken cancellationToken)
    {
        var normalized = name.Trim();
        var type = await _db.DocumentTypes.FirstOrDefaultAsync(
            t => t.Name.ToLower() == normalized.ToLower(), cancellationToken);
        if (type != null) return type;
        type = new DocumentType
        {
            Id = Guid.NewGuid(),
            Code = "custom-" + Guid.NewGuid().ToString("N")[..8],
            Name = normalized
        };
        _db.DocumentTypes.Add(type);
        return type;
    }

    private static string Slugify(string value)
    {
        var normalized = value.Trim().ToLowerInvariant().Replace(' ', '-');
        var result = new string(normalized.Where(c => char.IsLetterOrDigit(c) || c is '-' or '_').ToArray());
        return string.IsNullOrWhiteSpace(result)
            ? "custom-" + Guid.NewGuid().ToString("N")[..8]
            : result;
    }

    private static Guid? ParseGuid(JsonElement body, string name)
        => body.ValueKind == JsonValueKind.Object && body.TryGetProperty(name, out var value)
           && Guid.TryParse(value.GetString(), out var id) && id != Guid.Empty ? id : null;

    private static string? OptionalString(JsonElement body, string name)
        => body.ValueKind == JsonValueKind.Object && body.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() : null;

    private void RequireAdmin()
    {
        if (!_user.IsAdmin) throw Errors.Forbidden("Операция доступна только учебной части");
    }
}

using System.Text.Json;
using PracticeManager.Staff.Application.Dtos;

namespace PracticeManager.Staff.Application.Abstractions;

public sealed record LoginResult(string AccessToken, string TokenType, DateTimeOffset ExpiresAt, object User);

public interface IAuthService
{
    Task<LoginResult> LoginAsync(string email, string password, CancellationToken cancellationToken = default);
    Task<object> GetMeAsync(CancellationToken cancellationToken = default);
    Task ChangePasswordAsync(string currentPassword, string newPassword, CancellationToken cancellationToken = default);
}

public interface IReferenceService
{
    Task<PagedResult<object>> ListAsync(string entity, Paging paging, IReadOnlyDictionary<string, string?> filters, CancellationToken cancellationToken = default);
    Task<object> GetAsync(string entity, Guid id, CancellationToken cancellationToken = default);
    Task<object> CreateAsync(string entity, JsonElement body, CancellationToken cancellationToken = default);
    Task<object> UpdateAsync(string entity, Guid id, JsonElement body, CancellationToken cancellationToken = default);
    Task DeleteAsync(string entity, Guid id, CancellationToken cancellationToken = default);
    Task<object> GetCollegeSettingsAsync(CancellationToken cancellationToken = default);
    Task<object> UpdateCollegeSettingsAsync(JsonElement body, CancellationToken cancellationToken = default);
    Task<object> GetContextAsync(string entity, Guid id, CancellationToken cancellationToken = default);
    Task<object> GetGroupStudentsAsync(Guid groupId, CancellationToken cancellationToken = default);
    Task<object> AddGroupStudentsAsync(Guid groupId, IReadOnlyList<Guid> studentIds, CancellationToken cancellationToken = default);
    Task RemoveGroupStudentAsync(Guid groupId, Guid studentId, CancellationToken cancellationToken = default);
}

public interface ICurriculumService
{
    Task<PagedResult<object>> ListAsync(Paging paging, IReadOnlyDictionary<string, string?> filters, CancellationToken cancellationToken = default);
    Task<object> GetAsync(Guid id, CancellationToken cancellationToken = default);
    Task<object> CreateAsync(JsonElement body, CancellationToken cancellationToken = default);
    Task<object> UpdateAsync(Guid id, JsonElement body, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
    Task<PagedResult<object>> ListRowsAsync(Guid planId, Paging paging, CancellationToken cancellationToken = default);
    Task<object> AddRowAsync(Guid planId, JsonElement body, CancellationToken cancellationToken = default);
    Task<object> UpdateRowAsync(Guid planId, Guid rowId, JsonElement body, CancellationToken cancellationToken = default);
    Task DeleteRowAsync(Guid planId, Guid rowId, CancellationToken cancellationToken = default);
    Task<byte[]> GetImportTemplateAsync(CancellationToken cancellationToken = default);
    Task<CurriculumImportPreview> PreviewAsync(Stream file, Guid? planId, string? fileName, Guid? specialtyId, int? admissionYear, string? academicYear, CancellationToken cancellationToken = default);
    Task<object> ConfirmAsync(Guid planId, IReadOnlyList<CurriculumImportRow> rows, CancellationToken cancellationToken = default);
}

public interface IPracticeService
{
    Task<PagedResult<object>> ListAsync(Paging paging, IReadOnlyDictionary<string, string?> filters, CancellationToken cancellationToken = default);
    Task<object> GetAsync(Guid id, CancellationToken cancellationToken = default);
    Task<object> CreateAsync(JsonElement body, CancellationToken cancellationToken = default);
    Task<object> UpdateAsync(Guid id, JsonElement body, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
    Task<object> ChangeStatusAsync(Guid id, string status, CancellationToken cancellationToken = default);
    Task<PagedResult<object>> ListParticipantsAsync(Guid practiceId, Paging paging, CancellationToken cancellationToken = default);
    Task<object> AddParticipantsAsync(Guid practiceId, IReadOnlyList<Guid> studentIds, Guid? organizationId, CancellationToken cancellationToken = default);
    Task DeleteParticipantAsync(Guid practiceId, Guid participantId, CancellationToken cancellationToken = default);
    Task<object> GetParticipantAsync(Guid id, CancellationToken cancellationToken = default);
    Task<object> GetParticipantTasksAsync(Guid id, CancellationToken cancellationToken = default);
    Task<object> GetParticipantDiaryAsync(Guid id, CancellationToken cancellationToken = default);
    Task<object> UpdateParticipantAsync(Guid id, JsonElement body, CancellationToken cancellationToken = default);
    Task<object> GetStagesAsync(Guid practiceId, CancellationToken cancellationToken = default);
    Task<object> AddStageAsync(Guid practiceId, JsonElement body, CancellationToken cancellationToken = default);
    Task<object> UpdateStageAsync(Guid practiceId, Guid stageId, JsonElement body, CancellationToken cancellationToken = default);
    Task DeleteStageAsync(Guid practiceId, Guid stageId, CancellationToken cancellationToken = default);
    Task<object> GetPracticeGroupsAsync(Guid practiceId, CancellationToken cancellationToken = default);
    Task<object> AddPracticeGroupsAsync(Guid practiceId, IReadOnlyList<Guid> groupIds, CancellationToken cancellationToken = default);
    Task RemovePracticeGroupAsync(Guid practiceId, Guid groupId, CancellationToken cancellationToken = default);
    Task<object> GetStageGroupsAsync(Guid stageId, CancellationToken cancellationToken = default);
    Task<object> AddStageGroupsAsync(Guid stageId, IReadOnlyList<Guid> groupIds, CancellationToken cancellationToken = default);
    Task RemoveStageGroupAsync(Guid stageId, Guid groupId, CancellationToken cancellationToken = default);
    Task<object> GetStageParticipantsAsync(Guid stageId, CancellationToken cancellationToken = default);
    Task<object> AddStageParticipantsAsync(Guid stageId, IReadOnlyList<Guid> participantIds, IReadOnlyList<Guid> studentIds, CancellationToken cancellationToken = default);
    Task RemoveStageParticipantAsync(Guid stageId, Guid participantId, CancellationToken cancellationToken = default);
    Task<object> SetParticipantStageAsync(Guid participantId, Guid stageId, string status, CancellationToken cancellationToken = default);
    Task<object> GetReadinessAsync(Guid practiceId, CancellationToken cancellationToken = default);
    Task<PagedResult<object>> ListContractsAsync(Guid practiceId, Paging paging, CancellationToken cancellationToken = default);
    Task<object> LinkContractAsync(Guid practiceId, Guid contractId, CancellationToken cancellationToken = default);
    Task UnlinkContractAsync(Guid practiceId, Guid contractId, CancellationToken cancellationToken = default);
}

public interface IOrganizationService
{
    Task<PagedResult<object>> ListAsync(Paging paging, IReadOnlyDictionary<string, string?> filters, CancellationToken cancellationToken = default);
    Task<object> GetAsync(Guid id, CancellationToken cancellationToken = default);
    Task<object> CreateAsync(JsonElement body, CancellationToken cancellationToken = default);
    Task<object> UpdateAsync(Guid id, JsonElement body, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
    Task<PagedResult<object>> WithoutActiveContractAsync(Paging paging, CancellationToken cancellationToken = default);
}

public interface IContractService
{
    Task<PagedResult<object>> ListAsync(Paging paging, IReadOnlyDictionary<string, string?> filters, CancellationToken cancellationToken = default);
    Task<object> GetAsync(Guid id, CancellationToken cancellationToken = default);
    Task<object> CreateAsync(JsonElement body, CancellationToken cancellationToken = default);
    Task<object> UpdateAsync(Guid id, JsonElement body, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
    Task<object> ChangeStatusAsync(Guid id, string status, CancellationToken cancellationToken = default);
    Task<object> GenerateAsync(Guid id, CancellationToken cancellationToken = default);
    Task<object> GenerateDirectionAsync(Guid participantId, JsonElement? body, CancellationToken cancellationToken = default);
    Task<PagedResult<object>> ListFilesAsync(Guid id, Paging paging, CancellationToken cancellationToken = default);
    Task<StoredFile> DownloadFileAsync(Guid id, Guid fileId, CancellationToken cancellationToken = default);
    Task<object> UploadFileAsync(Guid id, byte[] content, string fileName, string contentType, CancellationToken cancellationToken = default);
    Task DeleteFileAsync(Guid id, Guid fileId, CancellationToken cancellationToken = default);
    Task<object> GetPreviewValuesAsync(Guid id, CancellationToken cancellationToken = default);
    Task<object> LinkPracticesAsync(Guid id, IReadOnlyList<Guid> practiceIds, CancellationToken cancellationToken = default);
    Task UnlinkPracticeAsync(Guid id, Guid practiceId, CancellationToken cancellationToken = default);
    Task<object> SetParticipantsAsync(Guid id, IReadOnlyList<Guid> participantIds, CancellationToken cancellationToken = default);
}

public interface IDocumentTemplateService
{
    Task<PagedResult<object>> ListAsync(Paging paging, IReadOnlyDictionary<string, string?> filters, CancellationToken cancellationToken = default);
    Task<object> GetAsync(Guid id, CancellationToken cancellationToken = default);
    Task<object> CreateAsync(byte[] content, string fileName, JsonElement metadata, CancellationToken cancellationToken = default);
    Task<object> UpdateAsync(Guid id, JsonElement body, CancellationToken cancellationToken = default);
    Task<object> ReplaceFileAsync(Guid id, byte[] content, string fileName, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
    Task<object> ActivateAsync(Guid id, CancellationToken cancellationToken = default);
    Task<StoredFile> DownloadAsync(Guid id, CancellationToken cancellationToken = default);
    Task<object> ValidateAsync(Guid id, CancellationToken cancellationToken = default);
}

public interface IDocumentService
{
    Task<PagedResult<object>> ListAsync(Paging paging, IReadOnlyDictionary<string, string?> filters, CancellationToken cancellationToken = default);
    Task<object> GetAsync(Guid id, CancellationToken cancellationToken = default);
    Task<PagedResult<object>> ListVersionsAsync(Guid id, Paging paging, CancellationToken cancellationToken = default);
    Task<StoredFile> DownloadVersionAsync(Guid id, Guid versionId, CancellationToken cancellationToken = default);
    Task<object> UploadVersionAsync(Guid id, byte[] content, string fileName, string contentType, CancellationToken cancellationToken = default);
    Task<object> ReviewAsync(Guid id, string decision, string? comment, CancellationToken cancellationToken = default, int? expectedVersionNumber = null);
    Task<PagedResult<object>> ListReviewsAsync(Guid id, Paging paging, CancellationToken cancellationToken = default);
    Task<object> GetCompletenessAsync(Guid? practiceId, CancellationToken cancellationToken = default);
    Task<PagedResult<object>> GetMissingAsync(Paging paging, CancellationToken cancellationToken = default);
}

public interface ITaskService
{
    Task<PagedResult<object>> ListAsync(Paging paging, IReadOnlyDictionary<string, string?> filters, CancellationToken cancellationToken = default);
    Task<object> GetAsync(Guid id, CancellationToken cancellationToken = default);
    Task<object> CreateAsync(JsonElement body, CancellationToken cancellationToken = default);
    Task<object> CreateGroupAsync(JsonElement body, CancellationToken cancellationToken = default);
    Task<object> UpdateAsync(Guid id, JsonElement body, CancellationToken cancellationToken = default);
    Task<object> ReviewAsync(Guid id, string decision, string? comment, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}

public interface IAssessmentService
{
    Task<PagedResult<object>> ListAsync(Paging paging, IReadOnlyDictionary<string, string?> filters, CancellationToken cancellationToken = default);
    Task<object?> GetAsync(Guid participantId, CancellationToken cancellationToken = default);
    Task<object> UpsertAsync(Guid participantId, JsonElement body, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid participantId, CancellationToken cancellationToken = default);
}

public interface IDashboardService
{
    Task<object> SummaryAsync(CancellationToken cancellationToken = default);
    Task<object> CurrentPracticesAsync(CancellationToken cancellationToken = default);
    Task<object> TeacherAsync(CancellationToken cancellationToken = default);
    Task<object> UpcomingDeadlinesAsync(CancellationToken cancellationToken = default);
}

public interface IReportService
{
    Task<object> GetAsync(string report, IReadOnlyDictionary<string, string?> filters, CancellationToken cancellationToken = default);
    Task<(byte[] Content, string FileName)> ExportAsync(string report, IReadOnlyDictionary<string, string?> filters, CancellationToken cancellationToken = default);
}

public interface IAuditService
{
    Task<PagedResult<object>> ListAsync(Paging paging, IReadOnlyDictionary<string, string?> filters, CancellationToken cancellationToken = default);
}
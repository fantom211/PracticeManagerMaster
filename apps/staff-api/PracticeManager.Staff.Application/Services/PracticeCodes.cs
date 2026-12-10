using System.Text.RegularExpressions;
using PracticeManager.Staff.Application.Abstractions;
using PracticeManager.Staff.Domain.Entities;

namespace PracticeManager.Staff.Application.Services;

/// <summary>Builds stable display codes for practices and their period stages.</summary>
public static partial class PracticeCodes
{
    public static string Prefix(PracticeType? type)
    {
        if (!string.IsNullOrWhiteSpace(type?.Code)) return type.Code.Trim().ToUpperInvariant();
        var name = type?.Name ?? string.Empty;
        if (name.Contains("преддиплом", StringComparison.OrdinalIgnoreCase)) return "ПД";
        if (name.Contains("производ", StringComparison.OrdinalIgnoreCase)) return "ПП";
        if (name.Contains("учеб", StringComparison.OrdinalIgnoreCase)) return "УП";
        return "ПП";
    }

    public static string ModuleNumber(ProfessionalModule? module, string? fallback)
    {
        var source = !string.IsNullOrWhiteSpace(module?.Code) ? module.Code
            : !string.IsNullOrWhiteSpace(module?.Name) ? module.Name
            : fallback;
        var match = Digits().Match(source ?? string.Empty);
        if (!match.Success) throw Errors.Unprocessable("Не удалось определить номер профессионального модуля");
        return int.Parse(match.Value).ToString("00");
    }

    public static string Practice(PracticeType? type, ProfessionalModule? module, string? fallbackModule)
        => Prefix(type) + ModuleNumber(module, fallbackModule);

    public static string Stage(string practiceCode, int order)
        => $"{practiceCode}.{order:00}";

    [GeneratedRegex(@"\d+")]
    private static partial Regex Digits();
}

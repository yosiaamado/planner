using System.ComponentModel.DataAnnotations;
using FluentValidation;
using Planner.Application.Common;

namespace Planner.Application.JoinPlans;

public sealed record JoinPlanInviteDto(string Kode, string Path, DateTimeOffset Kedaluwarsa, DateTimeOffset Dibuat);

public sealed record JoinPlanInviteEnvelope(JoinPlanInviteDto? Undangan);

public sealed record GabungPreviewDto(string Nama, string? Emoji, string? Warna, string Pengundang, bool SudahBergabung, Guid? JoinPlanId);

public sealed record JoinResultDto(Guid JoinPlanId);

public sealed record AddJoinPlanEmailRequest(string? Email);

public sealed record JoinPlanEmailDto(Guid Id, string Email, string Status, DateTimeOffset Ditambahkan);

public sealed record JoinPlanEmailsDto(IReadOnlyList<JoinPlanEmailDto> Emails, int Maks);

public static class JoinPlanEmailStatus
{
    public const string Menunggu = "menunggu";
    public const string Bergabung = "bergabung";
}

public sealed class AddJoinPlanEmailRequestValidator : AbstractValidator<AddJoinPlanEmailRequest>
{
    private const string Invalid = "Email tidak valid.";
    private const int MaxLength = 254;
    private const int MaxLocalPartLength = 64;
    private static readonly EmailAddressAttribute Format = new();

    public AddJoinPlanEmailRequestValidator()
    {
        RuleFor(x => x.Email).Must(e => IsValid(e?.Trim())).WithMessage(Invalid);
    }

    private static bool IsValid(string? email)
    {
        if (string.IsNullOrEmpty(email) || email.Length > MaxLength || TextSafety.ContainsHidden(email))
        {
            return false;
        }

        var at = email.IndexOf('@');
        if (at <= 0 || at > MaxLocalPartLength || at != email.LastIndexOf('@') || email.Any(char.IsWhiteSpace))
        {
            return false;
        }

        var domain = email[(at + 1)..];
        return domain.Contains('.') && !domain.StartsWith('.') && !domain.EndsWith('.') && Format.IsValid(email);
    }
}

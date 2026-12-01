using System.ComponentModel.DataAnnotations;
using FluentValidation;

namespace Planner.Application.Auth;

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Email wajib diisi.")
            .Must(e => e!.Trim().Length is >= 3 and <= 254).WithMessage("Email harus 3 sampai 254 karakter.");
        RuleFor(x => x.Password).Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Password wajib diisi.")
            .MaximumLength(128).WithMessage("Password maksimal 128 karakter.");
    }
}

public sealed class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    private static readonly EmailAddressAttribute EmailFormat = new();
    private const int MaxLocalPartLength = 64;

    private static bool IsWellFormed(string email)
    {
        var at = email.IndexOf('@');
        if (at <= 0 || at != email.LastIndexOf('@') || email.Any(char.IsWhiteSpace))
        {
            return false;
        }

        var domain = email[(at + 1)..];
        return domain.Contains('.') && !domain.StartsWith('.') && !domain.EndsWith('.') && EmailFormat.IsValid(email);
    }

    public RegisterRequestValidator()
    {
        RuleFor(x => x.Email).Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Email wajib diisi.")
            .Must(e => e!.Trim().Length is >= 3 and <= 254).WithMessage("Email harus 3 sampai 254 karakter.")
            .Must(e => IsWellFormed(e!.Trim())).WithMessage("Format email tidak valid.")
            .Must(e => e!.Trim().IndexOf('@') <= MaxLocalPartLength).WithMessage("Bagian email sebelum @ maksimal 64 karakter.");
        RuleFor(x => x.Password).Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Password wajib diisi.")
            .MinimumLength(10).WithMessage("Password minimal 10 karakter.")
            .MaximumLength(128).WithMessage("Password maksimal 128 karakter.");
        RuleFor(x => x.Name)
            .Must(n => n is null || n.Trim().Length <= 100).WithMessage("Nama maksimal 100 karakter.");
    }
}

public sealed class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator()
    {
        RuleFor(x => x.CurrentPassword).Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Password saat ini wajib diisi.")
            .MaximumLength(128).WithMessage("Password maksimal 128 karakter.");
        RuleFor(x => x.NewPassword).Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Password baru wajib diisi.")
            .MinimumLength(10).WithMessage("Password baru minimal 10 karakter.")
            .MaximumLength(128).WithMessage("Password baru maksimal 128 karakter.")
            .Must((x, p) => p != x.CurrentPassword).WithMessage("Password baru harus berbeda dari password saat ini.");
    }
}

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

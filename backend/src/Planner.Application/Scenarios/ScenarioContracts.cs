using System.Text.Json;
using FluentValidation;
using Planner.Application.Abstractions;
using Planner.Application.Simulation;

namespace Planner.Application.Scenarios;

public sealed record UpsertScenarioRequest(string? Nama, ScenarioInputDto? Input);

public sealed record ScenarioDto(
    Guid Id,
    string Nama,
    JsonElement Input,
    JsonElement HasilRingkas,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed class UpsertScenarioRequestValidator : AbstractValidator<UpsertScenarioRequest>
{
    public UpsertScenarioRequestValidator(IAppClock clock)
    {
        RuleFor(x => x.Nama).Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Nama skenario wajib diisi.")
            .MaximumLength(80).WithMessage("Nama skenario maksimal 80 karakter.");
        RuleFor(x => x.Input).NotNull().WithMessage("Input skenario wajib diisi.");
        RuleFor(x => x.Input!).SetValidator(new ScenarioInputDtoValidator(clock)).When(x => x.Input is not null);
    }
}

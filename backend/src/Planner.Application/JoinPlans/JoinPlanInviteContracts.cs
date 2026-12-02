namespace Planner.Application.JoinPlans;

public sealed record JoinPlanInviteDto(string Kode, string Path, DateTimeOffset Kedaluwarsa, DateTimeOffset Dibuat);

public sealed record JoinPlanInviteEnvelope(JoinPlanInviteDto? Undangan);

public sealed record GabungPreviewDto(string Nama, string? Emoji, string? Warna, string Pengundang, bool SudahBergabung, Guid? JoinPlanId);

public sealed record JoinResultDto(Guid JoinPlanId);

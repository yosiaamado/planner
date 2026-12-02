using Planner.Domain.Common;

namespace Planner.Domain.Entities;

public sealed class JoinPlanEntry : IUserOwned
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid UserId { get; set; }

    public Guid JoinPlanId { get; set; }

    public Guid MemberId { get; set; }

    public DateOnly Tanggal { get; set; }

    public YearMonth BulanAnggaran { get; set; }

    public SavingsTipe Tipe { get; set; }

    public long Nominal { get; set; }

    public string? Keterangan { get; set; }

    public bool Sistem { get; set; }

    public Guid? IdempotencyKey { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

using Planner.Domain.Common;

namespace Planner.Domain.Entities;

public sealed class BalanceAdjustment : IUserOwned
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid UserId { get; set; }

    public DateOnly Tanggal { get; set; }

    public long SaldoNyata { get; set; }

    public long SaldoTercatat { get; set; }

    public long Selisih { get; set; }

    public YearMonth BulanAnggaran { get; set; }

    public string? Catatan { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

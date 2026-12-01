using Planner.Domain.Common;

namespace Planner.Domain.Entities;

public sealed class Transaction : IUserOwned
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid UserId { get; set; }

    public DateOnly Tanggal { get; set; }

    public YearMonth BulanAnggaran { get; set; }

    public Guid PlatformId { get; set; }

    public long Nominal { get; set; }

    public string? Keterangan { get; set; }

    public Guid? DailyCategoryId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

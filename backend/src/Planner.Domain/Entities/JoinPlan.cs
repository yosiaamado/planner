namespace Planner.Domain.Entities;

public sealed class JoinPlan
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid OwnerUserId { get; set; }

    public string Nama { get; set; } = "";

    public long Target { get; set; }

    public DateOnly? TargetTanggal { get; set; }

    public string? Emoji { get; set; }

    public string? Warna { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public DateTimeOffset? DeletedAt { get; set; }
}

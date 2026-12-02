namespace Planner.Domain.Entities;

public sealed class JoinPlanInvite
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid JoinPlanId { get; set; }

    public string Kode { get; set; } = "";

    public Guid CreatedByUserId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public DateTimeOffset? RevokedAt { get; set; }
}

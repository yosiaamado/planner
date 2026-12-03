namespace Planner.Domain.Entities;

public sealed class JoinPlanInvitedEmail
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid JoinPlanId { get; set; }

    public string Email { get; set; } = "";

    public DateTimeOffset CreatedAt { get; set; }
}

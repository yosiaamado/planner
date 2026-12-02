using Planner.Domain.Common;

namespace Planner.Domain.Entities;

public sealed class PlanCheck : IUserOwned
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid UserId { get; set; }

    public Guid? PlatformId { get; set; }

    public YearMonth Bulan { get; set; }

    public Guid? TransactionId { get; set; }

    public Guid? SavingsEntryId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

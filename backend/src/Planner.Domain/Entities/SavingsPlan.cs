using Planner.Domain.Common;

namespace Planner.Domain.Entities;

public sealed class SavingsPlan : IUserOwned
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid UserId { get; set; }

    public YearMonth Bulan { get; set; }

    public long Nominal { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

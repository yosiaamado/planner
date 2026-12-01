using Planner.Domain.Common;

namespace Planner.Domain.Entities;

public sealed class DailyCategoryBudget : IUserOwned
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid UserId { get; set; }

    public Guid CategoryId { get; set; }

    public YearMonth Bulan { get; set; }

    public long Nominal { get; set; }
}

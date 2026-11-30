using Planner.Domain.Common;

namespace Planner.Domain.Entities;

public sealed class PlanItem : IUserOwned
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid UserId { get; set; }

    public Guid PlatformId { get; set; }

    public YearMonth Bulan { get; set; }

    public long Nominal { get; set; }

    public string? Catatan { get; set; }

    public Guid? LoanId { get; set; }
}

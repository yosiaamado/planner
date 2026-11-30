namespace Planner.Application.Loans;

// Called after a transaction or bill-adjustment mutation has been saved, inside the still-open DB transaction.
public interface ILoanAutoStatus
{
    Task ReevaluateForPlatformAsync(Guid platformId, CancellationToken ct);
}

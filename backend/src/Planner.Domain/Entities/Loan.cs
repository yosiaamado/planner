using Planner.Domain.Common;

namespace Planner.Domain.Entities;

public sealed record LoanRepayment(YearMonth Bulan, long Nominal);

public sealed class Loan : IUserOwned
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid UserId { get; set; }

    public string? SeedKey { get; set; }

    public string Nama { get; set; } = "";

    public LoanTipe Tipe { get; set; }

    public LoanStatus Status { get; set; }

    public long? Pokok { get; set; }

    public long Cair { get; set; }

    public YearMonth BulanCair { get; set; }

    public long? Cicilan { get; set; }

    public int? TenorBulan { get; set; }

    public YearMonth? BulanCicilanPertama { get; set; }

    public long? TotalKembali { get; set; }

    public List<LoanRepayment>? JadwalKembali { get; set; }

    public Guid PlatformCairId { get; set; }

    public Guid PlatformCicilanId { get; set; }

    public string? Catatan { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

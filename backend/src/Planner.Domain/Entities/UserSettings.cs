using Planner.Domain.Common;

namespace Planner.Domain.Entities;

public sealed class UserSettings : IUserOwned
{
    public const long DefaultTargetTabungan = 3_000_000;
    public const long DefaultBufferMinimum = 500_000;
    public const int DefaultTanggalBatasGaji = 25;
    public const string DefaultTimezone = "Asia/Jakarta";
    public const string DefaultMataUang = "IDR";

    public Guid UserId { get; set; }

    public long SaldoAwal { get; set; }

    public long SaldoAwalTabungan { get; set; }

    public DateOnly TanggalSaldoAwal { get; set; }

    public YearMonth BulanMulaiRencana { get; set; }

    public long GajiDefault { get; set; }

    public int TanggalBatasGaji { get; set; } = DefaultTanggalBatasGaji;

    public long TargetTabunganPerBulan { get; set; } = DefaultTargetTabungan;

    public long BufferMinimum { get; set; } = DefaultBufferMinimum;

    public string Timezone { get; set; } = DefaultTimezone;

    public string MataUang { get; set; } = DefaultMataUang;

    public Guid? DailyExpensePlatformId { get; set; }

    public Guid? DailyIncomePlatformId { get; set; }
}

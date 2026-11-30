using System.Text.Json;
using Planner.Domain.Calculation;
using Planner.Domain.Common;
using Planner.Domain.Loans;
using Planner.TestSupport;

namespace Planner.Domain.Tests;

internal sealed class SeedFixture
{
    public static readonly YearMonth Dec2026 = new(2026, 12);

    private static readonly Lazy<SeedFixture> Instance = new(() => Load(ExampleData.SeedPath));

    private readonly List<MonthAmount> _manualPlans = [];

    private SeedFixture()
    {
    }

    public static SeedFixture Default => Instance.Value;

    public long SaldoAwal { get; private set; }

    public long Buffer { get; private set; }

    public long Target { get; private set; }

    public long GajiDefault { get; private set; }

    public YearMonth StartMonth { get; private set; }

    public List<PlatformRef> Platforms { get; } = [];

    public Dictionary<string, Guid> Ids { get; } = [];

    public Guid Loan1Id { get; } = Guid.CreateVersion7();

    public Guid Loan2Id { get; } = Guid.CreateVersion7();

    public LoanSpec Loan1 { get; private set; } = null!;

    public LoanSpec Loan2 { get; private set; } = null!;

    public IReadOnlyList<MonthAmount> Loan1Items { get; private set; } = [];

    public IReadOnlyList<MonthAmount> Loan2Items { get; private set; } = [];

    public IReadOnlyList<MonthAmount> ManualPlans => _manualPlans;

    public Dictionary<Guid, LoanSpec> LoansById => new() { [Loan1Id] = Loan1, [Loan2Id] = Loan2 };

    public Dictionary<Guid, IReadOnlyList<MonthAmount>> LoanItemsById =>
        new() { [Loan1Id] = Loan1Items, [Loan2Id] = Loan2Items };

    public CashflowInput Input(
        CashflowMode mode = CashflowMode.Rencana,
        bool loan1Active = true,
        bool loan2Active = false,
        YearMonth? current = null,
        IEnumerable<MonthAmount>? actuals = null,
        IEnumerable<(Guid PlatformId, YearMonth Month)>? paid = null)
    {
        var plans = new List<MonthAmount>(_manualPlans);
        if (loan1Active)
        {
            plans.AddRange(Loan1Items);
        }

        if (loan2Active)
        {
            plans.AddRange(Loan2Items);
        }

        return new CashflowInput(
            StartMonth,
            current ?? Dec2026,
            null,
            SaldoAwal,
            Buffer,
            Target,
            mode,
            Platforms,
            plans,
            actuals?.ToList() ?? [],
            (paid ?? []).ToHashSet());
    }

    public Guid Id(string platformName) => Ids[platformName];

    public static SeedFixture Load(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var root = doc.RootElement;
        var fixture = new SeedFixture();

        var settings = root.GetProperty("settings");
        fixture.SaldoAwal = settings.GetProperty("saldo_awal").GetInt64();
        fixture.Buffer = settings.GetProperty("buffer_minimum").GetInt64();
        fixture.Target = settings.GetProperty("target_tabungan_per_bulan").GetInt64();
        fixture.GajiDefault = settings.GetProperty("gaji_default").GetInt64();
        fixture.StartMonth = YearMonth.Parse(settings.GetProperty("bulan_mulai_rencana").GetString()!);

        foreach (var p in root.GetProperty("platforms").EnumerateArray())
        {
            var name = p.GetProperty("name").GetString()!;
            var jenis = p.GetProperty("jenis").GetString() switch
            {
                "pemasukan" => Jenis.Pemasukan,
                "pemasukan_tambahan" => Jenis.PemasukanTambahan,
                "pengeluaran_rutin" => Jenis.PengeluaranRutin,
                "cicilan_utang" => Jenis.CicilanUtang,
                var other => throw new InvalidOperationException($"Jenis tidak dikenal: {other}"),
            };
            var platform = new PlatformRef(Guid.CreateVersion7(), name, jenis);
            fixture.Platforms.Add(platform);
            fixture.Ids[name] = platform.Id;
        }

        foreach (var platform in root.GetProperty("plans").EnumerateObject())
        {
            foreach (var cell in platform.Value.EnumerateObject())
            {
                fixture._manualPlans.Add(new MonthAmount(fixture.Ids[platform.Name], YearMonth.Parse(cell.Name), cell.Value.GetInt64()));
            }
        }

        foreach (var loan in root.GetProperty("loans").EnumerateArray())
        {
            var cairId = fixture.Ids[loan.GetProperty("platform_cair").GetString()!];
            var cicilanId = fixture.Ids[loan.GetProperty("platform_cicilan").GetString()!];
            var cair = loan.GetProperty("cair").GetInt64();
            var bulanCair = YearMonth.Parse(loan.GetProperty("bulan_cair").GetString()!);
            if (loan.GetProperty("id").GetString() == "loan-1")
            {
                fixture.Loan1 = new LoanSpec(
                    LoanTipe.Institusi, cair, bulanCair, loan.GetProperty("cicilan").GetInt64(),
                    loan.GetProperty("tenor_bulan").GetInt32(),
                    YearMonth.Parse(loan.GetProperty("bulan_cicilan_pertama").GetString()!),
                    null, cairId, cicilanId, loan.GetProperty("pokok").GetInt64(), null, loan.GetProperty("nama").GetString());
                fixture.Loan1Items = LoanPlanGenerator.Generate(fixture.Loan1);
            }
            else
            {
                var kembali = loan.GetProperty("total_kembali").GetInt64();
                fixture.Loan2 = new LoanSpec(
                    LoanTipe.Pribadi, cair, bulanCair, null, null, null,
                    [(YearMonth.Parse(loan.GetProperty("bulan_kembali").GetString()!), kembali)],
                    cairId, cicilanId, null, kembali, loan.GetProperty("nama").GetString());
                fixture.Loan2Items = LoanPlanGenerator.Generate(fixture.Loan2);
            }
        }

        return fixture;
    }
}

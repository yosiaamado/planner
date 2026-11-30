using System.Text.Json;

namespace Planner.TestSupport;

public sealed record ExpectedRow(
    string Bulan,
    long Masuk,
    long Keluar,
    long Sisa,
    long Saldo,
    long Aman,
    long Expected,
    long SesuaiTarget,
    long SisaCicilanKeDepan,
    string Status,
    long PemasukanTambahan,
    long CicilanUtang);

public sealed record ScenarioCase(
    long Pokok, long Cair, long Cicilan, bool IncludeLoan2, string LowestMonth, long LowestSaldo, long TotalBiaya, bool BelowBuffer, long SaldoAkhir);

/// <summary>
/// Fictional budget in <c>seed/seed.example.json</c> and the values <c>backend/tools/expected_example.py</c>
/// computed for it independently of the C# engine. Every committed test asserts against these, never against real figures.
/// </summary>
public static class ExampleData
{
    private static readonly Lazy<JsonElement> SeedRoot = new(() => Load(Path.Combine("seed", "seed.example.json")));
    private static readonly Lazy<JsonElement> ExpectedRoot = new(() => Load(Path.Combine("tests", "fixtures", "expected.example.json")));

    public static JsonElement Seed => SeedRoot.Value;

    public static JsonElement Expected => ExpectedRoot.Value;

    public static string SeedPath => FindUp(Path.Combine("seed", "seed.example.json"));

    public static long SaldoAwal => Expected.GetProperty("settings").GetProperty("saldoAwal").GetInt64();

    public static long Buffer => Expected.GetProperty("settings").GetProperty("buffer").GetInt64();

    public static long Target => Expected.GetProperty("settings").GetProperty("target").GetInt64();

    public static long GajiDefault => Expected.GetProperty("settings").GetProperty("gajiDefault").GetInt64();

    public static IReadOnlyList<ExpectedRow> Rencana { get; } = Expected.GetProperty("rencana").EnumerateArray().Select(r =>
        new ExpectedRow(
            r.GetProperty("bulan").GetString()!,
            r.GetProperty("masuk").GetInt64(),
            r.GetProperty("keluar").GetInt64(),
            r.GetProperty("sisa").GetInt64(),
            r.GetProperty("saldo").GetInt64(),
            r.GetProperty("tabunganAmanKumulatif").GetInt64(),
            r.GetProperty("expectedTabungan").GetInt64(),
            r.GetProperty("tabunganSesuaiTarget").GetInt64(),
            r.GetProperty("sisaCicilanKeDepan").GetInt64(),
            r.GetProperty("status").GetString()!,
            r.GetProperty("byJenis").GetProperty("pemasukan_tambahan").GetInt64(),
            r.GetProperty("byJenis").GetProperty("cicilan_utang").GetInt64())).ToList();

    public static ExpectedRow Row(string bulan) => Rencana.Single(r => r.Bulan == bulan);

    public static ExpectedRow Dec2026 => Row("2026-12");

    public static ExpectedRow Jan2027 => Row("2027-01");

    public static ExpectedRow Feb2027 => Row("2027-02");

    public static long Loan1Pokok => LoanField("loan-1", "pokok");

    public static long Loan1Cair => LoanField("loan-1", "cair");

    public static long Loan1Cicilan => LoanField("loan-1", "cicilan");

    public static int Loan1Tenor => (int)LoanField("loan-1", "tenor_bulan");

    public static long Loan2Cair => LoanField("loan-2", "cair");

    public static long Loan2TotalKembali => LoanField("loan-2", "total_kembali");

    public static long Loan1TotalDibayar => Expected.GetProperty("loans").GetProperty("loan1").GetProperty("totalDibayar").GetInt64();

    public static long Loan1Biaya => Expected.GetProperty("loans").GetProperty("loan1").GetProperty("biayaPinjaman").GetInt64();

    public static long Loan1Potongan => Expected.GetProperty("loans").GetProperty("loan1").GetProperty("potonganAwal").GetInt64();

    public static long Loan1SisaSetelahPertama =>
        Expected.GetProperty("loans").GetProperty("loan1").GetProperty("sisaUtangSetelahCicilanPertama").GetInt64();

    public static double Loan1IrrMonthly => Expected.GetProperty("loans").GetProperty("loan1").GetProperty("irrBulanan").GetDouble();

    public static double Loan1IrrAnnual => Expected.GetProperty("loans").GetProperty("loan1").GetProperty("irrTahunan").GetDouble();

    public static double Loan1PersenGaji => Expected.GetProperty("loans").GetProperty("loan1").GetProperty("persenGaji").GetDouble();

    public static long Loan2Biaya => Expected.GetProperty("loans").GetProperty("loan2").GetProperty("biayaPinjaman").GetInt64();

    public static long TotalBiayaWithLoan2 => Expected.GetProperty("loans").GetProperty("biayaUtangSetelahLoan2Aktif").GetInt64();

    public static JsonElement Counts => Expected.GetProperty("counts");

    public static JsonElement Dashboard => Expected.GetProperty("dashboard");

    public static IReadOnlyList<ScenarioCase> ScenarioCases() => Expected.GetProperty("scenarioTable").EnumerateArray().Select(s =>
        new ScenarioCase(
            s.GetProperty("pokok").GetInt64(),
            s.GetProperty("cair").GetInt64(),
            s.GetProperty("cicilan").GetInt64(),
            s.GetProperty("includeLoan2").GetBoolean(),
            s.GetProperty("saldoTerendah").GetProperty("bulan").GetString()!,
            s.GetProperty("saldoTerendah").GetProperty("saldo").GetInt64(),
            s.GetProperty("totalBiayaUtang").GetInt64(),
            s.GetProperty("belowBuffer").GetBoolean(),
            s.GetProperty("saldoAkhir").GetProperty("saldo").GetInt64())).ToList();

    public static ScenarioCase ScenarioCase(long pokok) => ScenarioCases().Single(c => c.Pokok == pokok);

    public static IEnumerable<object[]> ScenarioTheory() => ScenarioCases().Select(c => new object[] { c.Pokok });

    public static IEnumerable<object[]> RencanaTheory() => Rencana.Select(r => new object[] { r.Bulan });

    public static string FindUp(string relative)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, relative);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException($"{relative} tidak ditemukan di atas direktori test.");
    }

    private static long LoanField(string id, string field) =>
        Seed.GetProperty("loans").EnumerateArray().Single(l => l.GetProperty("id").GetString() == id).GetProperty(field).GetInt64();

    private static JsonElement Load(string relative)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(FindUp(relative)));
        return doc.RootElement.Clone();
    }
}

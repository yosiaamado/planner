using System.Text.Json;

namespace Planner.Infrastructure.Seeding;

// Seed v1 (seed/seed.json) plus the fields the backup export adds; unknown keys such as konvensi_gaji are ignored.
public sealed record SeedDocument(
    int Version,
    SeedUser? User,
    SeedSettings? Settings,
    List<SeedPlatform>? Platforms,
    List<SeedLoan>? Loans,
    Dictionary<string, Dictionary<string, long>>? Plans,
    List<SeedTransaction>? Transactions,
    List<SeedBillAdjustment>? BillAdjustments,
    List<SeedScenario>? Scenarios,
    Dictionary<string, SeedLegacyMonth>? Legacy,
    List<SeedDailyCategory>? DailyCategories = null,
    List<SeedDailyBudget>? DailyBudgets = null,
    List<SeedBalanceAdjustment>? BalanceAdjustments = null)
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    public static SeedDocument Parse(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<SeedDocument>(json, JsonOptions) ?? throw new SeedException("File seed kosong.");
        }
        catch (JsonException ex)
        {
            throw new SeedException($"File seed bukan JSON yang valid: {ex.Message}");
        }
    }
}

public sealed class SeedException(string message) : Exception(message);

public sealed record SeedUser(string? Email, string? Name);

public sealed record SeedSettings(
    long SaldoAwal,
    string? TanggalSaldoAwal,
    string? BulanMulaiRencana,
    long TargetTabunganPerBulan,
    long BufferMinimum,
    long GajiDefault,
    int? TanggalBatasGaji,
    string? DailyExpensePlatform = null,
    string? DailyIncomePlatform = null);

public sealed record SeedPlatform(string? Name, string? Jenis, List<string>? Aliases, bool? IsActive, int? SortOrder, string? Warna, string? Catatan, int? TanggalJatuhTempo = null);

public sealed record SeedRepayment(string? Bulan, long Nominal);

public sealed record SeedLoan(
    string? Id,
    string? Nama,
    string? Tipe,
    string? PlatformCair,
    string? PlatformCicilan,
    long? Pokok,
    long? Cair,
    string? BulanCair,
    long? Cicilan,
    int? TenorBulan,
    string? BulanCicilanPertama,
    long? TotalKembali,
    string? BulanKembali,
    List<SeedRepayment>? JadwalKembali,
    string? Status,
    string? Catatan);

public sealed record SeedTransaction(
    string? Id,
    string? Tanggal,
    string? BulanAnggaran,
    string? Platform,
    long Nominal,
    string? Keterangan,
    string? DailyCategory = null,
    string? DailyKind = null);

public sealed record SeedDailyCategory(string? Kind, string? Name, string? Icon, string? Warna, int? SortOrder, bool? IsArchived);

public sealed record SeedDailyBudget(string? Category, string? Kind, string? Bulan, long Nominal);

public sealed record SeedBalanceAdjustment(
    string? Id,
    string? Tanggal,
    string? BulanAnggaran,
    long SaldoNyata,
    long SaldoTercatat,
    long Selisih,
    string? Catatan,
    string? CreatedAt);

public sealed record SeedBillAdjustment(string? Platform, string? Bulan, string? Catatan);

public sealed record SeedScenario(string? Id, string? Nama, JsonElement Input);

public sealed record SeedLegacyMonth(
    string? Status,
    long? PendapatanBersih,
    string? PendapatanRumus,
    long? Needs,
    Dictionary<string, long>? Cicilan,
    long TotalCicilan);

public sealed record SeedReport(int Platforms, int PlanItems, int Loans, int LegacyMonths, int LegacyItems, int Transactions);

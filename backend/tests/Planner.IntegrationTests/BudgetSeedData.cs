using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Planner.Domain.Common;
using Planner.Domain.Entities;
using Planner.Domain.Loans;
using Planner.Infrastructure.Persistence;
using Planner.TestSupport;

namespace Planner.IntegrationTests;

// Writes the fictional seed.example.json budget straight into the database so read-side tests do not depend on the seed CLI.
public sealed class BudgetSeedData
{
    private BudgetSeedData()
    {
    }

    public Guid UserId { get; private init; }

    public TestClient Client { get; private init; } = null!;

    public Dictionary<string, Guid> PlatformIds { get; } = [];

    public Guid Loan1Id { get; private set; }

    public Guid Loan2Id { get; private set; }

    public static async Task<BudgetSeedData> CreateAsync(ApiFactory factory)
    {
        var (userId, email) = await factory.CreateUserAsync();
        var client = factory.CreateClient();
        (await client.LoginAsync(email, ApiFactory.DefaultPassword)).EnsureSuccessStatusCode();
        var data = new BudgetSeedData { UserId = userId, Client = client };

        using var doc = JsonDocument.Parse(await File.ReadAllTextAsync(ExampleData.SeedPath));
        var root = doc.RootElement;
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var s = root.GetProperty("settings");
        db.Settings.Add(new UserSettings
        {
            UserId = userId,
            SaldoAwal = s.GetProperty("saldo_awal").GetInt64(),
            TanggalSaldoAwal = DateOnly.Parse(s.GetProperty("tanggal_saldo_awal").GetString()!),
            BulanMulaiRencana = YearMonth.Parse(s.GetProperty("bulan_mulai_rencana").GetString()!),
            GajiDefault = s.GetProperty("gaji_default").GetInt64(),
            TargetTabunganPerBulan = s.GetProperty("target_tabungan_per_bulan").GetInt64(),
            BufferMinimum = s.GetProperty("buffer_minimum").GetInt64(),
        });

        var now = factory.Clock.Now;
        foreach (var p in root.GetProperty("platforms").EnumerateArray())
        {
            var name = p.GetProperty("name").GetString()!;
            var platform = new Platform
            {
                UserId = userId,
                Name = name,
                NameNormalized = name.ToLowerInvariant(),
                Jenis = p.GetProperty("jenis").GetString() switch
                {
                    "pemasukan" => Jenis.Pemasukan,
                    "pemasukan_tambahan" => Jenis.PemasukanTambahan,
                    "pengeluaran_rutin" => Jenis.PengeluaranRutin,
                    _ => Jenis.CicilanUtang,
                },
                Aliases = p.GetProperty("aliases").EnumerateArray().Select(x => x.GetString()!).ToList(),
                Catatan = p.TryGetProperty("catatan", out var catatan) ? catatan.GetString() : null,
                IsActive = p.GetProperty("is_active").GetBoolean(),
                SortOrder = p.GetProperty("sort_order").GetInt32(),
                CreatedAt = now,
                UpdatedAt = now,
            };
            db.Platforms.Add(platform);
            data.PlatformIds[name] = platform.Id;
        }

        foreach (var platform in root.GetProperty("plans").EnumerateObject())
        {
            foreach (var cell in platform.Value.EnumerateObject())
            {
                db.PlanItems.Add(new PlanItem
                {
                    UserId = userId,
                    PlatformId = data.PlatformIds[platform.Name],
                    Bulan = YearMonth.Parse(cell.Name),
                    Nominal = cell.Value.GetInt64(),
                });
            }
        }

        var loan1 = root.GetProperty("loans")[0];
        var loan = new Loan
        {
            UserId = userId,
            SeedKey = "loan-1",
            Nama = loan1.GetProperty("nama").GetString()!,
            Tipe = LoanTipe.Institusi,
            Status = LoanStatus.Aktif,
            Pokok = loan1.GetProperty("pokok").GetInt64(),
            Cair = loan1.GetProperty("cair").GetInt64(),
            BulanCair = YearMonth.Parse(loan1.GetProperty("bulan_cair").GetString()!),
            Cicilan = loan1.GetProperty("cicilan").GetInt64(),
            TenorBulan = loan1.GetProperty("tenor_bulan").GetInt32(),
            BulanCicilanPertama = YearMonth.Parse(loan1.GetProperty("bulan_cicilan_pertama").GetString()!),
            PlatformCairId = data.PlatformIds[loan1.GetProperty("platform_cair").GetString()!],
            PlatformCicilanId = data.PlatformIds[loan1.GetProperty("platform_cicilan").GetString()!],
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.Loans.Add(loan);
        data.Loan1Id = loan.Id;
        var loan2 = root.GetProperty("loans")[1];
        var kembali = loan2.GetProperty("total_kembali").GetInt64();
        var rencana = new Loan
        {
            UserId = userId,
            SeedKey = "loan-2",
            Nama = loan2.GetProperty("nama").GetString()!,
            Tipe = LoanTipe.Pribadi,
            Status = LoanStatus.Rencana,
            Pokok = loan2.GetProperty("pokok").GetInt64(),
            Cair = loan2.GetProperty("cair").GetInt64(),
            BulanCair = YearMonth.Parse(loan2.GetProperty("bulan_cair").GetString()!),
            TotalKembali = kembali,
            JadwalKembali = [new LoanRepayment(YearMonth.Parse(loan2.GetProperty("bulan_kembali").GetString()!), kembali)],
            PlatformCairId = data.PlatformIds[loan2.GetProperty("platform_cair").GetString()!],
            PlatformCicilanId = data.PlatformIds[loan2.GetProperty("platform_cicilan").GetString()!],
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.Loans.Add(rencana);
        data.Loan2Id = rencana.Id;
        var spec = new LoanSpec(
            LoanTipe.Institusi, loan.Cair, loan.BulanCair, loan.Cicilan, loan.TenorBulan, loan.BulanCicilanPertama,
            null, loan.PlatformCairId, loan.PlatformCicilanId, loan.Pokok, null);
        foreach (var item in LoanPlanGenerator.Generate(spec))
        {
            db.PlanItems.Add(new PlanItem
            {
                UserId = userId,
                PlatformId = item.PlatformId,
                Bulan = item.Month,
                Nominal = item.Nominal,
                LoanId = loan.Id,
            });
        }

        var byAlias = root.GetProperty("platforms").EnumerateArray()
            .SelectMany(p => p.GetProperty("aliases").EnumerateArray().Select(x => (Alias: x.GetString()!, Name: p.GetProperty("name").GetString()!)))
            .ToDictionary(x => x.Alias, x => x.Name);
        foreach (var month in root.GetProperty("legacy").EnumerateObject())
        {
            var m = month.Value;
            var legacy = new LegacyMonth
            {
                UserId = userId,
                Bulan = YearMonth.Parse(month.Name),
                Status = m.GetProperty("status").GetString()!,
                PendapatanBersih = m.GetProperty("pendapatan_bersih").ValueKind == JsonValueKind.Null ? null : m.GetProperty("pendapatan_bersih").GetInt64(),
                PendapatanRumus = m.GetProperty("pendapatan_rumus").GetString(),
                Needs = m.GetProperty("needs").ValueKind == JsonValueKind.Null ? null : m.GetProperty("needs").GetInt64(),
                TotalCicilan = m.GetProperty("total_cicilan").GetInt64(),
            };
            foreach (var item in m.GetProperty("cicilan").EnumerateObject())
            {
                var name = data.PlatformIds.ContainsKey(item.Name) ? item.Name : byAlias[item.Name];
                legacy.Items.Add(new LegacyItem { UserId = userId, PlatformId = data.PlatformIds[name], Nominal = item.Value.GetInt64() });
            }

            db.LegacyMonths.Add(legacy);
        }

        await db.SaveChangesAsync();
        return data;
    }

    public async Task AddTransactionAsync(ApiFactory factory, string platform, DateOnly tanggal, YearMonth bulan, long nominal, string? keterangan = null)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Transactions.Add(new Transaction
        {
            UserId = UserId,
            PlatformId = PlatformIds[platform],
            Tanggal = tanggal,
            BulanAnggaran = bulan,
            Nominal = nominal,
            Keterangan = keterangan,
            CreatedAt = factory.Clock.Now,
            UpdatedAt = factory.Clock.Now,
        });
        await db.SaveChangesAsync();
    }

    public async Task SetPlanAsync(ApiFactory factory, string platform, YearMonth bulan, long nominal)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.PlanItems.Add(new PlanItem { UserId = UserId, PlatformId = PlatformIds[platform], Bulan = bulan, Nominal = nominal });
        await db.SaveChangesAsync();
    }

    public async Task<Guid> AddPlatformAsync(ApiFactory factory, string name, Jenis jenis)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var platform = new Platform
        {
            UserId = UserId,
            Name = name,
            NameNormalized = name.ToLowerInvariant(),
            Jenis = jenis,
            SortOrder = 50,
            CreatedAt = factory.Clock.Now,
            UpdatedAt = factory.Clock.Now,
        };
        db.Platforms.Add(platform);
        await db.SaveChangesAsync();
        PlatformIds[name] = platform.Id;
        return platform.Id;
    }

    public async Task ArchiveAsync(ApiFactory factory, string platform)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var id = PlatformIds[platform];
        var entity = await db.Platforms.IgnoreQueryFilters().SingleAsync(p => p.Id == id);
        entity.IsActive = false;
        await db.SaveChangesAsync();
    }

    public async Task MarkPaidAsync(ApiFactory factory, string platform, YearMonth bulan)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.BillAdjustments.Add(new BillAdjustment { UserId = UserId, PlatformId = PlatformIds[platform], Bulan = bulan, CreatedAt = factory.Clock.Now });
        await db.SaveChangesAsync();
    }
}

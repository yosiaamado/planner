using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Application.Auth;
using Planner.Application.Common;
using Planner.Application.Loans;
using Planner.Application.Scenarios;
using Planner.Application.Simulation;
using Planner.Domain.Common;
using Planner.Domain.Entities;

namespace Planner.Infrastructure.Seeding;

public sealed class SeedImporter(
    IAppDbContext db,
    IUserContextOverride userContext,
    IPasswordHasher hasher,
    IAppClock clock,
    LoanPlanSync planSync,
    LoanAutoStatus autoStatus,
    ScenarioRunner scenarioRunner)
{
    private readonly Dictionary<string, Platform> _platforms = [];
    private Guid _userId;
    private YearMonth? _planStart;
    private readonly Dictionary<Guid, Guid> _loanIds = [];

    // Idempotent: every entity is upserted by its natural key, so running the same document twice changes nothing.
    // Also restores a backup.json export. The whole import is one DB transaction.
    public async Task<SeedReport> ImportAsync(
        SeedDocument doc, string email, string password, string? name, bool resetPassword, CancellationToken ct)
    {
        if (doc.Version != 1)
        {
            throw new SeedException($"Versi seed {doc.Version} tidak didukung (harus 1).");
        }

        var ownTransaction = db.Database.CurrentTransaction is null;
        var tx = ownTransaction ? await db.Database.BeginTransactionAsync(ct) : null;
        try
        {
            var user = await UpsertUserAsync(doc, email, password, name, resetPassword, ct);
            _userId = user.Id;
            using var scope = userContext.RunAs(user.Id);
            _platforms.Clear();
            _loanIds.Clear();

            await UpsertSettingsAsync(doc.Settings, ct);
            _planStart = (await db.Settings.FirstOrDefaultAsync(ct))?.BulanMulaiRencana;
            await UpsertPlatformsAsync(doc.Platforms ?? [], ct);
            await UpsertPlansAsync(doc.Plans ?? [], ct);
            var loans = await UpsertLoansAsync(doc.Loans ?? [], ct);
            await UpsertLegacyAsync(doc.Legacy ?? [], ct);
            await UpsertTransactionsAsync(doc.Transactions ?? [], ct);
            await UpsertAdjustmentsAsync(doc.BillAdjustments ?? [], ct);
            foreach (var loan in loans)
            {
                await autoStatus.ReevaluateLoanAsync(loan, ct);
            }

            await UpsertScenariosAsync(doc.Scenarios ?? [], ct);
            var report = await CountAsync(ct);
            if (tx is not null)
            {
                await tx.CommitAsync(ct);
            }

            return report;
        }
        finally
        {
            if (tx is not null)
            {
                await tx.DisposeAsync();
            }
        }
    }

    private async Task<User> UpsertUserAsync(SeedDocument doc, string email, string password, string? name, bool resetPassword, CancellationToken ct)
    {
        var normalized = AuthService.NormalizeEmail(email);
        var user = await db.Users.FirstOrDefaultAsync(u => u.EmailNormalized == normalized, ct);
        var now = clock.Now;
        if (user is null)
        {
            user = new User
            {
                Email = email.Trim(),
                EmailNormalized = normalized,
                Name = DisplayName(name ?? doc.User?.Name, email),
                PasswordHash = hasher.Hash(password),
                CreatedAt = now,
            };
            db.Users.Add(user);
        }
        else
        {
            if (resetPassword)
            {
                user.PasswordHash = hasher.Hash(password);
                user.PasswordChangedAt = now;
                // The CLI has no current session to spare, and the query filter would hide the sessions from it.
                await db.Sessions.IgnoreQueryFilters()
                    .Where(s => s.UserId == user.Id && s.RevokedAt == null)
                    .ExecuteUpdateAsync(set => set.SetProperty(s => s.RevokedAt, now), ct);
            }

            if (!string.IsNullOrWhiteSpace(name))
            {
                user.Name = name.Trim();
            }
        }

        await db.SaveChangesAsync(ct);
        return user;
    }

    private static string DisplayName(string? name, string email) =>
        string.IsNullOrWhiteSpace(name) || name.StartsWith('<') ? email.Split('@')[0] : name.Trim();

    private async Task UpsertSettingsAsync(SeedSettings? s, CancellationToken ct)
    {
        if (s is null)
        {
            return;
        }

        var settings = await db.Settings.FirstOrDefaultAsync(ct);
        if (settings is null)
        {
            settings = new UserSettings { UserId = _userId };
            db.Settings.Add(settings);
        }

        settings.SaldoAwal = s.SaldoAwal;
        settings.TanggalSaldoAwal = ParseDate(s.TanggalSaldoAwal, "settings.tanggal_saldo_awal");
        settings.BulanMulaiRencana = ParseMonth(s.BulanMulaiRencana, "settings.bulan_mulai_rencana");
        settings.GajiDefault = s.GajiDefault;
        settings.TanggalBatasGaji = s.TanggalBatasGaji ?? UserSettings.DefaultTanggalBatasGaji;
        settings.TargetTabunganPerBulan = s.TargetTabunganPerBulan;
        settings.BufferMinimum = s.BufferMinimum;
        await db.SaveChangesAsync(ct);
    }

    private async Task UpsertPlatformsAsync(List<SeedPlatform> platforms, CancellationToken ct)
    {
        foreach (var existing in await db.Platforms.ToListAsync(ct))
        {
            _platforms[existing.NameNormalized] = existing;
        }

        var now = clock.Now;
        foreach (var seed in platforms)
        {
            var name = Require(seed.Name, "platforms[].name").Trim();
            var platform = Find(name);
            if (platform is null)
            {
                platform = new Platform { UserId = _userId, Name = name, NameNormalized = QueryParsing.NormalizeName(name), CreatedAt = now };
                db.Platforms.Add(platform);
                _platforms[platform.NameNormalized] = platform;
            }

            platform.Jenis = ParseEnum<Jenis>(seed.Jenis, $"platforms[{name}].jenis");
            platform.Aliases = (seed.Aliases ?? []).Select(a => a.Trim()).Where(a => a.Length > 0).Distinct().ToList();
            platform.IsActive = seed.IsActive ?? true;
            platform.SortOrder = seed.SortOrder ?? platform.SortOrder;
            platform.Warna = seed.Warna;
            platform.Catatan = seed.Catatan;
            platform.UpdatedAt = now;
        }

        await db.SaveChangesAsync(ct);
    }

    private async Task UpsertPlansAsync(Dictionary<string, Dictionary<string, long>> plans, CancellationToken ct)
    {
        var existing = (await db.PlanItems.Where(i => i.LoanId == null).ToListAsync(ct))
            .ToDictionary(i => (i.PlatformId, i.Bulan));
        foreach (var (platformName, cells) in plans)
        {
            var platform = Need(platformName, "plans");
            foreach (var (bulanText, nominal) in cells)
            {
                var bulan = ParseBoundedMonth(bulanText, $"plans[{platformName}]");
                if (nominal <= 0)
                {
                    continue;
                }

                if (existing.TryGetValue((platform.Id, bulan), out var item))
                {
                    item.Nominal = nominal;
                }
                else
                {
                    var created = new PlanItem { UserId = _userId, PlatformId = platform.Id, Bulan = bulan, Nominal = nominal };
                    db.PlanItems.Add(created);
                    existing[(platform.Id, bulan)] = created;
                }
            }
        }

        await db.SaveChangesAsync(ct);
    }

    private async Task<List<Loan>> UpsertLoansAsync(List<SeedLoan> seeds, CancellationToken ct)
    {
        var all = await db.Loans.ToListAsync(ct);
        var now = clock.Now;
        var result = new List<Loan>();
        var wanted = seeds.Select(s => Guid.TryParse(s.Id?.Trim(), out var g) ? g : Guid.Empty).Where(g => g != Guid.Empty).ToList();
        var foreign = (await db.Loans.IgnoreQueryFilters().Where(l => l.UserId != _userId && wanted.Contains(l.Id)).Select(l => l.Id).ToListAsync(ct)).ToHashSet();
        foreach (var seed in seeds)
        {
            var key = Require(seed.Id, "loans[].id").Trim();
            var loan = all.FirstOrDefault(l => l.SeedKey == key || (Guid.TryParse(key, out var guid) && l.Id == guid));
            if (loan is null)
            {
                loan = new Loan { UserId = _userId, CreatedAt = now };
                if (Guid.TryParse(key, out var guid))
                {
                    loan.Id = foreign.Contains(guid) ? DeriveId(guid) : guid;
                }

                db.Loans.Add(loan);
                all.Add(loan);
            }

            loan.SeedKey = key;
            if (Guid.TryParse(key, out var original))
            {
                _loanIds[original] = loan.Id;
            }

            FillLoan(loan, seed, key);
            loan.UpdatedAt = now;
            result.Add(loan);
        }

        foreach (var loan in result)
        {
            await planSync.SyncAsync(loan, ct);
        }

        await db.SaveChangesAsync(ct);
        return result;
    }

    private void FillLoan(Loan loan, SeedLoan seed, string key)
    {
        var where = $"loans[{key}]";
        loan.Nama = Require(seed.Nama, $"{where}.nama").Trim();
        loan.Tipe = ParseEnum<LoanTipe>(seed.Tipe, $"{where}.tipe");
        loan.Status = ParseEnum<LoanStatus>(seed.Status, $"{where}.status");
        loan.PlatformCairId = Need(Require(seed.PlatformCair, $"{where}.platform_cair"), where).Id;
        loan.PlatformCicilanId = Need(Require(seed.PlatformCicilan, $"{where}.platform_cicilan"), where).Id;
        loan.Cair = seed.Cair ?? throw new SeedException($"{where}.cair wajib diisi.");
        loan.BulanCair = ParseBoundedMonth(seed.BulanCair, $"{where}.bulan_cair");
        loan.Catatan = seed.Catatan;

        if (loan.Tipe == LoanTipe.Institusi)
        {
            loan.Pokok = seed.Pokok ?? throw new SeedException($"{where}.pokok wajib diisi.");
            loan.Cicilan = seed.Cicilan ?? throw new SeedException($"{where}.cicilan wajib diisi.");
            loan.TenorBulan = seed.TenorBulan ?? throw new SeedException($"{where}.tenor_bulan wajib diisi.");
            loan.BulanCicilanPertama = ParseBoundedMonth(seed.BulanCicilanPertama, $"{where}.bulan_cicilan_pertama");
            loan.TotalKembali = null;
            loan.JadwalKembali = null;
            if (loan.Cair <= 0 || loan.Cair > loan.Pokok || loan.Cicilan <= 0 || loan.TenorBulan is < 1 or > 120)
            {
                throw new SeedException($"{where}: nilai pokok/cair/cicilan/tenor tidak valid.");
            }

            return;
        }

        loan.Pokok = null;
        loan.Cicilan = null;
        loan.TenorBulan = null;
        loan.BulanCicilanPertama = null;
        var schedule = seed.JadwalKembali is { Count: > 0 }
            ? seed.JadwalKembali.Select(r => new LoanRepayment(ParseBoundedMonth(r.Bulan, $"{where}.jadwal_kembali"), r.Nominal)).ToList()
            : seed.BulanKembali is not null && seed.TotalKembali is { } total
                ? [new LoanRepayment(ParseBoundedMonth(seed.BulanKembali, $"{where}.bulan_kembali"), total)]
                : throw new SeedException($"{where}: pinjaman pribadi butuh jadwal_kembali atau bulan_kembali + total_kembali.");
        loan.JadwalKembali = schedule.OrderBy(r => r.Bulan).ToList();
        loan.TotalKembali = loan.JadwalKembali.Sum(r => r.Nominal);
        if (seed.TotalKembali is { } declared && declared != loan.TotalKembali)
        {
            throw new SeedException($"{where}: total_kembali tidak sama dengan jumlah jadwal.");
        }

        if (loan.Cair <= 0 || loan.TotalKembali < loan.Cair)
        {
            throw new SeedException($"{where}: nilai cair/total_kembali tidak valid.");
        }
    }

    private async Task UpsertLegacyAsync(Dictionary<string, SeedLegacyMonth> months, CancellationToken ct)
    {
        var existing = (await db.LegacyMonths.Include(m => m.Items).ToListAsync(ct)).ToDictionary(m => m.Bulan);
        foreach (var (bulanText, seed) in months)
        {
            var bulan = ParseMonth(bulanText, "legacy");
            var items = seed.Cicilan ?? [];
            if (items.Values.Sum() != seed.TotalCicilan)
            {
                throw new SeedException($"legacy[{bulanText}]: jumlah item {items.Values.Sum()} tidak sama dengan total_cicilan {seed.TotalCicilan}.");
            }

            if (!existing.TryGetValue(bulan, out var month))
            {
                month = new LegacyMonth { UserId = _userId, Bulan = bulan };
                db.LegacyMonths.Add(month);
                existing[bulan] = month;
            }

            month.Status = Require(seed.Status, $"legacy[{bulanText}].status");
            month.PendapatanBersih = seed.PendapatanBersih;
            month.PendapatanRumus = seed.PendapatanRumus;
            month.Needs = seed.Needs;
            month.TotalCicilan = seed.TotalCicilan;

            var wanted = new Dictionary<Guid, long>();
            foreach (var (label, nominal) in items)
            {
                var platform = ResolveLegacyPlatform(label);
                wanted[platform.Id] = wanted.GetValueOrDefault(platform.Id) + nominal;
            }

            foreach (var stale in month.Items.Where(i => !wanted.ContainsKey(i.PlatformId)).ToList())
            {
                month.Items.Remove(stale);
                db.LegacyItems.Remove(stale);
            }

            foreach (var (platformId, nominal) in wanted)
            {
                var item = month.Items.FirstOrDefault(i => i.PlatformId == platformId);
                if (item is null)
                {
                    month.Items.Add(new LegacyItem { UserId = _userId, PlatformId = platformId, Nominal = nominal });
                }
                else
                {
                    item.Nominal = nominal;
                }
            }
        }

        await db.SaveChangesAsync(ct);
    }

    // Legacy labels match a platform name or alias exactly (case-sensitive); anything else becomes an inactive platform of that name.
    private Platform ResolveLegacyPlatform(string label)
    {
        var byName = _platforms.Values.FirstOrDefault(p => p.Name == label);
        if (byName is not null)
        {
            return byName;
        }

        var byAlias = _platforms.Values.FirstOrDefault(p => p.Aliases.Contains(label, StringComparer.Ordinal));
        if (byAlias is not null)
        {
            return byAlias;
        }

        if (Find(label) is { } sameIgnoringCase)
        {
            return sameIgnoringCase;
        }

        var now = clock.Now;
        var created = new Platform
        {
            UserId = _userId,
            Name = label,
            NameNormalized = QueryParsing.NormalizeName(label),
            Jenis = Jenis.CicilanUtang,
            IsActive = false,
            SortOrder = (_platforms.Values.Select(p => p.SortOrder).DefaultIfEmpty(0).Max()) + 1,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.Platforms.Add(created);
        _platforms[created.NameNormalized] = created;
        return created;
    }

    private async Task UpsertTransactionsAsync(List<SeedTransaction> seeds, CancellationToken ct)
    {
        var existing = (await db.Transactions.ToListAsync(ct)).ToDictionary(t => t.Id);
        var wanted = seeds.Select(s => Guid.TryParse(s.Id, out var g) ? g : Guid.Empty).Where(g => g != Guid.Empty).ToList();
        var foreign = (await db.Transactions.IgnoreQueryFilters().Where(t => t.UserId != _userId && wanted.Contains(t.Id)).Select(t => t.Id).ToListAsync(ct)).ToHashSet();
        var batasGaji = (await db.Settings.Select(s => (int?)s.TanggalBatasGaji).FirstOrDefaultAsync(ct)) ?? UserSettings.DefaultTanggalBatasGaji;
        var now = clock.Now;
        foreach (var seed in seeds)
        {
            var platform = Need(Require(seed.Platform, "transactions[].platform"), "transactions");
            var tanggal = ParseDate(seed.Tanggal, "transactions[].tanggal");
            if (seed.Nominal <= 0)
            {
                throw new SeedException("transactions[].nominal harus lebih dari 0.");
            }

            var bulan = seed.BulanAnggaran is null
                ? Planner.Application.Transactions.BudgetMonthRule.Default(tanggal, platform.Jenis, batasGaji)
                : ParseBoundedMonth(seed.BulanAnggaran, "transactions[].bulan_anggaran");
            CheckBounds(bulan, "transactions[].bulan_anggaran");
            Transaction? transaction = null;
            if (Guid.TryParse(seed.Id, out var id))
            {
                if (foreign.Contains(id))
                {
                    id = DeriveId(id);
                }

                existing.TryGetValue(id, out transaction);
                if (transaction is null)
                {
                    transaction = new Transaction { Id = id, UserId = _userId, CreatedAt = now };
                    db.Transactions.Add(transaction);
                    existing[id] = transaction;
                }
            }
            else
            {
                transaction = new Transaction { UserId = _userId, CreatedAt = now };
                db.Transactions.Add(transaction);
            }

            transaction.Tanggal = tanggal;
            transaction.BulanAnggaran = bulan;
            transaction.PlatformId = platform.Id;
            transaction.Nominal = seed.Nominal;
            transaction.Keterangan = seed.Keterangan;
            transaction.UpdatedAt = now;
        }

        await db.SaveChangesAsync(ct);
    }

    private async Task UpsertAdjustmentsAsync(List<SeedBillAdjustment> seeds, CancellationToken ct)
    {
        var existing = (await db.BillAdjustments.Select(a => new { a.PlatformId, a.Bulan }).ToListAsync(ct))
            .Select(a => (a.PlatformId, a.Bulan)).ToHashSet();
        foreach (var seed in seeds)
        {
            var platform = Need(Require(seed.Platform, "bill_adjustments[].platform"), "bill_adjustments");
            var bulan = ParseBoundedMonth(seed.Bulan, "bill_adjustments[].bulan");
            if (existing.Add((platform.Id, bulan)))
            {
                db.BillAdjustments.Add(new BillAdjustment
                {
                    UserId = _userId, PlatformId = platform.Id, Bulan = bulan, Catatan = seed.Catatan, CreatedAt = clock.Now,
                });
            }
        }

        await db.SaveChangesAsync(ct);
    }

    private async Task UpsertScenariosAsync(List<SeedScenario> seeds, CancellationToken ct)
    {
        var existing = (await db.Scenarios.ToListAsync(ct)).ToDictionary(s => s.Id);
        var wanted = seeds.Select(s => Guid.TryParse(s.Id, out var g) ? g : Guid.Empty).Where(g => g != Guid.Empty).ToList();
        var foreign = (await db.Scenarios.IgnoreQueryFilters().Where(s => s.UserId != _userId && wanted.Contains(s.Id)).Select(s => s.Id).ToListAsync(ct)).ToHashSet();
        var now = clock.Now;
        foreach (var seed in seeds)
        {
            Scenario? scenario = null;
            var hasId = Guid.TryParse(seed.Id, out var id);
            if (hasId && foreign.Contains(id))
            {
                id = DeriveId(id);
            }

            if (hasId)
            {
                existing.TryGetValue(id, out scenario);
            }

            if (scenario is null)
            {
                scenario = new Scenario { UserId = _userId, CreatedAt = now };
                if (hasId)
                {
                    scenario.Id = id;
                }

                db.Scenarios.Add(scenario);
            }

            scenario.Nama = Require(seed.Nama, "scenarios[].nama").Trim();
            scenario.Input = RemapLoanIds(seed.Input);
            scenario.HasilRingkas = await SummariseAsync(scenario.Input, ct);
            scenario.UpdatedAt = now;
        }

        await db.SaveChangesAsync(ct);
    }

    // A restored scenario may reference ids or months that no longer resolve; it is still kept, just without a summary.
    private async Task<string> SummariseAsync(string inputJson, CancellationToken ct)
    {
        try
        {
            var input = JsonSerializer.Deserialize<ScenarioInputDto>(inputJson, ScenarioJson.Options)!;
            var context = await scenarioRunner.PrepareAsync([input], _ => "input.", ct);
            var result = ScenarioRunner.Run(context, input);
            return JsonSerializer.Serialize(
                new ScenarioSummaryDto(result.SaldoTerendah, result.BulanMinus, result.BulanDiBawahBuffer, result.TotalBiayaUtang, result.SaldoAkhir),
                ScenarioJson.Options);
        }
        catch (Exception ex) when (ex is JsonException or NotFoundException or DomainException or InvalidOperationException)
        {
            return "{}";
        }
    }

    private async Task<SeedReport> CountAsync(CancellationToken ct) => new(
        await db.Platforms.CountAsync(ct),
        await db.PlanItems.CountAsync(ct),
        await db.Loans.CountAsync(ct),
        await db.LegacyMonths.CountAsync(ct),
        await db.LegacyItems.CountAsync(ct),
        await db.Transactions.CountAsync(ct));

    private Platform? Find(string name) => _platforms.GetValueOrDefault(QueryParsing.NormalizeName(name));

    private Platform Need(string name, string where) =>
        Find(name) ?? throw new SeedException($"{where}: platform '{name}' tidak ada di daftar platforms.");

    private static string Require(string? value, string field) =>
        string.IsNullOrWhiteSpace(value) ? throw new SeedException($"{field} wajib diisi.") : value;

    private YearMonth ParseBoundedMonth(string? value, string field)
    {
        var month = ParseMonth(value, field);
        CheckBounds(month, field);
        return month;
    }

    private void CheckBounds(YearMonth month, string field)
    {
        if (_planStart is { } start && !MonthBounds.IsAllowed(month, start))
        {
            throw new SeedException($"{field}: bulan {month} di luar rentang yang diizinkan ({MonthBounds.Min(start)} sampai {MonthBounds.Max(start)}).");
        }
    }

    // Stable per (user, original id), so re-importing the same document finds the row again instead of duplicating it.
    private Guid DeriveId(Guid original)
    {
        Span<byte> input = stackalloc byte[32];
        _userId.TryWriteBytes(input[..16]);
        original.TryWriteBytes(input[16..]);
        return new Guid(SHA256.HashData(input)[..16]);
    }

    private string RemapLoanIds(JsonElement input)
    {
        if (_loanIds.All(p => p.Key == p.Value) || JsonNode.Parse(input.GetRawText()) is not JsonObject root)
        {
            return input.GetRawText();
        }

        foreach (var (name, node) in root.ToList())
        {
            if (node is not JsonArray array
                || !(name.Equals("excludeLoanIds", StringComparison.OrdinalIgnoreCase) || name.Equals("includeLoanIds", StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            for (var i = 0; i < array.Count; i++)
            {
                if (array[i] is JsonValue value && value.TryGetValue<string>(out var text)
                    && Guid.TryParse(text, out var old) && _loanIds.TryGetValue(old, out var current))
                {
                    array[i] = current.ToString();
                }
            }
        }

        return root.ToJsonString();
    }

    private static YearMonth ParseMonth(string? value, string field) =>
        YearMonth.TryParse(value, out var month) ? month : throw new SeedException($"{field}: bulan '{value}' harus berformat YYYY-MM.");

    private static DateOnly ParseDate(string? value, string field) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : throw new SeedException($"{field}: tanggal '{value}' harus berformat yyyy-MM-dd.");

    private static TEnum ParseEnum<TEnum>(string? value, string field)
        where TEnum : struct, Enum =>
        Enum.GetValues<TEnum>().Cast<TEnum?>().FirstOrDefault(e => SnakeCase.From(e!.Value.ToString()) == value)
        ?? throw new SeedException($"{field}: nilai '{value}' tidak dikenal.");
}

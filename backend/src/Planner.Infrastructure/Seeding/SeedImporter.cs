using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Application.Auth;
using Planner.Application.BalanceAdjustments;
using Planner.Application.Common;
using Planner.Application.Daily;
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
    private static readonly System.Text.RegularExpressions.Regex HexColor = new("^#[0-9A-Fa-f]{6}$", System.Text.RegularExpressions.RegexOptions.Compiled);

    private readonly Dictionary<string, Platform> _platforms = [];
    private Guid _userId;
    private YearMonth? _planStart;
    private readonly Dictionary<Guid, Guid> _loanIds = [];
    private readonly Dictionary<(DailyKind, string), DailyCategory> _dailyCategories = [];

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
            _dailyCategories.Clear();

            await UpsertSettingsAsync(doc.Settings, ct);
            _planStart = (await db.Settings.FirstOrDefaultAsync(ct))?.BulanMulaiRencana;
            await UpsertPlatformsAsync(doc.Platforms ?? [], ct);
            await UpsertDailyAsync(doc, ct);
            await UpsertPlansAsync(doc.Plans ?? [], ct);
            var loans = await UpsertLoansAsync(doc.Loans ?? [], ct);
            await UpsertLegacyAsync(doc.Legacy ?? [], ct);
            await UpsertTransactionsAsync(doc.Transactions ?? [], ct);
            await UpsertDailyBudgetsAsync(doc.DailyBudgets ?? [], ct);
            await UpsertAdjustmentsAsync(doc.BillAdjustments ?? [], ct);
            await UpsertBalanceAdjustmentsAsync(doc.BalanceAdjustments ?? [], ct);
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
            if (seed.TanggalJatuhTempo is < 1 or > 31)
            {
                throw new SeedException($"platforms[{name}].tanggal_jatuh_tempo harus antara 1 dan 31.");
            }

            platform.TanggalJatuhTempo = seed.TanggalJatuhTempo ?? platform.TanggalJatuhTempo;
            platform.UpdatedAt = now;
        }

        await db.SaveChangesAsync(ct);
    }

    private async Task UpsertDailyAsync(SeedDocument doc, CancellationToken ct)
    {
        foreach (var existing in await db.DailyCategories.ToListAsync(ct))
        {
            _dailyCategories[(existing.Kind, existing.NameNormalized)] = existing;
        }

        var now = clock.Now;
        foreach (var seed in doc.DailyCategories ?? [])
        {
            var name = Require(seed.Name, "daily_categories[].name").Trim();
            if (name.Length > 40)
            {
                throw new SeedException($"daily_categories[{name}]: nama maksimal 40 karakter.");
            }

            var kind = ParseEnum<DailyKind>(seed.Kind, $"daily_categories[{name}].kind");
            var icon = Require(seed.Icon, $"daily_categories[{name}].icon");
            if (!DailyIcons.All.Contains(icon))
            {
                throw new SeedException($"daily_categories[{name}].icon: '{icon}' tidak dikenal.");
            }

            var warna = Require(seed.Warna, $"daily_categories[{name}].warna");
            if (!HexColor.IsMatch(warna))
            {
                throw new SeedException($"daily_categories[{name}].warna: '{warna}' harus berformat #RRGGBB.");
            }

            if (TextSafety.ContainsHidden(name))
            {
                throw new SeedException($"daily_categories[{name}]: nama berisi karakter tak terlihat.");
            }

            var normalized = QueryParsing.NormalizeName(name);
            var isNew = !_dailyCategories.TryGetValue((kind, normalized), out var category);
            if (isNew)
            {
                var ofKind = _dailyCategories.Where(c => c.Key.Item1 == kind).Select(c => c.Value.SortOrder).ToList();
                if (ofKind.Count >= DailyRules.MaxCategoriesPerKind)
                {
                    throw new SeedException($"daily_categories: maksimal {DailyRules.MaxCategoriesPerKind} kategori per jenis ({kind}).");
                }

                category = new DailyCategory
                {
                    UserId = _userId, Kind = kind, Name = name, NameNormalized = normalized, CreatedAt = now,
                    SortOrder = ofKind.Count == 0 ? 1 : ofKind.Max() + 1,
                };
                db.DailyCategories.Add(category);
                _dailyCategories[(kind, normalized)] = category;
            }

            category!.Name = name;
            category.Icon = icon;
            category.Warna = warna;
            category.SortOrder = seed.SortOrder ?? category.SortOrder;
            category.IsArchived = seed.IsArchived ?? false;
            category.UpdatedAt = now;
        }

        var settings = doc.Settings;
        if (settings is not null && (settings.DailyExpensePlatform is not null || settings.DailyIncomePlatform is not null))
        {
            var row = await db.Settings.FirstAsync(ct);
            if (settings.DailyExpensePlatform is not null)
            {
                var platform = Need(settings.DailyExpensePlatform, "settings.daily_expense_platform");
                if (platform.Jenis != Jenis.PengeluaranRutin)
                {
                    throw new SeedException($"settings.daily_expense_platform: '{platform.Name}' harus berjenis pengeluaran_rutin.");
                }

                row.DailyExpensePlatformId = platform.Id;
            }

            if (settings.DailyIncomePlatform is not null)
            {
                var platform = Need(settings.DailyIncomePlatform, "settings.daily_income_platform");
                if (platform.Jenis is not (Jenis.Pemasukan or Jenis.PemasukanTambahan))
                {
                    throw new SeedException($"settings.daily_income_platform: '{platform.Name}' harus berjenis pemasukan.");
                }

                row.DailyIncomePlatformId = platform.Id;
            }
        }

        await db.SaveChangesAsync(ct);
    }

    private async Task UpsertDailyBudgetsAsync(List<SeedDailyBudget> seeds, CancellationToken ct)
    {
        var existing = (await db.DailyCategoryBudgets.ToListAsync(ct)).ToDictionary(b => (b.CategoryId, b.Bulan));
        foreach (var seed in seeds)
        {
            var category = FindCategory(seed.Category, seed.Kind, "daily_budgets[]");
            var bulan = ParseBoundedMonth(seed.Bulan, "daily_budgets[].bulan");
            if (seed.Nominal <= 0 || seed.Nominal > DailyRules.MaxNominal)
            {
                throw new SeedException($"daily_budgets[].nominal harus antara 1 dan {DailyRules.MaxNominal}.");
            }

            if (category.Kind != DailyKind.Expense)
            {
                throw new SeedException($"daily_budgets[]: kategori '{category.Name}' bukan kategori pengeluaran, budget hanya untuk pengeluaran.");
            }

            if (existing.TryGetValue((category.Id, bulan), out var budget))
            {
                budget.Nominal = seed.Nominal;
            }
            else
            {
                budget = new DailyCategoryBudget { UserId = _userId, CategoryId = category.Id, Bulan = bulan, Nominal = seed.Nominal };
                db.DailyCategoryBudgets.Add(budget);
                existing[(category.Id, bulan)] = budget;
            }
        }

        await db.SaveChangesAsync(ct);
    }

    private DailyCategory? ResolveTransactionCategory(SeedTransaction seed) =>
        seed.DailyCategory is null ? null : FindCategory(seed.DailyCategory, seed.DailyKind, "transactions[]");

    private DailyCategory FindCategory(string? name, string? kindText, string where)
    {
        var kind = ParseEnum<DailyKind>(kindText, $"{where}.kind");
        return _dailyCategories.GetValueOrDefault((kind, QueryParsing.NormalizeName(Require(name, $"{where}.category"))))
            ?? throw new SeedException($"{where}: kategori daily '{name}' tidak ada di daily_categories.");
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
        var links = await db.Settings.Select(s => new { s.DailyExpensePlatformId, s.DailyIncomePlatformId }).FirstOrDefaultAsync(ct);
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
                ? Planner.Domain.LivingCost.PaydayPeriod.MonthOf(tanggal, batasGaji)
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
            var dailyCategory = ResolveTransactionCategory(seed);
            if (dailyCategory is not null)
            {
                var linked = dailyCategory.Kind == DailyKind.Expense ? links?.DailyExpensePlatformId : links?.DailyIncomePlatformId;
                if (linked != platform.Id)
                {
                    throw new SeedException(
                        $"transactions[]: platform '{platform.Name}' bukan platform tertaut Daily untuk kategori '{dailyCategory.Name}'.");
                }
            }

            transaction.DailyCategoryId = dailyCategory?.Id;
            transaction.UpdatedAt = now;
        }

        await db.SaveChangesAsync(ct);
    }

    private async Task UpsertBalanceAdjustmentsAsync(List<SeedBalanceAdjustment> seeds, CancellationToken ct)
    {
        if (seeds.Count > BalanceAdjustmentRules.MaxPerUser)
        {
            throw new SeedException($"balance_adjustments maksimal {BalanceAdjustmentRules.MaxPerUser} baris.");
        }

        var existing = (await db.BalanceAdjustments.ToListAsync(ct)).ToDictionary(a => a.Id);
        var wanted = seeds.Select(s => Guid.TryParse(s.Id, out var g) ? g : Guid.Empty).Where(g => g != Guid.Empty).ToList();
        var foreign = (await db.BalanceAdjustments.IgnoreQueryFilters()
            .Where(a => a.UserId != _userId && wanted.Contains(a.Id)).Select(a => a.Id).ToListAsync(ct)).ToHashSet();
        var batasGaji = (await db.Settings.Select(s => (int?)s.TanggalBatasGaji).FirstOrDefaultAsync(ct)) ?? UserSettings.DefaultTanggalBatasGaji;
        var now = clock.Now;
        foreach (var seed in seeds)
        {
            var tanggal = ParseDate(seed.Tanggal, "balance_adjustments[].tanggal");
            if (tanggal < BalanceAdjustmentRules.MinDate || tanggal > BalanceAdjustmentRules.MaxDate)
            {
                throw new SeedException($"balance_adjustments[].tanggal {seed.Tanggal} di luar rentang yang diizinkan.");
            }

            if (seed.SaldoNyata is < -BalanceAdjustmentRules.MaxSaldo or > BalanceAdjustmentRules.MaxSaldo
                || seed.SaldoTercatat is < -BalanceAdjustmentRules.MaxSaldo or > BalanceAdjustmentRules.MaxSaldo)
            {
                throw new SeedException("balance_adjustments[].saldo_nyata/saldo_tercatat di luar rentang yang diizinkan.");
            }

            if (seed.Selisih != seed.SaldoNyata - seed.SaldoTercatat)
            {
                throw new SeedException("balance_adjustments[].selisih harus sama dengan saldo_nyata dikurangi saldo_tercatat.");
            }

            if (seed.Catatan is { } catatan && (catatan.Length > BalanceAdjustmentRules.MaxCatatan || TextSafety.ContainsHidden(catatan)))
            {
                throw new SeedException("balance_adjustments[].catatan terlalu panjang atau berisi karakter tak terlihat.");
            }

            var bulan = seed.BulanAnggaran is null
                ? Planner.Domain.LivingCost.PaydayPeriod.MonthOf(tanggal, batasGaji)
                : ParseBoundedMonth(seed.BulanAnggaran, "balance_adjustments[].bulan_anggaran");
            CheckBounds(bulan, "balance_adjustments[].bulan_anggaran");
            var createdAt = now;
            if (seed.CreatedAt is not null)
            {
                createdAt = DateTimeOffset.TryParse(seed.CreatedAt, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed)
                    ? parsed
                    : throw new SeedException($"balance_adjustments[].created_at '{seed.CreatedAt}' tidak valid.");
            }

            BalanceAdjustment? adjustment = null;
            if (Guid.TryParse(seed.Id, out var id))
            {
                if (foreign.Contains(id))
                {
                    id = DeriveId(id);
                }

                existing.TryGetValue(id, out adjustment);
                if (adjustment is null)
                {
                    adjustment = new BalanceAdjustment { Id = id, UserId = _userId };
                    db.BalanceAdjustments.Add(adjustment);
                    existing[id] = adjustment;
                }
            }
            else
            {
                adjustment = new BalanceAdjustment { UserId = _userId };
                db.BalanceAdjustments.Add(adjustment);
            }

            adjustment.Tanggal = tanggal;
            adjustment.SaldoNyata = seed.SaldoNyata;
            adjustment.SaldoTercatat = seed.SaldoTercatat;
            adjustment.Selisih = seed.Selisih;
            adjustment.BulanAnggaran = bulan;
            adjustment.Catatan = string.IsNullOrWhiteSpace(seed.Catatan) ? null : seed.Catatan.Trim();
            adjustment.CreatedAt = createdAt;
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

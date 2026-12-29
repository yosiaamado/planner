using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Application.Common;
using Planner.Domain.Common;
using Planner.Domain.Entities;

namespace Planner.Application.Platforms;

public sealed class PlatformService(IAppDbContext db, IAppClock clock, ICurrentUser currentUser, BudgetCycle cycle) : IApplicationService
{
    private const int RecentDays = 90;

    public async Task<IReadOnlyList<PlatformDto>> ListAsync(bool includeArchived, CancellationToken ct)
    {
        var platforms = await db.Platforms.AsNoTracking()
            .Where(p => includeArchived || p.IsActive)
            .ToListAsync(ct);
        var usage = await LoadUsageAsync(ct);
        return platforms
            .OrderBy(p => p.Jenis).ThenBy(p => p.SortOrder).ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .Select(p => ToDto(p, usage))
            .ToList();
    }

    public async Task<PlatformDto> CreateAsync(PlatformRequest request, CancellationToken ct)
    {
        var name = request.Name!.Trim();
        var aliases = CleanAliases(request.Aliases);
        await EnsureUniqueAsync(null, name, aliases, ct);

        var now = clock.Now;
        var sortOrder = request.SortOrder
            ?? (await db.Platforms.Select(p => (int?)p.SortOrder).MaxAsync(ct) ?? 0) + 1;
        var platform = new Platform
        {
            UserId = currentUser.UserId,
            Name = name,
            NameNormalized = QueryParsing.NormalizeName(name),
            Jenis = request.Jenis!.Value,
            Aliases = aliases,
            SortOrder = sortOrder,
            Warna = request.Warna,
            Catatan = request.Catatan,
            CreatedAt = now,
            UpdatedAt = now,
        };
        platform.SetJatuhTempo(request.TanggalJatuhTempo);
        db.Platforms.Add(platform);
        await SaveAsync(platform.Id, name, ct);
        return ToDto(platform, Usage.Empty);
    }

    public async Task<PlatformDto> UpdateAsync(Guid id, PlatformRequest request, CancellationToken ct)
    {
        var platform = await db.RequireAsync(id, ct);
        var name = request.Name!.Trim();
        var aliases = CleanAliases(request.Aliases);
        await EnsureUniqueAsync(id, name, aliases, ct);

        var jenis = request.Jenis!.Value;
        if (jenis != platform.Jenis)
        {
            await db.EnsureNotDailyLinkedAsync(id, "diubah jenisnya", ct);
        }

        if (jenis != platform.Jenis
            && await db.Loans.AnyAsync(l => l.PlatformCairId == id || l.PlatformCicilanId == id, ct))
        {
            throw new DomainException(ErrorCodes.PlatformJenisLocked, "Jenis platform tidak bisa diubah karena dipakai pinjaman.");
        }

        platform.Name = name;
        platform.NameNormalized = QueryParsing.NormalizeName(name);
        platform.Jenis = jenis;
        platform.Aliases = aliases;
        platform.Warna = request.Warna;
        platform.Catatan = request.Catatan;
        platform.SetJatuhTempo(request.TanggalJatuhTempo);
        platform.SortOrder = request.SortOrder ?? platform.SortOrder;
        platform.UpdatedAt = clock.Now;
        await SaveAsync(id, name, ct);
        return ToDto(platform, await LoadUsageAsync(ct));
    }

    public async Task<PlatformDto> SetArchivedAsync(Guid id, bool archived, CancellationToken ct)
    {
        var platform = await db.RequireAsync(id, ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (archived)
        {
            await db.EnsureNotDailyLinkedAsync(id, "diarsipkan", ct);
            var current = await cycle.CurrentMonthAsync(ct);
            if (await db.PlanItems.AnyAsync(i => i.PlatformId == id && i.Bulan >= current && i.LoanId != null, ct))
            {
                throw new DomainException(
                    ErrorCodes.PlatformInUse,
                    "Platform masih dipakai pinjaman yang berjalan. Selesaikan atau hapus pinjamannya dulu.");
            }

            var withRealisasi = await db.Transactions.Where(t => t.PlatformId == id && t.BulanAnggaran >= current)
                .Select(t => t.BulanAnggaran).Distinct().ToListAsync(ct);
            var items = await db.PlanItems
                .Where(i => i.PlatformId == id && i.Bulan >= current && i.LoanId == null && !withRealisasi.Contains(i.Bulan))
                .ToListAsync(ct);
            var months = items.Select(i => i.Bulan).ToHashSet();
            var checks = await db.PlanChecks.Where(c => c.PlatformId == id && months.Contains(c.Bulan)).ToListAsync(ct);
            db.PlanItems.RemoveRange(items);
            db.PlanChecks.RemoveRange(checks);
        }

        platform.IsActive = !archived;
        platform.UpdatedAt = clock.Now;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ToDto(platform, await LoadUsageAsync(ct));
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var platform = await db.RequireAsync(id, ct);
        await db.EnsureNotDailyLinkedAsync(id, "dihapus", ct);
        if ((await LoadUsageAsync(ct)).WithData.Contains(id))
        {
            throw new DomainException(ErrorCodes.PlatformInUse, "Platform masih punya rencana, transaksi, riwayat, atau pinjaman.");
        }

        db.Platforms.Remove(platform);
        await db.SaveChangesAsync(ct);
    }

    private static List<string> CleanAliases(List<string>? aliases) =>
        (aliases ?? []).Select(a => a.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    private async Task EnsureUniqueAsync(Guid? selfId, string name, List<string> aliases, CancellationToken ct)
    {
        var others = await db.Platforms.AsNoTracking()
            .Where(p => p.Id != selfId)
            .Select(p => new { p.Name, p.Aliases })
            .ToListAsync(ct);

        if (others.Any(o => string.Equals(o.Name, name, StringComparison.OrdinalIgnoreCase)
                            || o.Aliases.Contains(name, StringComparer.OrdinalIgnoreCase)))
        {
            throw new DomainException(ErrorCodes.PlatformNameTaken, $"Nama {name} sudah dipakai platform lain.");
        }

        foreach (var alias in aliases)
        {
            if (string.Equals(alias, name, StringComparison.OrdinalIgnoreCase)
                || others.Any(o => string.Equals(o.Name, alias, StringComparison.OrdinalIgnoreCase)
                                   || o.Aliases.Contains(alias, StringComparer.OrdinalIgnoreCase)))
            {
                throw new DomainException(
                    ErrorCodes.AliasTaken,
                    $"Alias {alias} sudah dipakai platform lain.",
                    new Dictionary<string, object?> { ["alias"] = alias });
            }
        }
    }

    private async Task SaveAsync(Guid id, string name, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // A concurrent insert can slip past EnsureUniqueAsync; the unique index then reports it.
            var lower = name.ToLowerInvariant();
            if (await db.Platforms.AsNoTracking().CountAsync(p => p.NameNormalized == lower && p.Id != id, ct) > 0)
            {
                throw new DomainException(ErrorCodes.PlatformNameTaken, $"Nama {name} sudah dipakai platform lain.");
            }

            throw;
        }
    }

    private async Task<Usage> LoadUsageAsync(CancellationToken ct)
    {
        var withData = new HashSet<Guid>();
        withData.UnionWith(await db.PlanItems.Select(i => i.PlatformId).Distinct().ToListAsync(ct));
        withData.UnionWith(await db.Transactions.Select(t => t.PlatformId).Distinct().ToListAsync(ct));
        withData.UnionWith(await db.LegacyItems.Select(i => i.PlatformId).Distinct().ToListAsync(ct));
        withData.UnionWith(await db.BillAdjustments.Select(a => a.PlatformId).Distinct().ToListAsync(ct));
        withData.UnionWith(await db.Loans.Select(l => l.PlatformCairId).Distinct().ToListAsync(ct));
        withData.UnionWith(await db.Loans.Select(l => l.PlatformCicilanId).Distinct().ToListAsync(ct));

        var since = clock.Today.AddDays(-RecentDays);
        var recent = await db.Transactions.Where(t => t.Tanggal >= since)
            .GroupBy(t => t.PlatformId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        return new Usage(withData, recent);
    }

    private static PlatformDto ToDto(Platform p, Usage usage) => new(
        p.Id, p.Name, p.Jenis, p.Aliases, p.IsActive, p.SortOrder, p.Warna, p.Catatan,
        usage.WithData.Contains(p.Id), usage.Recent.GetValueOrDefault(p.Id), p.TanggalJatuhTempo);

    private sealed record Usage(HashSet<Guid> WithData, Dictionary<Guid, int> Recent)
    {
        public static readonly Usage Empty = new([], []);
    }
}

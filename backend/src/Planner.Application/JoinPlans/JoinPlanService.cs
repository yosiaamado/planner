using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Application.Common;
using Planner.Application.Export;
using Planner.Application.Notifications;
using Planner.Domain.Common;
using Planner.Domain.Entities;
using Planner.Domain.JoinPlans;

namespace Planner.Application.JoinPlans;

public sealed class JoinPlanService(
    IAppDbContext db, IAppClock clock, ICurrentUser currentUser, JoinPlanAccess access, DisplayName displayName,
    NotificationWriter notifications, BudgetCycle cycle)
    : IApplicationService
{
    private const string UniqueViolationSqlState = "23505";

    public async Task<JoinPlanListDto> ListAsync(CancellationToken ct)
    {
        var active = (await access.ListActiveAsync(ct))
            .Select(r => new JoinPlanSummaryDto(
                r.Plan.Id,
                r.Plan.Nama,
                r.Plan.Emoji,
                r.Plan.Warna,
                r.Plan.Target,
                r.Plan.TargetTanggal,
                r.Total,
                JoinPlanMath.Persen(r.Total, r.Plan.Target),
                JoinPlanMath.Tercapai(r.Total, r.Plan.Target),
                r.SaldoSaya,
                r.Me.Peran,
                r.MemberCount))
            .ToList();
        var riwayat = (await access.ListEndedAsync(ct))
            .OrderByDescending(r => r.Member.LeftAt)
            .Select(r => new JoinPlanRiwayatDto(
                r.Nama, r.Emoji, r.Member.Status, DateOnly.FromDateTime(JakartaTime.ToLocal(r.Member.LeftAt!.Value).DateTime), r.TotalSetor, r.TotalTarik))
            .ToList();
        return new JoinPlanListDto(active, riwayat, JoinPlanRules.MaxAnggota);
    }

    public async Task<JoinPlanDetailDto> GetAsync(Guid id, CancellationToken ct) =>
        await BuildDetailAsync(await access.RequireMemberAsync(id, ct), ct);

    public async Task<JoinPlanDetailDto> CreateAsync(CreateJoinPlanRequest request, CancellationToken ct)
    {
        await displayName.EnsureAsync(request.NamaTampilan, ct);
        var now = clock.Now;
        var plan = new JoinPlan
        {
            OwnerUserId = currentUser.UserId,
            Nama = request.Nama!.Trim(),
            Target = request.Target!.Value,
            TargetTanggal = request.TargetTanggal,
            Emoji = Blank(request.Emoji),
            Warna = Blank(request.Warna),
            CreatedAt = now,
            UpdatedAt = now,
        };
        var owner = new JoinPlanMember
        {
            JoinPlanId = plan.Id,
            UserId = currentUser.UserId,
            Peran = JoinPlanPeran.Pemilik,
            Status = JoinPlanMemberStatus.Aktif,
            JoinedAt = now,
        };
        db.JoinPlans.Add(plan);
        db.JoinPlanMembers.Add(owner);
        await db.SaveChangesAsync(ct);
        return await GetAsync(plan.Id, ct);
    }

    public async Task<JoinPlanDetailDto> UpdateAsync(Guid id, UpdateJoinPlanRequest request, CancellationToken ct)
    {
        await RequireActiveMemberAsync(id, ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.LockJoinPlanAsync(id, ct);
        var ctx = await access.RequireMemberAsync(id, ct);
        JoinPlanAccess.RequireOwner(ctx);
        if (request.TargetTanggal is { } tanggal && tanggal != ctx.Plan.TargetTanggal && tanggal < clock.Today)
        {
            throw QueryParsing.Invalid("targetTanggal", JoinPlanRules.TanggalTargetLampau);
        }

        var plan = ctx.Plan;
        var nama = request.Nama!.Trim();
        var changes = new List<string>();
        if (nama != plan.Nama)
        {
            changes.Add($"nama menjadi {nama}");
        }

        if (request.Target!.Value != plan.Target)
        {
            changes.Add($"target {MarkdownFormat.Rupiah(request.Target.Value)}");
        }

        if (request.TargetTanggal != plan.TargetTanggal)
        {
            changes.Add(request.TargetTanggal is { } d ? $"tanggal target {MarkdownFormat.Date(d)}" : "tanggal target dihapus");
        }

        var oldTarget = plan.Target;
        var oldLabel = NotificationTexts.PlanLabel(plan);
        plan.Nama = nama;
        plan.Target = request.Target!.Value;
        plan.TargetTanggal = request.TargetTanggal;
        plan.Emoji = Blank(request.Emoji);
        plan.Warna = Blank(request.Warna);
        plan.UpdatedAt = clock.Now;

        if (changes.Count > 0)
        {
            var members = await access.ActiveMembersTrackedAsync(ctx, ct);
            var owner = await access.DisplayNameOfUserAsync(currentUser.UserId, ct);
            foreach (var member in members.Where(m => m.UserId != currentUser.UserId))
            {
                notifications.Add(NotificationTexts.Diubah(member.UserId, plan, oldLabel, owner, changes));
            }

            if (plan.Target != oldTarget)
            {
                var total = await access.PlanTotalAsync(ctx, ct);
                if (!JoinPlanMath.Tercapai(total, oldTarget) && JoinPlanMath.Tercapai(total, plan.Target))
                {
                    foreach (var member in members)
                    {
                        notifications.Add(NotificationTexts.Tercapai(member.UserId, plan));
                    }
                }
            }
        }

        await db.SaveChangesAsync(ct);
        await notifications.TrimAsync(ct);
        await tx.CommitAsync(ct);
        return await BuildDetailAsync(ctx, ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        await RequireActiveMemberAsync(id, ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.LockJoinPlanAsync(id, ct);
        var ctx = await access.RequireMemberAsync(id, ct);
        JoinPlanAccess.RequireOwner(ctx);
        var now = clock.Now;
        var balances = await access.BalancesByMemberAsync(ctx, ct);
        var owner = await access.DisplayNameOfUserAsync(currentUser.UserId, ct);
        foreach (var member in await access.ActiveMembersTrackedAsync(ctx, ct))
        {
            var returned = await AddReturnAsync(member, balances.GetValueOrDefault(member.Id), JoinPlanRules.DikembalikanDihapus, ct);
            member.Status = JoinPlanMemberStatus.RencanaDihapus;
            member.LeftAt = now;
            if (member.UserId != currentUser.UserId)
            {
                notifications.Add(NotificationTexts.Dihapus(member.UserId, ctx.Plan, owner, returned));
            }
        }

        await db.JoinPlanInvites.Where(i => i.JoinPlanId == id && i.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.RevokedAt, now), ct);
        ctx.Plan.DeletedAt = now;
        ctx.Plan.UpdatedAt = now;
        await db.SaveChangesAsync(ct);
        await notifications.TrimAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task<(JoinPlanEntryDto Entry, bool Created)> CreateEntryAsync(
        Guid planId, CreateJoinPlanEntryRequest request, CancellationToken ct)
    {
        await RequireActiveMemberAsync(planId, ct);
        var key = request.IdempotencyKey!.Value;
        try
        {
            return await InsertEntryAsync(planId, request, key, ct);
        }
        catch (DbUpdateException e) when (e.InnerException is DbException { SqlState: UniqueViolationSqlState })
        {
            var existing = await db.JoinPlanEntries.AsNoTracking().FirstOrDefaultAsync(x => x.IdempotencyKey == key, ct);
            if (existing is null)
            {
                throw;
            }

            if (existing.JoinPlanId != planId)
            {
                throw QueryParsing.Invalid("idempotencyKey", "Permintaan tidak valid. Muat ulang halaman.");
            }

            return (await OwnEntryDtoAsync(existing, existing.MemberId, ct), false);
        }
    }

    public async Task DeleteEntryAsync(Guid planId, Guid entryId, CancellationToken ct)
    {
        await RequireActiveMemberAsync(planId, ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.LockJoinPlanAsync(planId, ct);
        var ctx = await access.RequireMemberAsync(planId, ct);
        var memberId = ctx.Me.Id;
        var entry = await db.JoinPlanEntries.FirstOrDefaultAsync(
            e => e.Id == entryId && e.JoinPlanId == planId && e.MemberId == memberId, ct) ?? throw new NotFoundException();
        if (entry.Sistem)
        {
            throw new DomainException(ErrorCodes.JoinPlanEntrySystem, "Catatan sistem tidak bisa dihapus.");
        }

        var remaining = (await OwnMemberEntriesAsync(memberId, ct)).Where(e => e.Id != entryId).Select(e => (e.Tipe, e.Nominal));
        if (!JoinPlanMath.RunningBalanceStaysNonNegative(remaining))
        {
            throw new DomainException(
                ErrorCodes.JoinPlanBalanceNegative, "Tidak bisa dihapus: saldo kamu di Join Plan ini akan minus.");
        }

        db.JoinPlanEntries.Remove(entry);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task<LeaveResultDto> LeaveAsync(Guid planId, CancellationToken ct)
    {
        await RequireActiveMemberAsync(planId, ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.LockJoinPlanAsync(planId, ct);
        var ctx = await access.RequireMemberAsync(planId, ct);
        if (ctx.Me.Peran == JoinPlanPeran.Pemilik)
        {
            throw OwnerCannotLeave();
        }

        var saldo = (await access.BalancesByMemberAsync(ctx, ct)).GetValueOrDefault(ctx.Me.Id);
        var returned = await AddReturnAsync(ctx.Me, saldo, JoinPlanRules.DikembalikanKeluar, ct);
        ctx.Me.Status = JoinPlanMemberStatus.Keluar;
        ctx.Me.LeftAt = clock.Now;
        var leaver = await access.DisplayNameOfUserAsync(currentUser.UserId, ct);
        foreach (var member in (await access.ActiveMembersTrackedAsync(ctx, ct)).Where(m => m.UserId != currentUser.UserId))
        {
            notifications.Add(NotificationTexts.Keluar(member.UserId, ctx.Plan, leaver));
        }

        await db.SaveChangesAsync(ct);
        await notifications.TrimAsync(ct);
        await tx.CommitAsync(ct);
        return new LeaveResultDto(returned);
    }

    public async Task<LeaveResultDto> RemoveMemberAsync(Guid planId, Guid memberId, CancellationToken ct)
    {
        await RequireActiveMemberAsync(planId, ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.LockJoinPlanAsync(planId, ct);
        var ctx = await access.RequireMemberAsync(planId, ct);
        JoinPlanAccess.RequireOwner(ctx);
        var target = await access.ActiveMemberByIdTrackedAsync(ctx, memberId, ct) ?? throw new NotFoundException();
        if (target.Id == ctx.Me.Id)
        {
            throw OwnerCannotLeave();
        }

        var saldo = (await access.BalancesByMemberAsync(ctx, ct)).GetValueOrDefault(target.Id);
        var returned = await AddReturnAsync(target, saldo, JoinPlanRules.DikembalikanDikeluarkan, ct);
        target.Status = JoinPlanMemberStatus.Dikeluarkan;
        target.LeftAt = clock.Now;
        await access.RemoveInvitedEmailOfUserAsync(planId, target.UserId, ct);
        var removedName = await access.DisplayNameOfUserAsync(target.UserId, ct);
        notifications.Add(NotificationTexts.DikeluarkanSelf(target.UserId, ctx.Plan, returned));
        foreach (var member in (await access.ActiveMembersTrackedAsync(ctx, ct)).Where(m => m.UserId != currentUser.UserId && m.UserId != target.UserId))
        {
            notifications.Add(NotificationTexts.DikeluarkanOther(member.UserId, ctx.Plan, removedName));
        }

        await db.SaveChangesAsync(ct);
        await notifications.TrimAsync(ct);
        await tx.CommitAsync(ct);
        return new LeaveResultDto(returned);
    }

    private async Task<(JoinPlanEntryDto Entry, bool Created)> InsertEntryAsync(
        Guid planId, CreateJoinPlanEntryRequest request, Guid key, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.LockJoinPlanAsync(planId, ct);
        var ctx = await access.RequireMemberAsync(planId, ct);
        var existing = await db.JoinPlanEntries.AsNoTracking().FirstOrDefaultAsync(e => e.IdempotencyKey == key, ct);
        if (existing is not null)
        {
            if (existing.JoinPlanId != planId)
            {
                throw QueryParsing.Invalid("idempotencyKey", "Permintaan tidak valid. Muat ulang halaman.");
            }

            return (await OwnEntryDtoAsync(existing, existing.MemberId, ct), false);
        }

        var nominal = request.Nominal!.Value;
        var tipe = request.Tipe!.Value;
        if (tipe == SavingsTipe.Tarik)
        {
            var saldo = (await OwnMemberEntriesAsync(ctx.Me.Id, ct)).Sum(e => e.Tipe == SavingsTipe.Setor ? e.Nominal : -e.Nominal);
            if (saldo < nominal)
            {
                var tersedia = Math.Max(0, saldo);
                throw new DomainException(
                    ErrorCodes.JoinPlanInsufficient,
                    $"Saldo kamu di Join Plan ini tidak cukup. Maksimal penarikan {MarkdownFormat.Rupiah(tersedia)}.",
                    new Dictionary<string, object?> { ["saldoTersedia"] = tersedia });
            }
        }

        var today = clock.Today;
        var entry = new JoinPlanEntry
        {
            UserId = currentUser.UserId,
            JoinPlanId = planId,
            MemberId = ctx.Me.Id,
            Tanggal = today,
            BulanAnggaran = await cycle.MonthOfAsync(today, ct),
            Tipe = tipe,
            Nominal = nominal,
            Keterangan = string.IsNullOrWhiteSpace(request.Keterangan) ? null : request.Keterangan.Trim(),
            Sistem = false,
            IdempotencyKey = key,
            CreatedAt = clock.Now,
        };
        var totalBefore = tipe == SavingsTipe.Setor ? await access.PlanTotalAsync(ctx, ct) : 0;
        db.JoinPlanEntries.Add(entry);
        var members = await access.ActiveMembersTrackedAsync(ctx, ct);
        var actor = await access.DisplayNameOfUserAsync(currentUser.UserId, ct);
        foreach (var member in members.Where(m => m.UserId != currentUser.UserId))
        {
            notifications.Add(NotificationTexts.Entry(member.UserId, ctx.Plan, actor, tipe, nominal));
        }

        if (tipe == SavingsTipe.Setor && !JoinPlanMath.Tercapai(totalBefore, ctx.Plan.Target) && JoinPlanMath.Tercapai(totalBefore + nominal, ctx.Plan.Target))
        {
            foreach (var member in members)
            {
                notifications.Add(NotificationTexts.Tercapai(member.UserId, ctx.Plan));
            }
        }

        await db.SaveChangesAsync(ct);
        await notifications.TrimAsync(ct);
        await tx.CommitAsync(ct);
        return (await OwnEntryDtoAsync(entry, ctx.Me.Id, ct), true);
    }

    private async Task<JoinPlanDetailDto> BuildDetailAsync(JoinPlanContext ctx, CancellationToken ct)
    {
        var members = await access.MembersAsync(ctx, ct);
        var entries = await access.PlanEntriesAsync(ctx, ct);
        var names = members.ToDictionary(m => m.Member.Id, m => m.Nama);
        var byMember = entries.GroupBy(e => e.MemberId).ToDictionary(
            g => g.Key,
            g => (Setor: g.Where(e => e.Tipe == SavingsTipe.Setor).Sum(e => e.Nominal), Tarik: g.Where(e => e.Tipe == SavingsTipe.Tarik).Sum(e => e.Nominal)));

        var anggota = members
            .Where(m => m.Member.Status == JoinPlanMemberStatus.Aktif || byMember.ContainsKey(m.Member.Id))
            .OrderBy(m => m.Member.Status != JoinPlanMemberStatus.Aktif ? 2 : m.Member.Peran == JoinPlanPeran.Pemilik ? 0 : 1)
            .ThenBy(m => m.Member.JoinedAt)
            .ThenBy(m => m.Member.Id)
            .Select(m =>
            {
                var (setor, tarik) = byMember.GetValueOrDefault(m.Member.Id);
                return new JoinPlanMemberDto(
                    m.Member.Id,
                    m.Nama,
                    m.Member.Peran,
                    m.Member.Status is JoinPlanMemberStatus.Aktif or JoinPlanMemberStatus.Keluar or JoinPlanMemberStatus.Dikeluarkan
                        ? m.Member.Status
                        : JoinPlanMemberStatus.Keluar,
                    setor - tarik,
                    setor,
                    tarik,
                    DateOnly.FromDateTime(JakartaTime.ToLocal(m.Member.JoinedAt).DateTime),
                    m.Member.Id == ctx.Me.Id);
            })
            .ToList();

        var riwayat = entries.Select(e =>
            {
                var mine = e.UserId == currentUser.UserId;
                return new JoinPlanEntryDto(
                    e.Id,
                    e.MemberId,
                    names.GetValueOrDefault(e.MemberId) ?? JoinPlanAccess.DisplayNameOf(null),
                    e.Tipe,
                    e.Nominal,
                    e.Tanggal,
                    mine ? e.Keterangan : null,
                    e.Sistem,
                    mine,
                    mine && !e.Sistem && e.MemberId == ctx.Me.Id,
                    JakartaTime.ToLocal(e.CreatedAt));
            })
            .ToList();

        var total = entries.Sum(e => e.Tipe == SavingsTipe.Setor ? e.Nominal : -e.Nominal);
        var saldoSaya = byMember.TryGetValue(ctx.Me.Id, out var mineTotals) ? mineTotals.Setor - mineTotals.Tarik : 0;
        var plan = ctx.Plan;
        return new JoinPlanDetailDto(
            plan.Id,
            plan.Nama,
            plan.Emoji,
            plan.Warna,
            plan.Target,
            plan.TargetTanggal,
            total,
            JoinPlanMath.Persen(total, plan.Target),
            JoinPlanMath.Tercapai(total, plan.Target),
            saldoSaya,
            ctx.Me.Peran,
            ctx.Me.Id,
            members.Count(m => m.Member.Status == JoinPlanMemberStatus.Aktif),
            JoinPlanRules.MaxAnggota,
            anggota,
            riwayat);
    }

    private async Task RequireActiveMemberAsync(Guid planId, CancellationToken ct)
    {
        if (await access.ActiveMembershipAsync(planId, ct) is null)
        {
            throw new NotFoundException();
        }
    }

    private async Task<List<JoinPlanEntry>> OwnMemberEntriesAsync(Guid memberId, CancellationToken ct) =>
        await db.JoinPlanEntries.AsNoTracking()
            .Where(e => e.MemberId == memberId)
            .OrderBy(e => e.CreatedAt).ThenBy(e => e.Id)
            .ToListAsync(ct);

    private async Task<JoinPlanEntryDto> OwnEntryDtoAsync(JoinPlanEntry e, Guid memberId, CancellationToken ct)
    {
        var userId = currentUser.UserId;
        var name = await db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => u.Name).FirstOrDefaultAsync(ct);
        return new JoinPlanEntryDto(
            e.Id, memberId, JoinPlanAccess.DisplayNameOf(name), e.Tipe, e.Nominal, e.Tanggal, e.Keterangan, e.Sistem, true, !e.Sistem,
            JakartaTime.ToLocal(e.CreatedAt));
    }

    // Returns the amount handed back to the member's saldo utama (0 when there is nothing to return).
    private async Task<long> AddReturnAsync(JoinPlanMember member, long saldo, string keterangan, CancellationToken ct)
    {
        if (saldo <= 0)
        {
            return 0;
        }

        var today = clock.Today;
        db.JoinPlanEntries.Add(new JoinPlanEntry
        {
            UserId = member.UserId,
            JoinPlanId = member.JoinPlanId,
            MemberId = member.Id,
            Tanggal = today,
            BulanAnggaran = await cycle.CurrentMonthOfUserAsync(member.UserId, ct),
            Tipe = SavingsTipe.Tarik,
            Nominal = saldo,
            Keterangan = keterangan,
            Sistem = true,
            CreatedAt = clock.Now,
        });
        return saldo;
    }

    private static DomainException OwnerCannotLeave() => new(
        ErrorCodes.JoinPlanOwnerCannotLeave, "Pemilik tidak bisa keluar. Hapus Join Plan jika sudah tidak dipakai.");

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Application.Common;
using Planner.Domain.Common;
using Planner.Domain.Entities;
using Planner.Domain.JoinPlans;

namespace Planner.Application.JoinPlans;

public sealed record JoinPlanContext(JoinPlan Plan, JoinPlanMember Me);

public sealed record JoinPlanMemberRow(JoinPlanMember Member, string Nama);

public sealed record JoinPlanActiveRow(JoinPlan Plan, JoinPlanMember Me, int MemberCount, long Total, long SaldoSaya);

public sealed record JoinPlanEndedRow(JoinPlanMember Member, string Nama, string? Emoji, long TotalSetor, long TotalTarik);

// The only code allowed to read plan, member and invite rows by plan id or code, or to bypass the per-user entry filter.
// Every cross-user read first proves the caller's active membership.
public sealed class JoinPlanAccess(IAppDbContext db, ICurrentUser currentUser, IAppClock clock) : IApplicationService
{
    public static string DisplayNameOf(string? name) => string.IsNullOrWhiteSpace(name) ? "Anggota" : name.Trim();

    public static void RequireOwner(JoinPlanContext ctx)
    {
        if (ctx.Me.Peran != JoinPlanPeran.Pemilik)
        {
            throw new DomainException(ErrorCodes.JoinPlanForbidden, "Hanya pemilik Join Plan yang bisa melakukan ini.");
        }
    }

    public async Task<JoinPlanContext> RequireMemberAsync(Guid planId, CancellationToken ct)
    {
        var userId = currentUser.UserId;
        var me = await db.JoinPlanMembers.FirstOrDefaultAsync(
            m => m.JoinPlanId == planId && m.UserId == userId && m.Status == JoinPlanMemberStatus.Aktif, ct);
        var plan = me is null ? null : await db.JoinPlans.FirstOrDefaultAsync(p => p.Id == planId && p.DeletedAt == null, ct);
        return me is null || plan is null ? throw new NotFoundException() : new JoinPlanContext(plan, me);
    }

    public async Task<JoinPlanMember?> ActiveMembershipAsync(Guid planId, CancellationToken ct)
    {
        var userId = currentUser.UserId;
        return await (from m in db.JoinPlanMembers.AsNoTracking()
                      join p in db.JoinPlans.AsNoTracking() on m.JoinPlanId equals p.Id
                      where m.JoinPlanId == planId && m.UserId == userId && m.Status == JoinPlanMemberStatus.Aktif && p.DeletedAt == null
                      select m).FirstOrDefaultAsync(ct);
    }

    public Task<int> ActiveMemberCountAsync(Guid planId, CancellationToken ct) =>
        db.JoinPlanMembers.AsNoTracking().CountAsync(m => m.JoinPlanId == planId && m.Status == JoinPlanMemberStatus.Aktif, ct);

    public async Task<IReadOnlyList<JoinPlanEntry>> PlanEntriesAsync(JoinPlanContext ctx, CancellationToken ct)
    {
        var planId = ctx.Plan.Id;
        return await db.JoinPlanEntries.IgnoreQueryFilters().AsNoTracking()
            .Where(e => e.JoinPlanId == planId)
            .OrderByDescending(e => e.CreatedAt).ThenByDescending(e => e.Id)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyDictionary<Guid, long>> BalancesByMemberAsync(JoinPlanContext ctx, CancellationToken ct)
    {
        var planId = ctx.Plan.Id;
        var rows = await db.JoinPlanEntries.IgnoreQueryFilters().AsNoTracking()
            .Where(e => e.JoinPlanId == planId)
            .GroupBy(e => e.MemberId)
            .Select(g => new { MemberId = g.Key, Saldo = g.Sum(e => e.Tipe == SavingsTipe.Setor ? e.Nominal : -e.Nominal) })
            .ToListAsync(ct);
        return rows.ToDictionary(r => r.MemberId, r => r.Saldo);
    }

    public async Task<IReadOnlyList<JoinPlanMemberRow>> MembersAsync(JoinPlanContext ctx, CancellationToken ct)
    {
        var planId = ctx.Plan.Id;
        var rows = await (from m in db.JoinPlanMembers.AsNoTracking()
                          join u in db.Users.AsNoTracking() on m.UserId equals u.Id
                          where m.JoinPlanId == planId
                          select new { Member = m, u.Name })
            .ToListAsync(ct);
        return rows.Select(r => new JoinPlanMemberRow(r.Member, DisplayNameOf(r.Name))).ToList();
    }

    public async Task<List<JoinPlanMember>> ActiveMembersTrackedAsync(JoinPlanContext ctx, CancellationToken ct)
    {
        var planId = ctx.Plan.Id;
        return await db.JoinPlanMembers
            .Where(m => m.JoinPlanId == planId && m.Status == JoinPlanMemberStatus.Aktif)
            .ToListAsync(ct);
    }

    public async Task<JoinPlanMember?> ActiveMemberByIdTrackedAsync(JoinPlanContext ctx, Guid memberId, CancellationToken ct)
    {
        var planId = ctx.Plan.Id;
        return await db.JoinPlanMembers.FirstOrDefaultAsync(
            m => m.Id == memberId && m.JoinPlanId == planId && m.Status == JoinPlanMemberStatus.Aktif, ct);
    }

    public async Task<IReadOnlyList<JoinPlanActiveRow>> ListActiveAsync(CancellationToken ct)
    {
        var userId = currentUser.UserId;
        var mine = await (from m in db.JoinPlanMembers.AsNoTracking()
                          join p in db.JoinPlans.AsNoTracking() on m.JoinPlanId equals p.Id
                          where m.UserId == userId && m.Status == JoinPlanMemberStatus.Aktif && p.DeletedAt == null
                          orderby m.JoinedAt descending, m.Id descending
                          select new { Member = m, Plan = p })
            .ToListAsync(ct);
        var planIds = mine.Select(x => x.Plan.Id).ToList();
        var counts = await db.JoinPlanMembers.AsNoTracking()
            .Where(m => planIds.Contains(m.JoinPlanId) && m.Status == JoinPlanMemberStatus.Aktif)
            .GroupBy(m => m.JoinPlanId)
            .Select(g => new { PlanId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.PlanId, x => x.Count, ct);
        var totals = await db.JoinPlanEntries.IgnoreQueryFilters().AsNoTracking()
            .Where(e => planIds.Contains(e.JoinPlanId))
            .GroupBy(e => e.JoinPlanId)
            .Select(g => new { PlanId = g.Key, Total = g.Sum(e => e.Tipe == SavingsTipe.Setor ? e.Nominal : -e.Nominal) })
            .ToDictionaryAsync(x => x.PlanId, x => x.Total, ct);
        var own = await db.JoinPlanEntries.AsNoTracking()
            .Where(e => planIds.Contains(e.JoinPlanId))
            .GroupBy(e => e.MemberId)
            .Select(g => new { MemberId = g.Key, Saldo = g.Sum(e => e.Tipe == SavingsTipe.Setor ? e.Nominal : -e.Nominal) })
            .ToDictionaryAsync(x => x.MemberId, x => x.Saldo, ct);
        return mine.Select(x => new JoinPlanActiveRow(
                x.Plan,
                x.Member,
                counts.GetValueOrDefault(x.Plan.Id),
                totals.GetValueOrDefault(x.Plan.Id),
                own.GetValueOrDefault(x.Member.Id)))
            .ToList();
    }

    public async Task<IReadOnlyList<JoinPlanEndedRow>> ListEndedAsync(CancellationToken ct)
    {
        var userId = currentUser.UserId;
        var ended = await (from m in db.JoinPlanMembers.AsNoTracking()
                           join p in db.JoinPlans.AsNoTracking() on m.JoinPlanId equals p.Id
                           where m.UserId == userId && m.Status != JoinPlanMemberStatus.Aktif
                           select new { Member = m, p.Nama, p.Emoji })
            .ToListAsync(ct);
        var memberIds = ended.Select(x => x.Member.Id).ToList();
        var totals = await db.JoinPlanEntries.AsNoTracking()
            .Where(e => memberIds.Contains(e.MemberId))
            .GroupBy(e => e.MemberId)
            .Select(g => new
            {
                MemberId = g.Key,
                Setor = g.Sum(e => e.Tipe == SavingsTipe.Setor ? e.Nominal : 0),
                Tarik = g.Sum(e => e.Tipe == SavingsTipe.Tarik ? e.Nominal : 0),
            })
            .ToDictionaryAsync(x => x.MemberId, ct);
        return ended
            .Where(x => totals.ContainsKey(x.Member.Id))
            .Select(x => new JoinPlanEndedRow(x.Member, x.Nama, x.Emoji, totals[x.Member.Id].Setor, totals[x.Member.Id].Tarik))
            .ToList();
    }

    public async Task<IReadOnlyDictionary<Guid, JoinPlan>> PlansForOwnEntriesAsync(CancellationToken ct)
    {
        var planIds = await db.JoinPlanEntries.AsNoTracking().Select(e => e.JoinPlanId).Distinct().ToListAsync(ct);
        return await db.JoinPlans.AsNoTracking().Where(p => planIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
    }

    public async Task<IReadOnlyDictionary<Guid, string>> PlanNamesForOwnEntriesAsync(CancellationToken ct) =>
        (await PlansForOwnEntriesAsync(ct)).ToDictionary(p => p.Key, p => p.Value.Nama);

    public async Task<JoinPlanInvite?> ActiveInviteAsync(JoinPlanContext ctx, CancellationToken ct)
    {
        var planId = ctx.Plan.Id;
        var now = clock.Now;
        return await db.JoinPlanInvites.AsNoTracking()
            .Where(i => i.JoinPlanId == planId && i.RevokedAt == null && i.ExpiresAt > now)
            .OrderByDescending(i => i.CreatedAt)
            .FirstOrDefaultAsync(ct);
    }

    public Task<bool> KodeTakenAsync(string kode, CancellationToken ct) =>
        db.JoinPlanInvites.AnyAsync(i => i.Kode == kode && i.RevokedAt == null, ct);

    public async Task<(JoinPlan Plan, JoinPlanInvite Invite)?> FindActiveInviteAsync(string kode, CancellationToken ct)
    {
        var normalized = JoinCode.Normalize(kode);
        if (normalized is null || !JoinCode.IsWellFormed(normalized))
        {
            return null;
        }

        var now = clock.Now;
        var row = await (from i in db.JoinPlanInvites.AsNoTracking()
                         join p in db.JoinPlans.AsNoTracking() on i.JoinPlanId equals p.Id
                         where i.Kode == normalized && i.RevokedAt == null && i.ExpiresAt > now && p.DeletedAt == null
                         select new { Plan = p, Invite = i })
            .FirstOrDefaultAsync(ct);
        return row is null ? null : (row.Plan, row.Invite);
    }
}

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

    public Task<bool> CallerInvitedAsync(Guid planId, CancellationToken ct)
    {
        var userId = currentUser.UserId;
        return (from u in db.Users.AsNoTracking()
                join e in db.JoinPlanInvitedEmails.AsNoTracking() on u.EmailNormalized equals e.Email
                where u.Id == userId && e.JoinPlanId == planId
                select e.Id).AnyAsync(ct);
    }

    public async Task<IReadOnlyList<JoinPlanEmailDto>> InvitedEmailsAsync(JoinPlanContext ctx, CancellationToken ct)
    {
        var planId = ctx.Plan.Id;
        var rows = await db.JoinPlanInvitedEmails.AsNoTracking()
            .Where(e => e.JoinPlanId == planId)
            .OrderBy(e => e.CreatedAt).ThenBy(e => e.Id)
            .ToListAsync(ct);
        var joined = await (from m in db.JoinPlanMembers.AsNoTracking()
                            join u in db.Users.AsNoTracking() on m.UserId equals u.Id
                            where m.JoinPlanId == planId && m.Status == JoinPlanMemberStatus.Aktif
                            select u.EmailNormalized)
            .ToListAsync(ct);
        var joinedSet = joined.ToHashSet(StringComparer.Ordinal);
        return rows.Select(e => ToEmailDto(e, joinedSet.Contains(e.Email))).ToList();
    }

    public async Task<JoinPlanEmailDto?> InvitedEmailAsync(JoinPlanContext ctx, string email, CancellationToken ct)
    {
        var planId = ctx.Plan.Id;
        var row = await db.JoinPlanInvitedEmails.AsNoTracking().FirstOrDefaultAsync(e => e.JoinPlanId == planId && e.Email == email, ct);
        return row is null ? null : ToEmailDto(row, await EmailJoinedAsync(planId, email, ct));
    }

    public Task<int> InvitedEmailCountAsync(JoinPlanContext ctx, CancellationToken ct)
    {
        var planId = ctx.Plan.Id;
        return db.JoinPlanInvitedEmails.AsNoTracking().CountAsync(e => e.JoinPlanId == planId, ct);
    }

    public async Task<JoinPlanEmailDto> AddInvitedEmailAsync(JoinPlanContext ctx, string email, CancellationToken ct)
    {
        var row = new JoinPlanInvitedEmail { JoinPlanId = ctx.Plan.Id, Email = email, CreatedAt = clock.Now };
        db.JoinPlanInvitedEmails.Add(row);
        await db.SaveChangesAsync(ct);
        return ToEmailDto(row, await EmailJoinedAsync(ctx.Plan.Id, email, ct));
    }

    public async Task<bool> RemoveInvitedEmailAsync(JoinPlanContext ctx, Guid emailId, CancellationToken ct)
    {
        var planId = ctx.Plan.Id;
        return await db.JoinPlanInvitedEmails.Where(e => e.Id == emailId && e.JoinPlanId == planId).ExecuteDeleteAsync(ct) > 0;
    }

    public Task<int> RemoveInvitedEmailOfUserAsync(Guid planId, Guid userId, CancellationToken ct) =>
        db.JoinPlanInvitedEmails
            .Where(e => e.JoinPlanId == planId && db.Users.Any(u => u.Id == userId && u.EmailNormalized == e.Email))
            .ExecuteDeleteAsync(ct);

    private Task<bool> EmailJoinedAsync(Guid planId, string email, CancellationToken ct) =>
        (from m in db.JoinPlanMembers.AsNoTracking()
         join u in db.Users.AsNoTracking() on m.UserId equals u.Id
         where m.JoinPlanId == planId && m.Status == JoinPlanMemberStatus.Aktif && u.EmailNormalized == email
         select m.Id).AnyAsync(ct);

    private static JoinPlanEmailDto ToEmailDto(JoinPlanInvitedEmail e, bool joined) => new(
        e.Id,
        e.Email,
        joined ? JoinPlanEmailStatus.Bergabung : JoinPlanEmailStatus.Menunggu,
        JakartaTime.ToLocal(e.CreatedAt));

    public async Task<string> DisplayNameOfUserAsync(Guid userId, CancellationToken ct)
    {
        // Tracked read so a name set earlier in the same unit of work (DisplayName.EnsureAsync) is seen.
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
        return DisplayNameOf(user?.Name);
    }

    public Task<Guid?> UserIdByEmailAsync(string normalizedEmail, CancellationToken ct) =>
        db.Users.AsNoTracking().Where(u => u.EmailNormalized == normalizedEmail).Select(u => (Guid?)u.Id).FirstOrDefaultAsync(ct);

    public async Task<bool> IsActiveMemberAsync(Guid planId, Guid userId, CancellationToken ct) =>
        await db.JoinPlanMembers.AsNoTracking().AnyAsync(m => m.JoinPlanId == planId && m.UserId == userId && m.Status == JoinPlanMemberStatus.Aktif, ct);

    public async Task<List<Guid>> ActiveMemberUserIdsAsync(Guid planId, CancellationToken ct) =>
        await db.JoinPlanMembers.AsNoTracking()
            .Where(m => m.JoinPlanId == planId && m.Status == JoinPlanMemberStatus.Aktif)
            .Select(m => m.UserId)
            .ToListAsync(ct);

    public async Task<long> PlanTotalAsync(JoinPlanContext ctx, CancellationToken ct) =>
        (await BalancesByMemberAsync(ctx, ct)).Values.Sum();

    public async Task<IReadOnlyList<(JoinPlan Plan, string Owner)>> PlansListingEmailAsync(string normalizedEmail, CancellationToken ct)
    {
        var rows = await (from e in db.JoinPlanInvitedEmails.AsNoTracking()
                          join p in db.JoinPlans.AsNoTracking() on e.JoinPlanId equals p.Id
                          join o in db.Users.AsNoTracking() on p.OwnerUserId equals o.Id
                          where e.Email == normalizedEmail && p.DeletedAt == null
                          orderby p.CreatedAt descending
                          select new { Plan = p, o.Name })
            .Take(Notifications.NotificationWriter.MaxPerUser)
            .ToListAsync(ct);
        return rows.Select(r => (r.Plan, DisplayNameOf(r.Name))).ToList();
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

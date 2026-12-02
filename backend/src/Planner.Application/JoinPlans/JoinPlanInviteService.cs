using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Planner.Application.Abstractions;
using Planner.Application.Common;
using Planner.Domain.Common;
using Planner.Domain.Entities;
using Planner.Domain.JoinPlans;

namespace Planner.Application.JoinPlans;

public sealed class JoinPlanInviteService(
    IAppDbContext db, IAppClock clock, ICurrentUser currentUser, JoinPlanAccess access, DisplayName displayName)
    : IApplicationService
{
    private const string UniqueViolationSqlState = "23505";
    private const int MaxCodeAttempts = 5;
    private const string InvalidDetail = "Kode undangan tidak valid atau sudah tidak berlaku.";

    public async Task<JoinPlanInviteEnvelope> GetAsync(Guid planId, CancellationToken ct)
    {
        var ctx = await access.RequireMemberAsync(planId, ct);
        JoinPlanAccess.RequireOwner(ctx);
        var invite = await access.ActiveInviteAsync(ctx, ct);
        return new JoinPlanInviteEnvelope(invite is null ? null : ToDto(invite));
    }

    public async Task<JoinPlanInviteEnvelope> CreateAsync(Guid planId, CancellationToken ct)
    {
        if (await access.ActiveMembershipAsync(planId, ct) is null)
        {
            throw new NotFoundException();
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.LockJoinPlanAsync(planId, ct);
        var ctx = await access.RequireMemberAsync(planId, ct);
        JoinPlanAccess.RequireOwner(ctx);
        var now = clock.Now;
        await RevokeActiveAsync(planId, now, ct);

        string? kode = null;
        for (var attempt = 0; attempt < MaxCodeAttempts && kode is null; attempt++)
        {
            var candidate = JoinCode.Generate();
            if (!await access.KodeTakenAsync(candidate, ct))
            {
                kode = candidate;
            }
        }

        var invite = new JoinPlanInvite
        {
            JoinPlanId = planId,
            Kode = kode ?? throw new InvalidOperationException("Tidak bisa membuat kode undangan unik."),
            CreatedByUserId = currentUser.UserId,
            CreatedAt = now,
            ExpiresAt = now.AddDays(JoinPlanRules.InviteDays),
        };
        db.JoinPlanInvites.Add(invite);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new JoinPlanInviteEnvelope(ToDto(invite));
    }

    public async Task RevokeAsync(Guid planId, CancellationToken ct)
    {
        if (await access.ActiveMembershipAsync(planId, ct) is null)
        {
            throw new NotFoundException();
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.LockJoinPlanAsync(planId, ct);
        var ctx = await access.RequireMemberAsync(planId, ct);
        JoinPlanAccess.RequireOwner(ctx);
        await RevokeActiveAsync(planId, clock.Now, ct);
        await tx.CommitAsync(ct);
    }

    public async Task<GabungPreviewDto> PreviewAsync(string kode, CancellationToken ct)
    {
        var (plan, _) = await access.FindActiveInviteAsync(kode, ct) ?? throw InvalidCode();
        var ownerId = plan.OwnerUserId;
        var owner = await db.Users.AsNoTracking().Where(u => u.Id == ownerId).Select(u => u.Name).FirstOrDefaultAsync(ct);
        var joined = await access.ActiveMembershipAsync(plan.Id, ct) is not null;
        return new GabungPreviewDto(plan.Nama, plan.Emoji, plan.Warna, JoinPlanAccess.DisplayNameOf(owner), joined, joined ? plan.Id : null);
    }

    public async Task<(JoinResultDto Result, bool Created)> JoinAsync(string kode, JoinByCodeRequest? request, CancellationToken ct)
    {
        var (plan, _) = await access.FindActiveInviteAsync(kode, ct) ?? throw InvalidCode();
        try
        {
            return await InsertMemberAsync(kode, plan.Id, request, ct);
        }
        catch (DbUpdateException e) when (e.InnerException is DbException { SqlState: UniqueViolationSqlState })
        {
            if (await access.ActiveMembershipAsync(plan.Id, ct) is null)
            {
                throw;
            }

            return (new JoinResultDto(plan.Id), false);
        }
    }

    private async Task<(JoinResultDto Result, bool Created)> InsertMemberAsync(
        string kode, Guid planId, JoinByCodeRequest? request, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.LockJoinPlanAsync(planId, ct);
        // The code may have been revoked or the plan deleted while waiting for the lock.
        var found = await access.FindActiveInviteAsync(kode, ct);
        if (found is null || found.Value.Plan.Id != planId)
        {
            throw InvalidCode();
        }

        if (await access.ActiveMembershipAsync(planId, ct) is not null)
        {
            return (new JoinResultDto(planId), false);
        }

        if (await access.ActiveMemberCountAsync(planId, ct) >= JoinPlanRules.MaxAnggota)
        {
            throw new DomainException(ErrorCodes.JoinPlanFull, "Join Plan ini sudah penuh (maksimal 20 anggota).");
        }

        await displayName.EnsureAsync(request?.NamaTampilan, ct);
        db.JoinPlanMembers.Add(new JoinPlanMember
        {
            JoinPlanId = planId,
            UserId = currentUser.UserId,
            Peran = JoinPlanPeran.Anggota,
            Status = JoinPlanMemberStatus.Aktif,
            JoinedAt = clock.Now,
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return (new JoinResultDto(planId), true);
    }

    private Task<int> RevokeActiveAsync(Guid planId, DateTimeOffset now, CancellationToken ct) =>
        db.JoinPlanInvites.Where(i => i.JoinPlanId == planId && i.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.RevokedAt, now), ct);

    private static DomainException InvalidCode() => new(ErrorCodes.JoinPlanInviteInvalid, InvalidDetail);

    private static JoinPlanInviteDto ToDto(JoinPlanInvite i) =>
        new(i.Kode, $"/gabung/{i.Kode}", JakartaTime.ToLocal(i.ExpiresAt), JakartaTime.ToLocal(i.CreatedAt));
}

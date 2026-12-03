using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Planner.Domain.Entities;

namespace Planner.IntegrationTests;

public sealed record JoinPlanUser(TestClient Client, Guid Id, string Email);

public static class JoinPlanSeed
{
    public static readonly DateTimeOffset Today = new(2026, 12, 3, 9, 0, 0, TimeSpan.FromHours(7));

    public static async Task<JoinPlanUser> UserAsync(this ApiFactory factory, string name)
    {
        var (id, email) = await factory.CreateUserAsync(name: name);
        var client = factory.CreateClient();
        (await client.LoginAsync(email, ApiFactory.DefaultPassword)).StatusCode.Should().Be(HttpStatusCode.OK);
        return new JoinPlanUser(client, id, email);
    }

    public static async Task SeedSaldoAsync(this TestClient client, long saldoAwal) =>
        (await client.PutAsync("/api/settings", new
        {
            saldoAwal,
            tanggalSaldoAwal = "2026-11-30",
            bulanMulaiRencana = "2026-11",
            gajiDefault = 0,
            tanggalBatasGaji = 25,
            targetTabunganPerBulan = 0,
            bufferMinimum = 0,
            saldoAwalTabungan = 0,
        })).StatusCode.Should().Be(HttpStatusCode.OK);

    public static async Task<Guid> CreatePlanAsync(this TestClient client, string nama = "Liburan Bali", long target = 5_000_000)
    {
        var response = await client.PostAsync("/api/join-plans", new { nama, target, emoji = "\U0001F3DD️", warna = "#22C55E" });
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.ReadJsonAsync()).GetProperty("id").GetGuid();
    }

    public static Task<HttpResponseMessage> EntryAsync(
        this TestClient client, Guid planId, string tipe, long nominal, string? keterangan = null, Guid? key = null) =>
        client.PostAsync($"/api/join-plans/{planId}/entries", new { tipe, nominal, keterangan, idempotencyKey = key ?? Guid.NewGuid() });

    public static async Task<Guid> AddMemberAsync(this ApiFactory factory, Guid planId, Guid userId) =>
        await factory.WithDbAsync(userId, async db =>
        {
            var member = new JoinPlanMember
            {
                JoinPlanId = planId, UserId = userId, Peran = JoinPlanPeran.Anggota, Status = JoinPlanMemberStatus.Aktif, JoinedAt = factory.Clock.Now,
            };
            db.JoinPlanMembers.Add(member);
            await db.SaveChangesAsync();
            return member.Id;
        });

    public static async Task InviteEmailAsync(this ApiFactory factory, Guid planId, string email) =>
        await factory.WithDbAsync(Guid.Empty, async db =>
        {
            var normalized = email.Trim().ToLowerInvariant();
            if (!await db.JoinPlanInvitedEmails.AnyAsync(e => e.JoinPlanId == planId && e.Email == normalized))
            {
                db.JoinPlanInvitedEmails.Add(new JoinPlanInvitedEmail { JoinPlanId = planId, Email = normalized, CreatedAt = factory.Clock.Now });
                await db.SaveChangesAsync();
            }

            return 0;
        });

    public static Task InviteAsync(this ApiFactory factory, Guid planId, params JoinPlanUser[] users) =>
        Task.WhenAll(users.Select(u => factory.InviteEmailAsync(planId, u.Email)));

    public static async Task<JsonElement> DetailAsync(this TestClient client, Guid planId) =>
        await (await client.GetAsync($"/api/join-plans/{planId}")).ReadJsonAsync();

    public static JsonElement Member(this JsonElement detail, string nama) =>
        detail.GetProperty("anggota").EnumerateArray().Single(m => m.GetProperty("nama").GetString() == nama);

    public static async Task<JsonElement> DashboardTabunganAsync(this TestClient client) =>
        (await (await client.GetAsync("/api/dashboard")).ReadJsonAsync()).GetProperty("tabungan");
}

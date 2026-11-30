using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Planner.Application.Abstractions;
using Planner.Domain.Common;
using Planner.Domain.Entities;
using Planner.Infrastructure.Persistence;

namespace Planner.IntegrationTests;

public static class TestHelpers
{
    public static async Task<Guid> UserIdAsync(this TestClient client) =>
        (await (await client.GetAsync("/api/auth/me")).ReadJsonAsync()).GetProperty("user").GetProperty("id").GetGuid();

    public static async Task<Guid> CreatePlatformAsync(this TestClient client, string name, string jenis, string[]? aliases = null)
    {
        var response = await client.PostAsync("/api/platforms", new { name, jenis, aliases });
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.ReadJsonAsync()).GetProperty("id").GetGuid();
    }

    public static async Task PutCellAsync(this TestClient client, Guid platformId, string bulan, long nominal)
    {
        var response = await client.PutAsync("/api/plans/cell", new { platformId, bulan, nominal });
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    public static async Task<HttpResponseMessage> PostTransactionAsync(
        this TestClient client, Guid platformId, string tanggal, long nominal, string? bulanAnggaran = null, string? keterangan = null) =>
        await client.PostAsync("/api/transactions", new { tanggal, platformId, nominal, bulanAnggaran, keterangan });

    public static async Task<T> WithDbAsync<T>(this ApiFactory factory, Guid userId, Func<AppDbContext, Task<T>> action)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        using var _ = scope.ServiceProvider.GetRequiredService<IUserContextOverride>().RunAs(userId);
        return await action(db);
    }

    // Inserts an active loan with one generated plan item, the way BE-3b's LoanPlanSync will leave the DB.
    public static async Task<Guid> InsertLoanWithPlanItemAsync(
        this ApiFactory factory, Guid userId, Guid cairId, Guid cicilanId, YearMonth bulan, long nominal) =>
        await factory.WithDbAsync(userId, async db =>
        {
            var loan = new Loan
            {
                UserId = userId, Nama = "Pinjaman uji", Tipe = LoanTipe.Institusi, Status = LoanStatus.Aktif, Pokok = nominal,
                Cair = nominal, BulanCair = bulan, Cicilan = nominal, TenorBulan = 1, BulanCicilanPertama = bulan,
                PlatformCairId = cairId, PlatformCicilanId = cicilanId, CreatedAt = TestClock.Start, UpdatedAt = TestClock.Start,
            };
            db.Loans.Add(loan);
            db.PlanItems.Add(new PlanItem { UserId = userId, PlatformId = cicilanId, Bulan = bulan, Nominal = nominal, LoanId = loan.Id });
            await db.SaveChangesAsync();
            return loan.Id;
        });
}

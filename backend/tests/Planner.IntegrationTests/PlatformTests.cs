using System.Net;
using Planner.Domain.Common;

namespace Planner.IntegrationTests;

public sealed class PlatformTests : IClassFixture<ApiFixture>
{
    private readonly ApiFactory _factory;

    public PlatformTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(TestClock.Start);
    }

    [Fact]
    public async Task Create_Returns201_ListedByJenisThenSortOrder_WithDefaults()
    {
        var client = await _factory.LoggedInClientAsync();
        var response = await client.PostAsync("/api/platforms", new { name = "  Paylater A ", jenis = "cicilan_utang", aliases = new[] { "Paylater A ID" }, warna = "#FF8800" });
        await client.CreatePlatformAsync("Gaji", "pemasukan");
        await client.CreatePlatformAsync("Pinjol J", "cicilan_utang");

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = await response.ReadJsonAsync();
        created.GetProperty("name").GetString().Should().Be("Paylater A");
        created.GetProperty("jenis").GetString().Should().Be("cicilan_utang");
        created.GetProperty("isActive").GetBoolean().Should().BeTrue();
        created.GetProperty("hasData").GetBoolean().Should().BeFalse();
        created.GetProperty("recentUseCount").GetInt32().Should().Be(0);
        created.GetProperty("sortOrder").GetInt32().Should().Be(1);
        response.Headers.Location!.ToString().Should().EndWith(created.GetProperty("id").GetString());

        var list = (await (await client.GetAsync("/api/platforms")).ReadJsonAsync()).EnumerateArray().Select(p => p.GetProperty("name").GetString()).ToList();
        list.Should().Equal("Gaji", "Paylater A", "Pinjol J");
    }

    [Fact]
    public async Task Create_InvalidBody_400FieldErrors()
    {
        var client = await _factory.LoggedInClientAsync();

        var response = await client.PostAsync("/api/platforms", new { name = "", jenis = "cicilan_utang", warna = "red", catatan = new string('x', 501) });

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        var errors = (await response.ReadJsonAsync()).GetProperty("errors");
        errors.TryGetProperty("name", out _).Should().BeTrue();
        errors.TryGetProperty("warna", out _).Should().BeTrue();
        errors.TryGetProperty("catatan", out _).Should().BeTrue();
        (await client.PostAsync("/api/platforms", new { name = "X", jenis = "bukan_jenis" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task DuplicateNameCaseInsensitive_409_IncludingArchived()
    {
        var client = await _factory.LoggedInClientAsync();
        var id = await client.CreatePlatformAsync("Paylater A", "cicilan_utang");
        await client.PostAsync($"/api/platforms/{id}/archive");

        var response = await client.PostAsync("/api/platforms", new { name = "PAYLATER A", jenis = "cicilan_utang" });

        await response.AssertProblemAsync(HttpStatusCode.Conflict, "PLATFORM_NAME_TAKEN");
    }

    [Fact]
    public async Task SameNameAcrossUsers_Allowed()
    {
        var first = await _factory.LoggedInClientAsync();
        var second = await _factory.LoggedInClientAsync();
        await first.CreatePlatformAsync("Paylater A", "cicilan_utang");

        (await second.PostAsync("/api/platforms", new { name = "Paylater A", jenis = "cicilan_utang" })).StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task AliasEqualToOtherPlatformNameOrAlias_409WithAliasExtra()
    {
        var client = await _factory.LoggedInClientAsync();
        await client.CreatePlatformAsync("Pinjol C", "cicilan_utang", ["PinjolC"]);

        var byName = await client.PostAsync("/api/platforms", new { name = "Lain", jenis = "cicilan_utang", aliases = new[] { "pinjolc" } });
        var byAlias = await client.PostAsync("/api/platforms", new { name = "Lain2", jenis = "cicilan_utang", aliases = new[] { "PINJOLC" } });

        await byName.AssertProblemAsync(HttpStatusCode.Conflict, "ALIAS_TAKEN");
        (await byName.ReadJsonAsync()).GetProperty("alias").GetString().Should().Be("pinjolc");
        await byAlias.AssertProblemAsync(HttpStatusCode.Conflict, "ALIAS_TAKEN");
    }

    [Fact]
    public async Task Update_KeepsOwnNameAndAliases_AndChangesFields()
    {
        var client = await _factory.LoggedInClientAsync();
        var id = await client.CreatePlatformAsync("Kos", "pengeluaran_rutin", ["Sewa"]);

        var response = await client.PutAsync($"/api/platforms/{id}", new { name = "Kos", jenis = "pengeluaran_rutin", aliases = new[] { "Sewa", "Kost" }, catatan = "bulanan", sortOrder = 7 });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.ReadJsonAsync();
        body.GetProperty("aliases").EnumerateArray().Select(a => a.GetString()).Should().Equal("Sewa", "Kost");
        body.GetProperty("catatan").GetString().Should().Be("bulanan");
        body.GetProperty("sortOrder").GetInt32().Should().Be(7);
    }

    [Fact]
    public async Task Update_JenisOfPlatformReferencedByLoan_409Locked()
    {
        var client = await _factory.LoggedInClientAsync();
        var userId = await client.UserIdAsync();
        var cair = await client.CreatePlatformAsync("Pinjam", "pemasukan_tambahan");
        var cicilan = await client.CreatePlatformAsync("Bayar", "cicilan_utang");
        await _factory.InsertLoanWithPlanItemAsync(userId, cair, cicilan, new(2027, 1), 100_000);

        var response = await client.PutAsync($"/api/platforms/{cicilan}", new { name = "Bayar", jenis = "pengeluaran_rutin" });
        var rename = await client.PutAsync($"/api/platforms/{cicilan}", new { name = "Bayar 2", jenis = "cicilan_utang" });

        await response.AssertProblemAsync(HttpStatusCode.Conflict, "PLATFORM_JENIS_LOCKED");
        rename.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Archive_HiddenByDefault_RejectsNewTransaction_422_AndUnarchiveRestores()
    {
        var client = await _factory.LoggedInClientAsync();
        var id = await client.CreatePlatformAsync("Kartu Kredit B", "cicilan_utang");

        var archived = await client.PostAsync($"/api/platforms/{id}/archive");

        archived.StatusCode.Should().Be(HttpStatusCode.OK);
        (await archived.ReadJsonAsync()).GetProperty("isActive").GetBoolean().Should().BeFalse();
        (await (await client.GetAsync("/api/platforms")).ReadJsonAsync()).GetArrayLength().Should().Be(0);
        (await (await client.GetAsync("/api/platforms?includeArchived=true")).ReadJsonAsync()).GetArrayLength().Should().Be(1);
        await (await client.PostTransactionAsync(id, "2026-12-01", 1000)).AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "PLATFORM_ARCHIVED");

        await client.PostAsync($"/api/platforms/{id}/unarchive");
        (await client.PostTransactionAsync(id, "2026-12-01", 1000)).StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Theory]
    [InlineData(DailyKind.Expense, "expense", "pengeluaran_rutin")]
    [InlineData(DailyKind.Income, "income", "pemasukan_tambahan")]
    public async Task ArchiveDeleteOrChangeJenis_OfLinkedPlatform_409_RenameOk(DailyKind kind, string kindName, string jenis)
    {
        var client = await _factory.LoggedInClientAsync();
        var platform = await client.CreatePlatformAsync("Dompet harian", jenis);
        var other = await client.CreatePlatformAsync("Lain", jenis);
        await _factory.SetDailyLinkAsync(await client.UserIdAsync(), kind, platform);
        var newJenis = jenis == "pengeluaran_rutin" ? "cicilan_utang" : "pemasukan";

        var archive = await client.PostAsync($"/api/platforms/{platform}/archive");
        var delete = await client.DeleteAsync($"/api/platforms/{platform}");
        var changeJenis = await client.PutAsync($"/api/platforms/{platform}", new { name = "Dompet harian", jenis = newJenis });
        var rename = await client.PutAsync($"/api/platforms/{platform}", new { name = "Dompet baru", jenis });
        var archiveOther = await client.PostAsync($"/api/platforms/{other}/archive");

        foreach (var response in new[] { archive, delete, changeJenis })
        {
            await response.AssertProblemAsync(HttpStatusCode.Conflict, "PLATFORM_DAILY_LINKED");
            (await response.ReadJsonAsync()).GetProperty("kind").GetString().Should().Be(kindName);
        }

        rename.StatusCode.Should().Be(HttpStatusCode.OK);
        (await rename.ReadJsonAsync()).GetProperty("name").GetString().Should().Be("Dompet baru");
        archiveOther.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Delete_WithData_409_WithoutData_204()
    {
        var client = await _factory.LoggedInClientAsync();
        var used = await client.CreatePlatformAsync("Dipakai", "pengeluaran_rutin");
        var unused = await client.CreatePlatformAsync("Kosong", "pengeluaran_rutin");
        await client.PostTransactionAsync(used, "2026-12-01", 5000);

        await (await client.DeleteAsync($"/api/platforms/{used}")).AssertProblemAsync(HttpStatusCode.Conflict, "PLATFORM_IN_USE");
        (await client.DeleteAsync($"/api/platforms/{unused}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await client.DeleteAsync($"/api/platforms/{unused}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Delete_PlatformWithOnlyPlanItems_409()
    {
        var client = await _factory.LoggedInClientAsync();
        var id = await client.CreatePlatformAsync("Rencana saja", "pengeluaran_rutin");
        await client.PutCellAsync(id, "2027-01", 1000);

        await (await client.DeleteAsync($"/api/platforms/{id}")).AssertProblemAsync(HttpStatusCode.Conflict, "PLATFORM_IN_USE");
    }

    [Fact]
    public async Task HasDataAndRecentUseCount_ReflectTransactionsWithin90Days()
    {
        var client = await _factory.LoggedInClientAsync();
        var id = await client.CreatePlatformAsync("Makan", "pengeluaran_rutin");
        await client.PostTransactionAsync(id, "2026-11-30", 1000);
        await client.PostTransactionAsync(id, "2026-09-02", 1000);
        await client.PostTransactionAsync(id, "2026-08-31", 1000);

        var platform = (await (await client.GetAsync("/api/platforms")).ReadJsonAsync())[0];

        platform.GetProperty("hasData").GetBoolean().Should().BeTrue();
        platform.GetProperty("recentUseCount").GetInt32().Should().Be(2);
    }

    [Fact]
    public async Task OtherUsersPlatform_Put_Archive_Delete_404()
    {
        var owner = await _factory.LoggedInClientAsync();
        var attacker = await _factory.LoggedInClientAsync();
        var id = await owner.CreatePlatformAsync("Rahasia", "pemasukan");

        await (await attacker.PutAsync($"/api/platforms/{id}", new { name = "X", jenis = "pemasukan" })).AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
        (await attacker.PostAsync($"/api/platforms/{id}/archive")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await attacker.DeleteAsync($"/api/platforms/{id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await (await attacker.GetAsync("/api/platforms?includeArchived=true")).ReadJsonAsync()).GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task Unauthenticated_401()
    {
        await (await _factory.CreateClient().GetAsync("/api/platforms")).AssertProblemAsync(HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
    }
}

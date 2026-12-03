using System.Net;
using System.Text.Json;

namespace Planner.IntegrationTests;

public sealed class JoinPlanInvitedEmailTests : IClassFixture<ApiFixture>
{
    private const string Generic = "Kode undangan tidak valid, sudah tidak berlaku, atau email akunmu belum diundang.";
    private readonly ApiFactory _factory;

    public JoinPlanInvitedEmailTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(JoinPlanSeed.Today);
    }

    private static async Task<string> NewCodeAsync(TestClient owner, Guid plan) =>
        (await (await owner.PostAsync($"/api/join-plans/{plan}/invite")).ReadJsonAsync())
            .GetProperty("undangan").GetProperty("kode").GetString()!;

    private static async Task<JsonElement> AddEmailAsync(TestClient owner, Guid plan, string email)
    {
        var response = await owner.PostAsync($"/api/join-plans/{plan}/emails", new { email });
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return await response.ReadJsonAsync();
    }

    private static async Task<JsonElement> EmailsAsync(TestClient owner, Guid plan) =>
        await (await owner.GetAsync($"/api/join-plans/{plan}/emails")).ReadJsonAsync();

    private static async Task<(int Status, string? Code, string? Title, string? Detail)> ProblemOfAsync(HttpResponseMessage response)
    {
        var body = await response.ReadJsonAsync();
        return ((int)response.StatusCode, body.GetProperty("code").GetString(), body.GetProperty("title").GetString(), body.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Join_EmailNotInvited_IdenticalToInvalidCode()
    {
        var ani = await _factory.UserAsync("Ani");
        var budi = await _factory.UserAsync("Budi");
        var plan = await ani.Client.CreatePlanAsync();
        var code = await NewCodeAsync(ani.Client, plan);

        var unknownPreview = await ProblemOfAsync(await budi.Client.GetAsync("/api/gabung/ZZZZZZ"));
        var unknownJoin = await ProblemOfAsync(await budi.Client.PostAsync("/api/gabung/ZZZZZZ", new { }));
        var uninvitedPreview = await ProblemOfAsync(await budi.Client.GetAsync($"/api/gabung/{code}"));
        var uninvitedJoin = await ProblemOfAsync(await budi.Client.PostAsync($"/api/gabung/{code}", new { }));

        new[] { unknownPreview, unknownJoin, uninvitedPreview, uninvitedJoin }.Distinct().Should()
            .ContainSingle().Which.Should().Be((404, "JOIN_PLAN_INVITE_INVALID", "Kode undangan tidak berlaku", Generic));
        (await ani.Client.DetailAsync(plan)).GetProperty("jumlahAnggota").GetInt32().Should().Be(1);
    }

    [Fact]
    public async Task Join_InvitedEmail_CaseInsensitive()
    {
        var ani = await _factory.UserAsync("Ani");
        var budi = await _factory.UserAsync("Budi");
        var plan = await ani.Client.CreatePlanAsync();
        var code = await NewCodeAsync(ani.Client, plan);

        var added = await AddEmailAsync(ani.Client, plan, $" {budi.Email.ToUpperInvariant()} ");

        added.GetProperty("email").GetString().Should().Be(budi.Email.ToLowerInvariant());
        (await budi.Client.GetAsync($"/api/gabung/{code}")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await budi.Client.PostAsync($"/api/gabung/{code}", new { })).StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Preview_ActiveMemberWithoutListedEmail_StillGets200()
    {
        var ani = await _factory.UserAsync("Ani");
        var code = await NewCodeAsync(ani.Client, await ani.Client.CreatePlanAsync());

        var preview = await (await ani.Client.GetAsync($"/api/gabung/{code}")).ReadJsonAsync();

        preview.GetProperty("sudahBergabung").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task Emails_OwnerOnly()
    {
        var ani = await _factory.UserAsync("Ani");
        var budi = await _factory.UserAsync("Budi");
        var cici = await _factory.UserAsync("Cici");
        var plan = await ani.Client.CreatePlanAsync();
        await _factory.AddMemberAsync(plan, budi.Id);
        var item = await AddEmailAsync(ani.Client, plan, "dewi@example.com");
        var anonymous = _factory.CreateClient();
        var routes = new (HttpMethod Method, string Path, object? Body)[]
        {
            (HttpMethod.Get, $"/api/join-plans/{plan}/emails", null),
            (HttpMethod.Post, $"/api/join-plans/{plan}/emails", new { email = "x@example.com" }),
            (HttpMethod.Delete, $"/api/join-plans/{plan}/emails/{item.GetProperty("id").GetGuid()}", null),
        };

        foreach (var (method, path, body) in routes)
        {
            await (await cici.Client.SendAsync(method, path, body)).AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
            await (await budi.Client.SendAsync(method, path, body)).AssertProblemAsync(HttpStatusCode.Forbidden, "JOIN_PLAN_FORBIDDEN");
            await (await anonymous.SendAsync(method, path, body)).AssertProblemAsync(HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
        }

        (await EmailsAsync(ani.Client, plan)).GetProperty("emails").GetArrayLength().Should().Be(1);
    }

    [Fact]
    public async Task AddEmail_DuplicateIdempotent_Invalid400_Cap409()
    {
        var ani = await _factory.UserAsync("Ani");
        var budi = await _factory.UserAsync("Budi");
        var plan = await ani.Client.CreatePlanAsync();
        var path = $"/api/join-plans/{plan}/emails";

        var registered = await AddEmailAsync(ani.Client, plan, budi.Email);
        var unregistered = await AddEmailAsync(ani.Client, plan, "belum.daftar@example.com");
        registered.EnumerateObject().Select(p => p.Name).Should().Equal(unregistered.EnumerateObject().Select(p => p.Name));
        registered.GetProperty("status").GetString().Should().Be("menunggu");
        unregistered.GetProperty("status").GetString().Should().Be("menunggu");

        var again = await ani.Client.PostAsync(path, new { email = "  Belum.Daftar@Example.com " });
        again.StatusCode.Should().Be(HttpStatusCode.OK);
        (await again.ReadJsonAsync()).GetProperty("id").GetGuid().Should().Be(unregistered.GetProperty("id").GetGuid());

        foreach (var bad in new object?[] { null, "", "   ", "tanpa-at", "a@b", "a b@example.com", "a@@example.com", new string('a', 250) + "@example.com", "a​@example.com" })
        {
            var response = await ani.Client.PostAsync(path, new { email = bad });
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await response.ReadJsonAsync()).GetProperty("errors").GetProperty("email")[0].GetString().Should().Be("Email tidak valid.");
        }

        for (var i = 0; i < 48; i++)
        {
            await AddEmailAsync(ani.Client, plan, $"orang{i}@example.com");
        }

        (await EmailsAsync(ani.Client, plan)).GetProperty("emails").GetArrayLength().Should().Be(50);
        await (await ani.Client.PostAsync(path, new { email = "kelebihan@example.com" })).AssertProblemAsync(HttpStatusCode.Conflict, "JOIN_PLAN_EMAILS_FULL");
        (await ani.Client.PostAsync(path, new { email = "orang0@example.com" })).StatusCode.Should().Be(HttpStatusCode.OK);
        var list = await EmailsAsync(ani.Client, plan);
        list.GetProperty("maks").GetInt32().Should().Be(50);
    }

    [Fact]
    public async Task List_OrderedByAdded()
    {
        var ani = await _factory.UserAsync("Ani");
        var plan = await ani.Client.CreatePlanAsync();
        await AddEmailAsync(ani.Client, plan, "b@example.com");
        _factory.Clock.Advance(TimeSpan.FromMinutes(1));
        await AddEmailAsync(ani.Client, plan, "a@example.com");

        var emails = (await EmailsAsync(ani.Client, plan)).GetProperty("emails").EnumerateArray().Select(e => e.GetProperty("email").GetString()).ToList();

        emails.Should().Equal("b@example.com", "a@example.com");
    }

    [Fact]
    public async Task RemoveEmail_ThenJoinFails()
    {
        var ani = await _factory.UserAsync("Ani");
        var budi = await _factory.UserAsync("Budi");
        var plan = await ani.Client.CreatePlanAsync();
        var code = await NewCodeAsync(ani.Client, plan);
        var item = await AddEmailAsync(ani.Client, plan, budi.Email);
        var id = item.GetProperty("id").GetGuid();

        (await ani.Client.DeleteAsync($"/api/join-plans/{plan}/emails/{id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);

        await (await budi.Client.PostAsync($"/api/gabung/{code}", new { })).AssertProblemAsync(HttpStatusCode.NotFound, "JOIN_PLAN_INVITE_INVALID");
        await (await ani.Client.DeleteAsync($"/api/join-plans/{plan}/emails/{id}")).AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
        await (await ani.Client.DeleteAsync($"/api/join-plans/{plan}/emails/{Guid.NewGuid()}")).AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
    }

    [Fact]
    public async Task RemoveEmail_OfAnotherPlan_Is404()
    {
        var ani = await _factory.UserAsync("Ani");
        var planA = await ani.Client.CreatePlanAsync("A");
        var planB = await ani.Client.CreatePlanAsync("B");
        var item = await AddEmailAsync(ani.Client, planA, "x@example.com");

        await (await ani.Client.DeleteAsync($"/api/join-plans/{planB}/emails/{item.GetProperty("id").GetGuid()}"))
            .AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");

        (await EmailsAsync(ani.Client, planA)).GetProperty("emails").GetArrayLength().Should().Be(1);
    }

    [Fact]
    public async Task RemoveMember_DeletesEmail_CannotRejoin_UntilReAdded()
    {
        var ani = await _factory.UserAsync("Ani");
        var budi = await _factory.UserAsync("Budi");
        var plan = await ani.Client.CreatePlanAsync();
        var code = await NewCodeAsync(ani.Client, plan);
        await AddEmailAsync(ani.Client, plan, budi.Email);
        (await budi.Client.PostAsync($"/api/gabung/{code}", new { })).StatusCode.Should().Be(HttpStatusCode.Created);
        var budiMember = (await ani.Client.DetailAsync(plan)).Member("Budi").GetProperty("id").GetGuid();

        (await ani.Client.DeleteAsync($"/api/join-plans/{plan}/members/{budiMember}")).StatusCode.Should().Be(HttpStatusCode.OK);

        (await EmailsAsync(ani.Client, plan)).GetProperty("emails").GetArrayLength().Should().Be(0);
        await (await budi.Client.GetAsync($"/api/gabung/{code}")).AssertProblemAsync(HttpStatusCode.NotFound, "JOIN_PLAN_INVITE_INVALID");
        await (await budi.Client.PostAsync($"/api/gabung/{code}", new { })).AssertProblemAsync(HttpStatusCode.NotFound, "JOIN_PLAN_INVITE_INVALID");

        await AddEmailAsync(ani.Client, plan, budi.Email);

        (await budi.Client.PostAsync($"/api/gabung/{code}", new { })).StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Leave_KeepsEmail_CanRejoin()
    {
        var ani = await _factory.UserAsync("Ani");
        var budi = await _factory.UserAsync("Budi");
        var plan = await ani.Client.CreatePlanAsync();
        var code = await NewCodeAsync(ani.Client, plan);
        await AddEmailAsync(ani.Client, plan, budi.Email);
        (await budi.Client.PostAsync($"/api/gabung/{code}", new { })).StatusCode.Should().Be(HttpStatusCode.Created);

        (await budi.Client.PostAsync($"/api/join-plans/{plan}/keluar")).StatusCode.Should().Be(HttpStatusCode.OK);

        var list = (await EmailsAsync(ani.Client, plan)).GetProperty("emails");
        list.GetArrayLength().Should().Be(1);
        list[0].GetProperty("status").GetString().Should().Be("menunggu");
        (await budi.Client.PostAsync($"/api/gabung/{code}", new { })).StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Status_BergabungAfterJoin()
    {
        var ani = await _factory.UserAsync("Ani");
        var budi = await _factory.UserAsync("Budi");
        var plan = await ani.Client.CreatePlanAsync();
        var code = await NewCodeAsync(ani.Client, plan);
        await AddEmailAsync(ani.Client, plan, budi.Email);
        await AddEmailAsync(ani.Client, plan, "belum@example.com");

        (await budi.Client.PostAsync($"/api/gabung/{code}", new { })).StatusCode.Should().Be(HttpStatusCode.Created);

        var statuses = (await EmailsAsync(ani.Client, plan)).GetProperty("emails").EnumerateArray()
            .ToDictionary(e => e.GetProperty("email").GetString()!, e => e.GetProperty("status").GetString());
        statuses[budi.Email.ToLowerInvariant()].Should().Be("bergabung");
        statuses["belum@example.com"].Should().Be("menunggu");
    }

    [Fact]
    public async Task NoInvitedEmailInMemberViews()
    {
        var ani = await _factory.UserAsync("Ani");
        var budi = await _factory.UserAsync("Budi");
        var plan = await ani.Client.CreatePlanAsync();
        var code = await NewCodeAsync(ani.Client, plan);
        const string secret = "rahasia.undangan@example.com";
        await AddEmailAsync(ani.Client, plan, budi.Email);
        await AddEmailAsync(ani.Client, plan, secret);
        (await budi.Client.PostAsync($"/api/gabung/{code}", new { })).StatusCode.Should().Be(HttpStatusCode.Created);
        await budi.Client.SeedSaldoAsync(1_000_000);
        await budi.Client.EntryAsync(plan, "setor", 100_000);

        var bodies = new List<string>();
        foreach (var client in new[] { ani.Client, budi.Client })
        {
            foreach (var path in new[] { $"/api/join-plans/{plan}", "/api/join-plans", $"/api/gabung/{code}", "/api/export/backup.json", "/api/export/ai-context.md", "/api/notifications" })
            {
                var response = await client.GetAsync(path);
                response.StatusCode.Should().Be(HttpStatusCode.OK, path);
                bodies.Add(await response.Content.ReadAsStringAsync());
            }
        }

        bodies.Should().OnlyContain(b => !b.Contains(secret, StringComparison.OrdinalIgnoreCase));
        var detail = await (await budi.Client.GetAsync($"/api/join-plans/{plan}")).Content.ReadAsStringAsync();
        detail.Should().NotContain(budi.Email).And.NotContain(ani.Email);
    }
}

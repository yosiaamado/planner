using System.Net;

namespace Planner.IntegrationTests;

public sealed class DailyCategoryTests : IClassFixture<ApiFixture>
{
    private readonly ApiFactory _factory;

    public DailyCategoryTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(TestClock.Start);
    }

    private static object NewCategory(string name, string kind = "expense", string icon = "coffee", string warna = "#112233") =>
        new { kind, name, icon, warna };

    [Fact]
    public async Task FirstList_InsertsDefaultsOnce_OrderedExpenseThenIncome()
    {
        var client = await _factory.LoggedInClientAsync();

        var first = await (await client.GetAsync("/api/daily/categories")).ReadJsonAsync();
        var second = await (await client.GetAsync("/api/daily/categories")).ReadJsonAsync();

        first.GetArrayLength().Should().Be(8);
        second.GetArrayLength().Should().Be(8);
        first.EnumerateArray().Select(c => c.GetProperty("name").GetString())
            .Should().Equal("Makan", "Transport", "Belanja", "Hiburan", "Kesehatan", "Lainnya", "Pemasukan", "Lainnya");
        first[0].GetProperty("kind").GetString().Should().Be("expense");
        first[0].GetProperty("icon").GetString().Should().Be("utensils");
        first[0].GetProperty("warna").GetString().Should().Be("#F97316");
        first[0].GetProperty("entryCount").GetInt32().Should().Be(0);
        first[6].GetProperty("kind").GetString().Should().Be("income");
    }

    [Fact]
    public async Task DuplicateNameSameKind_409_SameNameOtherKind_201()
    {
        var client = await _factory.LoggedInClientAsync();

        (await client.PostAsync("/api/daily/categories", NewCategory("Kopi"))).StatusCode.Should().Be(HttpStatusCode.Created);
        var duplicate = await client.PostAsync("/api/daily/categories", NewCategory("  kopi "));
        await duplicate.AssertProblemAsync(HttpStatusCode.Conflict, "DAILY_CATEGORY_NAME_TAKEN");
        var otherKind = await client.PostAsync("/api/daily/categories", NewCategory("Kopi", "income"));
        otherKind.StatusCode.Should().Be(HttpStatusCode.Created);
        (await otherKind.ReadJsonAsync()).GetProperty("sortOrder").GetInt32().Should().Be(3);

        var rename = await client.PutAsync($"/api/daily/categories/{await client.CategoryIdAsync("Kopi")}", new { name = "Makan", icon = "coffee", warna = "#112233" });
        await rename.AssertProblemAsync(HttpStatusCode.Conflict, "DAILY_CATEGORY_NAME_TAKEN");
    }

    [Fact]
    public async Task InvalidIconOrColorOrNameOrKind_400()
    {
        var client = await _factory.LoggedInClientAsync();

        foreach (var body in new object[]
                 {
                     NewCategory("Kopi", icon: "rocket"),
                     NewCategory("Kopi", warna: "red"),
                     NewCategory("Kopi", warna: "#12345"),
                     NewCategory("   "),
                     NewCategory(new string('a', 41)),
                     NewCategory("Kopi", kind: "other"),
                 })
        {
            await (await client.PostAsync("/api/daily/categories", body)).AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        }

        var update = await client.PutAsync($"/api/daily/categories/{await client.CategoryIdAsync("Makan")}", new { name = "Makan", icon = "x", warna = "#112233" });
        await update.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        (await client.GetAsync("/api/daily/categories?kind=bogus")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task MoreThanFiftyPerKind_422_AndIncomeKindUnaffected()
    {
        var client = await _factory.LoggedInClientAsync();
        await client.GetAsync("/api/daily/categories");

        for (var i = 0; i < 44; i++)
        {
            (await client.PostAsync("/api/daily/categories", NewCategory($"Kat {i}"))).StatusCode.Should().Be(HttpStatusCode.Created);
        }

        await (await client.PostAsync("/api/daily/categories", NewCategory("Kelebihan"))).AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "DAILY_CATEGORY_LIMIT");
        (await client.PostAsync("/api/daily/categories", NewCategory("Kelebihan", "income"))).StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Reorder_RenumbersInGivenOrder_ForeignId_400()
    {
        var client = await _factory.LoggedInClientAsync();
        var makan = await client.CategoryIdAsync("Makan");
        var transport = await client.CategoryIdAsync("Transport");
        var belanja = await client.CategoryIdAsync("Belanja");
        var income = await client.CategoryIdAsync("Pemasukan", "income");

        (await client.PutAsync("/api/daily/categories/order", new { kind = "expense", ids = new[] { belanja, makan, transport } }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        var list = await (await client.GetAsync("/api/daily/categories?kind=expense")).ReadJsonAsync();
        list.EnumerateArray().Take(3).Select(c => c.GetProperty("name").GetString()).Should().Equal("Belanja", "Makan", "Transport");
        list.EnumerateArray().Take(3).Select(c => c.GetProperty("sortOrder").GetInt32()).Should().Equal(1, 2, 3);

        foreach (var ids in new[] { new[] { makan, income }, new[] { makan, Guid.NewGuid() }, new[] { makan, makan } })
        {
            await (await client.PutAsync("/api/daily/categories/order", new { kind = "expense", ids })).AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        }
    }

    [Fact]
    public async Task Archive_HiddenByDefault_ListedWithIncludeArchived_AndUnarchiveRestores()
    {
        var client = await _factory.LoggedInClientAsync();
        var hiburan = await client.CategoryIdAsync("Hiburan");

        var archived = await client.PostAsync($"/api/daily/categories/{hiburan}/archive");
        (await archived.ReadJsonAsync()).GetProperty("isArchived").GetBoolean().Should().BeTrue();

        (await (await client.GetAsync("/api/daily/categories?kind=expense")).ReadJsonAsync()).GetArrayLength().Should().Be(5);
        (await (await client.GetAsync("/api/daily/categories?kind=expense&includeArchived=true")).ReadJsonAsync()).GetArrayLength().Should().Be(6);

        var restored = await client.PostAsync($"/api/daily/categories/{hiburan}/unarchive");
        (await restored.ReadJsonAsync()).GetProperty("isArchived").GetBoolean().Should().BeFalse();
        (await (await client.GetAsync("/api/daily/categories?kind=expense")).ReadJsonAsync()).GetArrayLength().Should().Be(6);
    }

    [Fact]
    public async Task Unauthenticated_401_AndMissingOrigin_403()
    {
        var anonymous = _factory.CreateClient();
        (await anonymous.GetAsync("/api/daily/categories")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var client = await _factory.LoggedInClientAsync();
        var noOrigin = new TestClient(_factory.CreateRawClient()) { Token = client.Token };
        await (await noOrigin.PostAsync("/api/daily/categories", NewCategory("Kopi"))).AssertProblemAsync(HttpStatusCode.Forbidden, "CSRF_REJECTED");
    }
}

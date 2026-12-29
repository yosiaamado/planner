using System.Net;
using System.Text.Json;

using Planner.TestSupport;

namespace Planner.IntegrationTests;

public sealed class SimulationTests : IClassFixture<ApiFixture>
{
    private readonly ApiFactory _factory;

    public SimulationTests(ApiFixture fixture)
    {
        _factory = fixture.Factory;
        _factory.Clock.Set(TestClock.Start);
    }

    private static object ScaledLoan(long pokok) => new
    {
        tipe = "institusi",
        nama = "Penawaran",
        pokok,
        scale = new { refPokok = ExampleData.Loan1Pokok, refCair = ExampleData.Loan1Cair, refCicilan = ExampleData.Loan1Cicilan },
        tenorBulan = 12,
        bulanCair = "2026-12",
        bulanCicilanPertama = "2027-01",
    };

    private static object Scenario(Guid[]? exclude = null, Guid[]? include = null, object[]? loans = null) =>
        new { excludeLoanIds = exclude ?? [], includeLoanIds = include ?? [], loans = loans ?? [] };

    private async Task<(BudgetSeedData Seed, HttpResponseMessage Response)> RunAsync(Func<BudgetSeedData, object> scenario)
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        return (seed, await seed.Client.PostAsync("/api/simulations/run", new { scenarios = new[] { scenario(seed) } }));
    }

    [Theory]
    [MemberData(nameof(Table))]
    public async Task Run_ScaleTable(long pokok)
    {
        var expected = ExampleData.ScenarioCase(pokok);
        var (_, response) = await RunAsync(s => Scenario(
            exclude: [s.Loan1Id], include: expected.IncludeLoan2 ? [s.Loan2Id] : null, loans: [ScaledLoan(pokok)]));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = (await response.ReadJsonAsync()).GetProperty("results")[0];
        var loan = result.GetProperty("loans")[0];
        loan.GetProperty("cair").GetInt64().Should().Be(expected.Cair);
        loan.GetProperty("cicilan").GetInt64().Should().Be(expected.Cicilan);
        result.GetProperty("saldoTerendah").GetProperty("bulan").GetString().Should().Be(expected.LowestMonth);
        result.GetProperty("saldoTerendah").GetProperty("saldo").GetInt64().Should().Be(expected.LowestSaldo);
        result.GetProperty("totalBiayaUtang").GetInt64().Should().Be(expected.TotalBiaya);
        result.GetProperty("cicilan")[0].GetProperty("persenGaji").GetDouble()
            .Should().BeApproximately((double)expected.Cicilan / ExampleData.GajiDefault, 1e-9);
    }

    public static IEnumerable<object[]> Table() => ExampleData.ScenarioTheory();

    [Fact]
    public async Task Run_ResultShape_MonthsLinesAndByJenis()
    {
        var (_, response) = await RunAsync(s => Scenario(exclude: [s.Loan1Id], loans: [ScaledLoan(ExampleData.Loan1Pokok)]));

        var result = (await response.ReadJsonAsync()).GetProperty("results")[0];
        var months = result.GetProperty("months");
        months.GetArrayLength().Should().Be(13);
        var jan = months[1];
        jan.GetProperty("bulan").GetString().Should().Be("2027-01");
        jan.GetProperty("status").GetString().Should().Be("minus");
        jan.GetProperty("byJenis").GetProperty("cicilan_utang").GetInt64().Should().Be(ExampleData.Jan2027.CicilanUtang);
        var line = jan.GetProperty("lines").EnumerateArray().Single(l => l.GetProperty("label").GetString() == "Penawaran");
        line.GetProperty("source").GetString().Should().Be("scenario");
        line.GetProperty("jenis").GetString().Should().Be("cicilan_utang");
        result.GetProperty("saldoAkhir").GetProperty("bulan").GetString().Should().Be("2027-12");
        result.GetProperty("bulanMinus").GetInt32().Should().Be(1);
    }

    [Fact]
    public async Task Run_ShowsWhatIsAlreadyPaid_WithoutCountingItTwice()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        async Task<JsonElement> DecemberAsync() =>
            (await (await seed.Client.PostAsync("/api/simulations/run", new { scenarios = new[] { Scenario() } })).ReadJsonAsync())
                .GetProperty("results")[0].GetProperty("months")[0];
        var before = await DecemberAsync();
        before.GetProperty("terbayar").GetProperty("cicilan_utang").GetInt64().Should().Be(0);

        await seed.AddTransactionAsync(_factory, "Paylater A", new DateOnly(2026, 12, 1), new Planner.Domain.Common.YearMonth(2026, 12), 1_000_000);
        var after = await DecemberAsync();

        after.GetProperty("terbayar").GetProperty("cicilan_utang").GetInt64().Should().Be(1_000_000);
        after.GetProperty("terbayar").GetProperty("pengeluaran_rutin").GetInt64().Should().Be(0);
        after.GetProperty("byJenis").GetProperty("cicilan_utang").GetInt64().Should().Be(before.GetProperty("byJenis").GetProperty("cicilan_utang").GetInt64());
        after.GetProperty("saldo").GetInt64().Should().Be(before.GetProperty("saldo").GetInt64());

        var plan = await (await seed.Client.GetAsync("/api/summary?mode=proyeksi")).ReadJsonAsync();
        var rows = plan.ValueKind == JsonValueKind.Array ? plan : plan.GetProperty("rows");
        rows[0].GetProperty("saldo").GetInt64().Should().Be(after.GetProperty("saldo").GetInt64(), "a scenario without changes follows the real data");
    }

    [Fact]
    public async Task Run_MultipleScenarios_ReturnedInOrder()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);

        var response = await seed.Client.PostAsync("/api/simulations/run", new
        {
            scenarios = new object[]
            {
                Scenario(exclude: [seed.Loan1Id], loans: [ScaledLoan(21_000_000)]),
                Scenario(exclude: [seed.Loan1Id], loans: [ScaledLoan(ExampleData.Loan1Pokok)]),
            },
        });

        var results = (await response.ReadJsonAsync()).GetProperty("results");
        results[0].GetProperty("saldoTerendah").GetProperty("saldo").GetInt64().Should().Be(ExampleData.ScenarioCase(21_000_000).LowestSaldo);
        results[1].GetProperty("saldoTerendah").GetProperty("saldo").GetInt64().Should().Be(ExampleData.ScenarioCase(ExampleData.Loan1Pokok).LowestSaldo);
    }

    [Fact]
    public async Task Run_TanpaThr_UsesPlatformExclusion()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);

        var response = await seed.Client.PostAsync("/api/simulations/run", new
        {
            scenarios = new[] { new { excludePlatformIds = new[] { seed.PlatformIds["THR"] } } },
        });

        var result = (await response.ReadJsonAsync()).GetProperty("results")[0];
        var expected = ExampleData.Expected.GetProperty("tanpaThr");
        result.GetProperty("bulanMinus").GetInt32().Should().Be(expected.GetProperty("bulanMinus").GetInt32());
        result.GetProperty("bulanDiBawahBuffer").GetInt32().Should().Be(expected.GetProperty("bulanDiBawahBuffer").GetInt32());
        result.GetProperty("months")[2].GetProperty("saldo").GetInt64().Should().Be(expected.GetProperty("saldo").GetProperty("2027-02").GetInt64());
    }

    [Fact]
    public async Task Run_OverridesAndExtraLines_Applied()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);

        var response = await seed.Client.PostAsync("/api/simulations/run", new
        {
            scenarios = new[]
            {
                new
                {
                    overrides = new[] { new { platformId = seed.PlatformIds["Kos"], bulan = "2027-01", nominal = 0L } },
                    extraIncome = new[] { new { label = "Bonus", bulan = "2027-01", nominal = 3_000_000L } },
                },
            },
        });

        var jan = (await response.ReadJsonAsync()).GetProperty("results")[0].GetProperty("months")[1];
        jan.GetProperty("masuk").GetInt64().Should().Be(ExampleData.Jan2027.Masuk + 3_000_000);
        jan.GetProperty("keluar").GetInt64().Should().Be(ExampleData.Jan2027.Keluar - 1_450_000);
    }

    [Fact]
    public async Task Run_DoesNotWriteData()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        const string Sql = "select (select count(*) from plan_items) p, (select count(*) from loans) l, (select count(*) from scenarios) s, (select count(*) from transactions) t";
        var before = await _factory.QueryAsync(Sql);

        await seed.Client.PostAsync("/api/simulations/run", new
        {
            scenarios = new[] { Scenario(exclude: [seed.Loan1Id], include: [seed.Loan2Id], loans: [ScaledLoan(20_000_000)]) },
        });

        (await _factory.QueryAsync(Sql)).Should().BeEquivalentTo(before);
    }

    [Fact]
    public async Task Run_ExcludingLoanNotInBaseline_400()
    {
        var (_, response) = await RunAsync(s => Scenario(exclude: [s.Loan2Id]));

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        (await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty("scenarios[0].excludeLoanIds", out _).Should().BeTrue();
    }

    [Fact]
    public async Task Run_IncludingActiveLoan_400()
    {
        var (_, response) = await RunAsync(s => Scenario(include: [s.Loan1Id]));

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        (await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty("scenarios[0].includeLoanIds", out _).Should().BeTrue();
    }

    [Fact]
    public async Task Run_SameLoanInExcludeAndInclude_400()
    {
        var (_, response) = await RunAsync(s => Scenario(exclude: [s.Loan1Id], include: [s.Loan1Id]));

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        (await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty("scenarios[0].excludeLoanIds", out _).Should().BeTrue();
    }

    [Fact]
    public async Task Run_UnknownLoanId_404()
    {
        var (_, response) = await RunAsync(_ => Scenario(exclude: [Guid.NewGuid()]));

        await response.AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
    }

    [Fact]
    public async Task Run_OtherUsersLoan_404()
    {
        var other = await BudgetSeedData.CreateAsync(_factory);
        var mine = await BudgetSeedData.CreateAsync(_factory);

        var response = await mine.Client.PostAsync("/api/simulations/run", new { scenarios = new[] { Scenario(exclude: [other.Loan1Id]) } });

        await response.AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
    }

    [Fact]
    public async Task Run_UnknownOverridePlatform_404()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);

        var response = await seed.Client.PostAsync("/api/simulations/run", new
        {
            scenarios = new[] { new { overrides = new[] { new { platformId = Guid.NewGuid(), bulan = "2027-01", nominal = 1L } } } },
        });

        await response.AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
    }

    [Fact]
    public async Task Run_OtherUsersPlatformInExclude_404()
    {
        var other = await BudgetSeedData.CreateAsync(_factory);
        var mine = await BudgetSeedData.CreateAsync(_factory);

        var response = await mine.Client.PostAsync("/api/simulations/run", new
        {
            scenarios = new[] { new { excludePlatformIds = new[] { other.PlatformIds["THR"] } } },
        });

        await response.AssertProblemAsync(HttpStatusCode.NotFound, "NOT_FOUND");
    }

    [Fact]
    public async Task Run_InvalidBodies_400()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        var kos = seed.PlatformIds["Kos"];
        var bodies = new Dictionary<string, object>
        {
            ["scenarios"] = new { scenarios = Array.Empty<object>() },
            ["scenarios "] = new { scenarios = Enumerable.Repeat(new { }, 5).ToArray() },
            ["scenarios[0].loans"] = new { scenarios = new[] { new { loans = Enumerable.Repeat(ScaledLoan(1_000_000), 4).ToArray() } } },
            ["scenarios[0].overrides"] = new
            {
                scenarios = new[]
                {
                    new
                    {
                        overrides = new[]
                        {
                            new { platformId = kos, bulan = "2027-01", nominal = 1L },
                            new { platformId = kos, bulan = "2027-01", nominal = 2L },
                        },
                    },
                },
            },
            ["scenarios[0].overrides[0].bulan"] = new
            {
                scenarios = new[] { new { overrides = new[] { new { platformId = kos, bulan = "2026-11", nominal = 1L } } } },
            },
            ["scenarios[0].extraExpense[0].nominal"] = new
            {
                scenarios = new[] { new { extraExpense = new[] { new { label = "x", bulan = "2027-01", nominal = -1L } } } },
            },
            ["scenarios[0].loans[0].cair"] = new
            {
                scenarios = new[]
                {
                    new
                    {
                        loans = new[]
                        {
                            new
                            {
                                tipe = "institusi", nama = "x", pokok = 1_000_000L, cair = 500_000L, cicilan = 100_000L,
                                scale = new { refPokok = 1L, refCair = 1L, refCicilan = 1L }, tenorBulan = 12,
                                bulanCair = "2026-12", bulanCicilanPertama = "2027-01",
                            },
                        },
                    },
                },
            },
            ["scenarios[0].loans[0].jadwalKembali"] = new
            {
                scenarios = new[]
                {
                    new
                    {
                        loans = new[]
                        {
                            new
                            {
                                tipe = "pribadi", nama = "x", cair = 1_000_000L, totalKembali = 1_200_000L, bulanCair = "2026-12",
                                jadwalKembali = new[] { new { bulan = "2027-02", nominal = 1_000_000L } },
                            },
                        },
                    },
                },
            },
        };

        foreach (var (field, body) in bodies)
        {
            var response = await seed.Client.PostAsync("/api/simulations/run", body);

            await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
            var errors = (await response.ReadJsonAsync()).GetProperty("errors");
            errors.EnumerateObject().Select(e => e.Name).Should().Contain(n => n.StartsWith(field.Trim(), StringComparison.Ordinal), field);
        }
    }

    [Fact]
    public async Task MinimalPrincipal_MatchesExpected()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);

        var response = await seed.Client.PostAsync("/api/simulations/minimal-principal", new
        {
            scenario = Scenario(exclude: [seed.Loan1Id], loans: [ScaledLoan(1_000_000)]),
            loanIndex = 0,
            step = 500_000,
            maxPokok = 100_000_000,
        });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.ReadJsonAsync();
        body.GetProperty("found").GetBoolean().Should().BeTrue();
        var expected = ExampleData.Expected.GetProperty("minimalPrincipal").GetProperty("found");
        body.GetProperty("pokok").GetInt64().Should().Be(expected.GetProperty("pokok").GetInt64());
        body.GetProperty("cair").GetInt64().Should().Be(expected.GetProperty("cair").GetInt64());
        body.GetProperty("cicilan").GetInt64().Should().Be(expected.GetProperty("cicilan").GetInt64());
        body.GetProperty("saldoTerendah").GetProperty("bulan").GetString().Should().Be("2027-01");
        body.GetProperty("saldoTerendah").GetProperty("saldo").GetInt64().Should().Be(expected.GetProperty("saldoTerendah").GetProperty("saldo").GetInt64());
        body.GetProperty("checked").GetInt32().Should().Be(expected.GetProperty("checked").GetInt32());
    }

    [Fact]
    public async Task MinimalPrincipal_OwnBuffer_ReplacesTheOneInSettings()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        async Task<HttpResponseMessage> FindAsync(long? buffer) => await seed.Client.PostAsync("/api/simulations/minimal-principal", new
        {
            scenario = Scenario(exclude: [seed.Loan1Id], loans: [ScaledLoan(1_000_000)]), loanIndex = 0, step = 500_000, maxPokok = 100_000_000, buffer,
        });
        async Task<(long Pokok, long Saldo)> OkAsync(long? buffer)
        {
            var body = await (await FindAsync(buffer)).ReadJsonAsync();
            return (body.GetProperty("pokok").GetInt64(), body.GetProperty("saldoTerendah").GetProperty("saldo").GetInt64());
        }

        var settings = await OkAsync(null);
        var higher = await OkAsync(settings.Saldo + 1);
        higher.Pokok.Should().Be(settings.Pokok + 500_000, "one step more is the next size that can pass");
        higher.Saldo.Should().BeGreaterThan(settings.Saldo);
        (await OkAsync(0)).Pokok.Should().BeLessThanOrEqualTo(settings.Pokok);
        await (await FindAsync(-1)).AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
    }

    [Fact]
    public async Task MinimalPrincipal_NotFound_NullFields()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);

        var response = await seed.Client.PostAsync("/api/simulations/minimal-principal", new
        {
            scenario = Scenario(exclude: [seed.Loan1Id], loans: [ScaledLoan(1_000_000)]),
            loanIndex = 0,
            step = 500_000,
            maxPokok = 10_000_000,
        });

        var body = await response.ReadJsonAsync();
        body.GetProperty("found").GetBoolean().Should().BeFalse();
        body.GetProperty("pokok").ValueKind.Should().Be(JsonValueKind.Null);
        body.GetProperty("saldoTerendah").ValueKind.Should().Be(JsonValueKind.Null);
        body.GetProperty("checked").GetInt32().Should().Be(ExampleData.Expected.GetProperty("minimalPrincipal").GetProperty("notFound").GetProperty("checked").GetInt32());
    }

    [Theory]
    [InlineData(1, 0, 100_000_000L, "maxPokok")]
    [InlineData(500_000, 5, 100_000_000L, "loanIndex")]
    [InlineData(0, 0, 100_000_000L, "step")]
    [InlineData(500_000, 0, 5_000_000_000_000L, "maxPokok")]
    public async Task MinimalPrincipal_InvalidArgs_400(long step, int loanIndex, long maxPokok, string field)
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);

        var response = await seed.Client.PostAsync("/api/simulations/minimal-principal", new
        {
            scenario = Scenario(loans: [ScaledLoan(1_000_000)]),
            loanIndex,
            step,
            maxPokok,
        });

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        (await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty(field, out _).Should().BeTrue();
    }

    [Fact]
    public async Task MinimalPrincipal_LoanWithoutScale_400()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        var direct = new
        {
            tipe = "institusi", nama = "x", pokok = 1_000_000L, cair = 900_000L, cicilan = 100_000L, tenorBulan = 12,
            bulanCair = "2026-12", bulanCicilanPertama = "2027-01",
        };

        var response = await seed.Client.PostAsync("/api/simulations/minimal-principal", new
        {
            scenario = Scenario(loans: [direct]),
            loanIndex = 0,
            step = 500_000,
            maxPokok = 5_000_000,
        });

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        (await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty("loanIndex", out _).Should().BeTrue();
    }

    [Fact]
    public async Task BreakEven_EqualCost_Sama()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        var be = ExampleData.Expected.GetProperty("breakEven");

        var response = await seed.Client.PostAsync("/api/simulations/break-even", new
        {
            a = new { cair = ExampleData.Loan1Cair, cicilan = ExampleData.Loan1Cicilan },
            b = new { cair = be.GetProperty("equal").GetProperty("cair").GetInt64(), cicilan = be.GetProperty("equal").GetProperty("cicilan").GetInt64() },
            tenorBulan = ExampleData.Loan1Tenor,
        });

        var body = await response.ReadJsonAsync();
        body.GetProperty("breakEvenMonths").GetDouble().Should().Be(be.GetProperty("equal").GetProperty("breakEvenMonths").GetDouble());
        body.GetProperty("costA").GetInt64().Should().Be(be.GetProperty("equal").GetProperty("costA").GetInt64());
        body.GetProperty("costB").GetInt64().Should().Be(be.GetProperty("equal").GetProperty("costB").GetInt64());
        body.GetProperty("cheaper").GetString().Should().Be("sama");
    }

    [Fact]
    public async Task BreakEven_EqualCicilan_NullMonths_AndInvalidBody_400()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);

        var ok = await seed.Client.PostAsync("/api/simulations/break-even", new
        {
            a = new { cair = ExampleData.Loan1Cair, cicilan = ExampleData.Loan1Cicilan },
            b = new { cair = ExampleData.Loan1Cair - 1_500_000, cicilan = ExampleData.Loan1Cicilan },
            tenorBulan = 12,
        });
        var bad = await seed.Client.PostAsync("/api/simulations/break-even", new
        {
            a = new { cair = 0, cicilan = ExampleData.Loan1Cicilan },
            b = new { cair = ExampleData.Loan1Cair - 1_500_000, cicilan = ExampleData.Loan1Cicilan },
            tenorBulan = 0,
        });

        (await ok.ReadJsonAsync()).GetProperty("breakEvenMonths").ValueKind.Should().Be(JsonValueKind.Null);
        (await ok.ReadJsonAsync()).GetProperty("cheaper").GetString().Should().Be("a");
        await bad.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
    }

    [Fact]
    public async Task Simulations_Unauthenticated_401()
    {
        var response = await _factory.CreateClient().PostAsync("/api/simulations/break-even", null);

        await response.AssertProblemAsync(HttpStatusCode.Unauthorized, "UNAUTHENTICATED");
    }

    [Fact]
    public async Task Run_OverrideOnExcludedPlatform_400()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);
        var thr = seed.PlatformIds["THR"];

        var response = await seed.Client.PostAsync("/api/simulations/run", new
        {
            scenarios = new[]
            {
                new
                {
                    excludePlatformIds = new[] { thr },
                    overrides = new[] { new { platformId = thr, bulan = "2027-02", nominal = 1_000_000L } },
                },
            },
        });

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        (await response.ReadJsonAsync()).GetProperty("errors").EnumerateObject().Select(e => e.Name).Should().Contain(n => n.EndsWith("overrides", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Run_MonthFarOutsideWindow_400WithFieldError_NotARangeError()
    {
        var seed = await BudgetSeedData.CreateAsync(_factory);

        var response = await seed.Client.PostAsync("/api/simulations/run", new
        {
            scenarios = new[]
            {
                new { extraIncome = new[] { new { label = "Jauh", bulan = "2207-01", nominal = 1_000L } } },
            },
        });

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        (await response.ReadJsonAsync()).GetProperty("errors").EnumerateObject().Select(e => e.Name).Should().Contain(n => n.Contains("extraIncome[0].bulan", StringComparison.Ordinal));
    }
}

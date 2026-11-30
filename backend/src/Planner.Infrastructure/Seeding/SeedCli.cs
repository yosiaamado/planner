using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Planner.Application;
using Planner.Application.Abstractions;

namespace Planner.Infrastructure.Seeding;

// dotnet Planner.Api.dll seed --file seed.json [--reset-password]
// Env: SEED_USER_EMAIL, SEED_USER_PASSWORD, optional SEED_USER_NAME. Exit codes: 0 ok, 1 invalid file or data, 2 missing env.
public static class SeedCli
{
    public const string EmailVariable = "SEED_USER_EMAIL";
    public const string PasswordVariable = "SEED_USER_PASSWORD";
    public const string NameVariable = "SEED_USER_NAME";
    private const int MinimumPasswordLength = 10;

    public static async Task<int> RunAsync(
        string[] args,
        IServiceProvider? services = null,
        Func<string, string?>? getEnv = null,
        CancellationToken ct = default)
    {
        getEnv ??= Environment.GetEnvironmentVariable;
        var file = ArgumentValue(args, "--file");
        if (file is null)
        {
            await Console.Error.WriteLineAsync("Pemakaian: seed --file <path> [--reset-password]");
            return 1;
        }

        var email = getEnv(EmailVariable);
        var password = getEnv(PasswordVariable);
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password))
        {
            await Console.Error.WriteLineAsync($"Environment variable {EmailVariable} dan {PasswordVariable} wajib diisi.");
            return 2;
        }

        if (password.Length < MinimumPasswordLength)
        {
            await Console.Error.WriteLineAsync($"{PasswordVariable} minimal {MinimumPasswordLength} karakter.");
            return 2;
        }

        SeedDocument document;
        try
        {
            document = SeedDocument.Parse(await File.ReadAllTextAsync(file, ct));
        }
        catch (Exception ex) when (ex is SeedException or IOException or UnauthorizedAccessException)
        {
            await Console.Error.WriteLineAsync($"File seed tidak bisa dibaca: {ex.Message}");
            return 1;
        }

        var ownProvider = services is null ? BuildServices(args) : null;
        try
        {
            await using var scope = (services ?? ownProvider!).CreateAsyncScope();
            var importer = scope.ServiceProvider.GetRequiredService<SeedImporter>();
            var report = await importer.ImportAsync(
                document, email, password, getEnv(NameVariable), args.Contains("--reset-password"), ct);
            Console.WriteLine(
                $"Seed selesai: {report.Platforms} platform, {report.PlanItems} item rencana, {report.Loans} pinjaman, " +
                $"{report.LegacyMonths} bulan riwayat ({report.LegacyItems} item), {report.Transactions} transaksi.");
            return 0;
        }
        catch (SeedException ex)
        {
            await Console.Error.WriteLineAsync($"Seed ditolak: {ex.Message}");
            return 1;
        }
        finally
        {
            if (ownProvider is IAsyncDisposable disposable)
            {
                await disposable.DisposeAsync();
            }
        }
    }

    private static string? ArgumentValue(string[] args, string name)
    {
        var index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }

    private static ServiceProvider BuildServices(string[] args)
    {
        var environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
                          ?? Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? "Production";
        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile($"appsettings.{environment}.json", optional: true)
            .AddEnvironmentVariables()
            .Build();
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddLogging(b => b.AddConsole().SetMinimumLevel(LogLevel.Warning));
        services.AddApplication();
        services.AddInfrastructure();
        return services.BuildServiceProvider();
    }
}

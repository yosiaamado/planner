namespace Planner.IntegrationTests;

public sealed class JoinPlanBoundaryTests
{
    private static string BackendRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src", "Planner.Application")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("backend root not found");
    }

    private static List<string> SourceFiles()
    {
        var root = BackendRoot();
        return Directory.EnumerateFiles(Path.Combine(root, "src", "Planner.Application"), "*.cs", SearchOption.AllDirectories)
            .Concat(Directory.EnumerateFiles(Path.Combine(root, "src", "Planner.Infrastructure", "Export"), "*.cs"))
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
            .ToList();
    }

    [Fact]
    public void IgnoreQueryFilters_OnlyInJoinPlanAccess()
    {
        var files = SourceFiles()
            .Where(f => { var text = File.ReadAllText(f); return text.Contains("JoinPlanEntries") && text.Contains("IgnoreQueryFilters"); })
            .Select(Path.GetFileName)
            .ToList();

        files.Should().Equal("JoinPlanAccess.cs");
    }

    [Fact]
    public void PlanMemberAndInviteTables_OnlyReferencedByAccessAndServices()
    {
        var allowed = new[] { "JoinPlanAccess.cs", "JoinPlanService.cs", "JoinPlanInviteService.cs", "Abstractions.cs" };
        var offenders = SourceFiles()
            .Where(f => { var text = File.ReadAllText(f); return text.Contains("JoinPlanMembers") || text.Contains("JoinPlanInvites") || text.Contains("db.JoinPlans"); })
            .Select(f => Path.GetFileName(f)!)
            .Except(allowed)
            .ToList();

        offenders.Should().BeEmpty();
    }

    [Fact]
    public void InvitedEmailTable_OnlyReferencedByAccessAndInviteService()
    {
        var offenders = SourceFiles()
            .Where(f => File.ReadAllText(f).Contains("JoinPlanInvitedEmails"))
            .Select(f => Path.GetFileName(f)!)
            .Except(new[] { "JoinPlanAccess.cs", "Abstractions.cs" })
            .ToList();

        offenders.Should().BeEmpty();
    }

    [Fact]
    public void NotificationRows_OnlyCreatedByNotificationWriter()
    {
        var offenders = SourceFiles()
            .Where(f => System.Text.RegularExpressions.Regex.IsMatch(File.ReadAllText(f), @"new\s+Notification\s*\{"))
            .Select(f => Path.GetFileName(f)!)
            .ToList();

        offenders.Should().Equal("NotificationWriter.cs");
    }

    [Fact]
    public void NotificationFilterBypass_OnlyInNotificationWriter()
    {
        var offenders = SourceFiles()
            .Where(f => { var text = File.ReadAllText(f); return text.Contains("db.Notifications") && text.Contains("IgnoreQueryFilters"); })
            .Select(f => Path.GetFileName(f)!)
            .ToList();

        offenders.Should().Equal("NotificationWriter.cs");
    }
}

namespace Planner.Domain.Entities;

public sealed class Scenario : IUserOwned
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid UserId { get; set; }

    public string Nama { get; set; } = "";

    public string Input { get; set; } = "{}";

    public string HasilRingkas { get; set; } = "{}";

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

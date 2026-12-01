using Planner.Domain.Common;

namespace Planner.Domain.Entities;

public sealed class DailyCategory : IUserOwned
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid UserId { get; set; }

    public DailyKind Kind { get; set; }

    public string Name { get; set; } = "";

    public string NameNormalized { get; set; } = "";

    public string Icon { get; set; } = "";

    public string Warna { get; set; } = "";

    public int SortOrder { get; set; }

    public bool IsArchived { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

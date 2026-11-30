using Planner.Domain.Common;

namespace Planner.Domain.Entities;

public sealed class LegacyMonth : IUserOwned
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid UserId { get; set; }

    public YearMonth Bulan { get; set; }

    public string Status { get; set; } = "";

    public long? PendapatanBersih { get; set; }

    public string? PendapatanRumus { get; set; }

    public long? Needs { get; set; }

    public long TotalCicilan { get; set; }

    public List<LegacyItem> Items { get; set; } = [];
}

public sealed class LegacyItem : IUserOwned
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid UserId { get; set; }

    public Guid LegacyMonthId { get; set; }

    public Guid PlatformId { get; set; }

    public long Nominal { get; set; }
}

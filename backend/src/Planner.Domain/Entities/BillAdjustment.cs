using Planner.Domain.Common;

namespace Planner.Domain.Entities;

public sealed class BillAdjustment : IUserOwned
{
    public const string TandaiLunas = "tandai_lunas";

    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid UserId { get; set; }

    public Guid PlatformId { get; set; }

    public YearMonth Bulan { get; set; }

    public string Tipe { get; set; } = TandaiLunas;

    public string? Catatan { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}

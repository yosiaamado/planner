using Planner.Domain.Common;

namespace Planner.Domain.Entities;

public sealed class Platform : IUserOwned
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid UserId { get; set; }

    public string Name { get; set; } = "";

    public string NameNormalized { get; set; } = "";

    public Jenis Jenis { get; set; }

    public List<string> Aliases { get; set; } = [];

    public bool IsActive { get; set; } = true;

    public int SortOrder { get; set; }

    public string? Warna { get; set; }

    public string? Catatan { get; set; }

    public int? TanggalJatuhTempo { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

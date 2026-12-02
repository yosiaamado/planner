namespace Planner.Domain.Entities;

public enum JoinPlanPeran
{
    Pemilik,
    Anggota,
}

public enum JoinPlanMemberStatus
{
    Aktif,
    Keluar,
    Dikeluarkan,
    RencanaDihapus,
}

public sealed class JoinPlanMember
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid JoinPlanId { get; set; }

    public Guid UserId { get; set; }

    public JoinPlanPeran Peran { get; set; }

    public JoinPlanMemberStatus Status { get; set; } = JoinPlanMemberStatus.Aktif;

    public DateTimeOffset JoinedAt { get; set; }

    public DateTimeOffset? LeftAt { get; set; }
}

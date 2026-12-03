using Planner.Domain.Common;

namespace Planner.Domain.Entities;

public enum NotificationTipe
{
    JpUndangan,
    JpGabung,
    JpKeluar,
    JpDikeluarkan,
    JpSetor,
    JpTarik,
    JpTercapai,
    JpDiubah,
    JpDihapus,
}

public sealed class Notification : IUserOwned
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid UserId { get; set; }

    public NotificationTipe Tipe { get; set; }

    public string Judul { get; set; } = "";

    public string Pesan { get; set; } = "";

    public Guid? JoinPlanId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? ReadAt { get; set; }
}

namespace Planner.Domain.Entities;

public sealed class Session : IUserOwned
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid UserId { get; set; }

    public byte[] TokenHash { get; set; } = [];

    public string UserAgent { get; set; } = "";

    public string IpTerakhir { get; set; } = "";

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset LastSeenAt { get; set; }

    public DateTimeOffset CookieIssuedAt { get; set; }

    public DateTimeOffset? RevokedAt { get; set; }
}

public sealed class LoginFailure
{
    public long Id { get; set; }

    public string EmailNormalized { get; set; } = "";

    public string Ip { get; set; } = "";

    public DateTimeOffset CreatedAt { get; set; }
}

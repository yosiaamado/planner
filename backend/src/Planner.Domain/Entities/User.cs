namespace Planner.Domain.Entities;

public interface IUserOwned
{
    Guid UserId { get; }
}

public sealed class User
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public string Email { get; set; } = "";

    public string EmailNormalized { get; set; } = "";

    public string Name { get; set; } = "";

    public string PasswordHash { get; set; } = "";

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? PasswordChangedAt { get; set; }
}
